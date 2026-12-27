using System.Buffers;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Harrys.Api.Common.Idempotency;

public sealed partial class IdempotencyMiddleware(RequestDelegate next)
{
    public const string HeaderName = "Idempotency-Key";
    private const short InFlightStatusCode = 0;
    private const int EnvelopeVersion = 1;
    private const int MaxEndpointKeyLength = 120;
    private static readonly TimeSpan InFlightLease = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan KeyTtl = TimeSpan.FromHours(24);
    private static readonly string[] PreservedHeaderNames =
    [
        "Cache-Control",
        "Location",
        "Content-Language",
        "Vary",
    ];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to release idempotency reservation {ReservationId}")]
    private static partial void LogReleaseFailed(ILogger logger, Exception exception, long reservationId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to persist idempotency response for reservation {ReservationId}")]
    private static partial void LogPersistFailed(ILogger logger, Exception exception, long reservationId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Idempotency update affected 0 rows for reservation {ReservationId}")]
    private static partial void LogUpdateMissed(ILogger logger, long reservationId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Fallback idempotency persist failed for reservation {ReservationId}; retaining reservation to prevent duplicate execution")]
    private static partial void LogFallbackPersistFailed(ILogger logger, Exception exception, long reservationId);

    private sealed record StoredResponseEnvelope(
        int V,
        bool HasBody,
        bool IsJson,
        string? ContentType,
        Dictionary<string, string>? Headers,
        JsonElement? Body,
        string? RawBody);

    public async Task InvokeAsync(HttpContext context, HarrysDbContext dbContext, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var endpoint = context.GetEndpoint();
        if (endpoint?.Metadata.GetMetadata<RequireIdempotencyAttribute>() is null)
        {
            await next(context);
            return;
        }

        // OpenAPI common.yaml defines Idempotency-Key as optional (required: false).
        if (!context.Request.Headers.TryGetValue(HeaderName, out var headerValues))
        {
            await next(context);
            return;
        }

        var userId = ResolveUserId(context.User);
        if (userId is null)
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status401Unauthorized,
                ErrorCodes.SesionRequerida,
                "Debes iniciar sesión para continuar.");
            return;
        }

        if (headerValues.Count != 1
            || !Guid.TryParseExact(headerValues[0], "D", out var claveUuid)
            || claveUuid == Guid.Empty)
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "La cabecera Idempotency-Key debe ser un UUID válido.");
            return;
        }

        var logger = context.RequestServices?.GetService<ILogger<IdempotencyMiddleware>>();
        var endpointKey = BuildEndpointKey(context.Request.Method, context.Request.Path.Value);
        var requestHash = await ComputeRequestHashAsync(context.Request, context.RequestAborted);
        var now = timeProvider.GetUtcNow();

        // Reserve the idempotency slot atomically with a short in-flight lease BEFORE running the handler.
        var reservation = await TryReserveAsync(
            dbContext,
            userId.Value,
            endpointKey,
            claveUuid,
            requestHash,
            now,
            context.RequestAborted);

        if (reservation is null)
        {
            var existing = await dbContext.ClavesIdempotencia
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.UsuarioId == userId.Value && x.Endpoint == endpointKey && x.ClaveUuid == claveUuid,
                    context.RequestAborted);

            if (existing is not null && existing.ExpiraEn > now)
            {
                if (existing.StatusCode == InFlightStatusCode)
                {
                    await WriteErrorAsync(
                        context,
                        StatusCodes.Status409Conflict,
                        ErrorCodes.OcupadoReintentar,
                        "El sistema está procesando una solicitud concurrente; intenta de nuevo.");
                    return;
                }

                await ReplayOrConflictAsync(context, existing, requestHash);
                return;
            }

            if (existing is not null)
            {
                await dbContext.ClavesIdempotencia
                    .Where(x => x.Id == existing.Id && x.ExpiraEn <= now)
                    .ExecuteDeleteAsync(context.RequestAborted);
            }

            reservation = await TryReserveAsync(
                dbContext,
                userId.Value,
                endpointKey,
                claveUuid,
                requestHash,
                now,
                context.RequestAborted);

            if (reservation is null)
            {
                await WriteErrorAsync(
                    context,
                    StatusCodes.Status409Conflict,
                    ErrorCodes.OcupadoReintentar,
                    "El sistema está procesando una solicitud concurrente; intenta de nuevo.");
                return;
            }
        }

        var originalBody = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        var completed = false;

        try
        {
            await next(context);
            completed = true;
        }
        finally
        {
            context.Response.Body = originalBody;

            if (!completed)
            {
                await ReleaseReservationAsync(context, dbContext, reservation.Id, logger);
            }
        }

        var statusCode = context.Response.StatusCode;
        var isNoContent = statusCode is StatusCodes.Status204NoContent or StatusCodes.Status205ResetContent;

        // Read and persist using CancellationToken.None so a client disconnect post-commit cannot strand an in-flight lock.
        var responseText = string.Empty;
        if (!isNoContent && buffer.Length > 0)
        {
            buffer.Position = 0;
            using var reader = new StreamReader(buffer, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            responseText = await reader.ReadToEndAsync(CancellationToken.None);
        }

        // Only cache successful 2xx responses (never transient 401/403/408/409/429 or 5xx).
        if (statusCode is >= 200 and < 300)
        {
            var envelopeJson = SerializeEnvelope(statusCode, responseText, context.Response.ContentType, context.Response.Headers);
            await PersistSuccessOrFallbackAsync(
                context,
                dbContext,
                reservation.Id,
                checked((short)statusCode),
                envelopeJson,
                now.Add(KeyTtl),
                logger);
        }
        else
        {
            await ReleaseReservationAsync(context, dbContext, reservation.Id, logger);
        }

        if (!isNoContent && buffer.Length > 0)
        {
            try
            {
                buffer.Position = 0;
                await buffer.CopyToAsync(originalBody, context.RequestAborted);
            }
            catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
            {
                // Client disconnected after handler completed and idempotency record was persisted.
            }
        }
    }

    private static async Task PersistSuccessOrFallbackAsync(
        HttpContext context,
        HarrysDbContext dbContext,
        long reservationId,
        short statusCode,
        string envelopeJson,
        DateTimeOffset expiresAt,
        ILogger? logger)
    {
        try
        {
            var updatedRows = await dbContext.ClavesIdempotencia
                .Where(x => x.Id == reservationId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.StatusCode, statusCode)
                        .SetProperty(x => x.ResponseJson, envelopeJson)
                        .SetProperty(x => x.ExpiraEn, expiresAt),
                    CancellationToken.None);

            if (updatedRows == 0 && logger is not null)
            {
                LogUpdateMissed(logger, reservationId);
            }

            return;
        }
        catch (Exception ex)
        {
            if (logger is not null)
            {
                LogPersistFailed(logger, ex, reservationId);
            }
        }

        // CRITICAL (PR6-R2-C1): NEVER delete the reservation after a 2xx handler already ran.
        // Attempt a minimal ASCII-safe envelope update via an isolated scope (if available) to prevent double execution.
        var fallbackJson = SerializeFallbackEnvelope(statusCode, context.Response.Headers);
        try
        {
            var scopeFactory = context.RequestServices?.GetService<IServiceScopeFactory>();
            if (scopeFactory is not null)
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var isolatedDb = scope.ServiceProvider.GetRequiredService<HarrysDbContext>();
                var updated = await isolatedDb.ClavesIdempotencia
                    .Where(x => x.Id == reservationId)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(x => x.StatusCode, statusCode)
                            .SetProperty(x => x.ResponseJson, fallbackJson)
                            .SetProperty(x => x.ExpiraEn, expiresAt),
                        CancellationToken.None);
                if (updated > 0)
                {
                    return;
                }
            }

            await dbContext.ClavesIdempotencia
                .Where(x => x.Id == reservationId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.StatusCode, statusCode)
                        .SetProperty(x => x.ResponseJson, fallbackJson)
                        .SetProperty(x => x.ExpiraEn, expiresAt),
                    CancellationToken.None);
        }
        catch (Exception fallbackEx)
        {
            if (logger is not null)
            {
                LogFallbackPersistFailed(logger, fallbackEx, reservationId);
            }
        }
    }

    private static async Task<ClaveIdempotencia?> TryReserveAsync(
        HarrysDbContext dbContext,
        long usuarioId,
        string endpointKey,
        Guid claveUuid,
        string requestHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var record = new ClaveIdempotencia
        {
            UsuarioId = usuarioId,
            Endpoint = endpointKey,
            ClaveUuid = claveUuid,
            RequestHash = requestHash,
            StatusCode = InFlightStatusCode,
            ResponseJson = "{}",
            ExpiraEn = now.Add(InFlightLease),
            CreadoEn = now,
        };

        dbContext.ClavesIdempotencia.Add(record);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return record;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            dbContext.Entry(record).State = EntityState.Detached;
            return null;
        }
    }

    private static async Task ReleaseReservationAsync(
        HttpContext context,
        HarrysDbContext dbContext,
        long reservationId,
        ILogger? logger)
    {
        try
        {
            var scopeFactory = context.RequestServices?.GetService<IServiceScopeFactory>();
            if (scopeFactory is not null)
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var isolatedDb = scope.ServiceProvider.GetRequiredService<HarrysDbContext>();
                var deleted = await isolatedDb.ClavesIdempotencia
                    .Where(x => x.Id == reservationId && x.StatusCode == InFlightStatusCode)
                    .ExecuteDeleteAsync(CancellationToken.None);
                if (deleted > 0)
                {
                    return;
                }
            }

            await dbContext.ClavesIdempotencia
                .Where(x => x.Id == reservationId && x.StatusCode == InFlightStatusCode)
                .ExecuteDeleteAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            // Never mask the original handler exception (e.g. if the DbContext transaction is aborted with 25P02).
            if (logger is not null)
            {
                LogReleaseFailed(logger, ex, reservationId);
            }
        }
    }

    private static string BuildEndpointKey(string method, string? rawPath)
    {
        var normalizedMethod = string.IsNullOrWhiteSpace(method) ? "POST" : method.Trim().ToUpperInvariant();
        var normalizedPath = NormalizePath(rawPath);
        var key = $"{normalizedMethod} {normalizedPath}";
        if (key.Length <= MaxEndpointKeyLength)
        {
            return key;
        }

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        var hash16 = Convert.ToHexStringLower(hashBytes)[..16];
        return $"{key[..103]}#{hash16}";
    }

    private static string NormalizePath(string? rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            return "/";
        }

        var trimmed = rawPath.TrimEnd('/');
        return trimmed.Length == 0 ? "/" : trimmed.ToLowerInvariant();
    }

    private static string SerializeFallbackEnvelope(int statusCode, IHeaderDictionary responseHeaders)
    {
        var safeHeaders = ExtractSafeHeaders(responseHeaders);
        var envelope = new StoredResponseEnvelope(
            EnvelopeVersion,
            HasBody: false,
            IsJson: false,
            ContentType: null,
            Headers: safeHeaders,
            Body: null,
            RawBody: null);
        return JsonSerializer.Serialize(envelope);
    }

    private static string SerializeEnvelope(
        int statusCode,
        string responseText,
        string? contentType,
        IHeaderDictionary responseHeaders)
    {
        var isNoContent = statusCode is StatusCodes.Status204NoContent or StatusCodes.Status205ResetContent;
        var hasBody = !isNoContent && responseText.Length > 0;
        var safeHeaders = ExtractSafeHeaders(responseHeaders);

        var isJson = false;
        JsonElement? jsonBody = null;
        string? rawBody = null;

        if (hasBody)
        {
            try
            {
                using var doc = JsonDocument.Parse(responseText);
                jsonBody = SanitizeJsonElement(doc.RootElement);
                isJson = true;
            }
            catch (JsonException)
            {
                rawBody = SanitizePlainText(responseText);
            }
        }

        var envelope = new StoredResponseEnvelope(
            EnvelopeVersion,
            hasBody,
            isJson,
            hasBody ? SanitizePlainText(contentType ?? "application/json; charset=utf-8") : null,
            safeHeaders,
            jsonBody,
            rawBody);

        return JsonSerializer.Serialize(envelope);
    }

    private static Dictionary<string, string>? ExtractSafeHeaders(IHeaderDictionary responseHeaders)
    {
        Dictionary<string, string>? safeHeaders = null;
        foreach (var headerName in PreservedHeaderNames)
        {
            if (responseHeaders.TryGetValue(headerName, out var values) && !string.IsNullOrEmpty(values.ToString()))
            {
                safeHeaders ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                safeHeaders[headerName] = SanitizePlainText(values.ToString());
            }
        }

        return safeHeaders;
    }

    private static JsonElement SanitizeJsonElement(JsonElement element)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer))
        {
            WriteSanitizedElement(writer, element);
        }

        using var doc = JsonDocument.Parse(buffer.WrittenMemory);
        return doc.RootElement.Clone();
    }

    private static void WriteSanitizedElement(Utf8JsonWriter writer, JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();
                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(SanitizePlainText(property.Name));
                    WriteSanitizedElement(writer, property.Value);
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();
                foreach (var item in element.EnumerateArray())
                {
                    WriteSanitizedElement(writer, item);
                }

                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                writer.WriteStringValue(SanitizePlainText(element.GetString() ?? string.Empty));
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    // Strips NUL characters (rejected by PostgreSQL jsonb with 22P05) and replaces lone UTF-16 surrogates.
    private static string SanitizePlainText(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        StringBuilder? sb = null;
        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];
            if (ch == '\0')
            {
                sb ??= new StringBuilder(value.Length).Append(value, 0, i);
                continue;
            }

            if (char.IsHighSurrogate(ch))
            {
                if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    sb?.Append(ch);
                    sb?.Append(value[i + 1]);
                    i++;
                }
                else
                {
                    sb ??= new StringBuilder(value.Length).Append(value, 0, i);
                    sb.Append('\uFFFD');
                }

                continue;
            }

            if (char.IsLowSurrogate(ch))
            {
                sb ??= new StringBuilder(value.Length).Append(value, 0, i);
                sb.Append('\uFFFD');
                continue;
            }

            sb?.Append(ch);
        }

        return sb?.ToString() ?? value;
    }

    private static long? ResolveUserId(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
            ? id
            : null;
    }

    private static async Task<string> ComputeRequestHashAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        AppendField(hasher, request.Method.ToUpperInvariant());
        AppendField(hasher, NormalizePath(request.Path.Value));
        AppendField(hasher, request.QueryString.Value ?? string.Empty);
        AppendField(hasher, request.ContentType ?? string.Empty);

        request.EnableBuffering();
        request.Body.Position = 0;

        var buffer = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
        {
            hasher.AppendData(buffer.AsSpan(0, read));
        }

        request.Body.Position = 0;
        return Convert.ToHexStringLower(hasher.GetHashAndReset());
    }

    private static void AppendField(IncrementalHash hasher, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        Span<byte> lengthPrefix = stackalloc byte[4];
        BitConverter.TryWriteBytes(lengthPrefix, bytes.Length);
        hasher.AppendData(lengthPrefix);
        hasher.AppendData(bytes);
    }

    private static async Task ReplayOrConflictAsync(
        HttpContext context,
        ClaveIdempotencia existing,
        string requestHash)
    {
        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status422UnprocessableEntity,
                ErrorCodes.IdempotencyKeyReutilizada,
                "La clave Idempotency-Key ya se usó con un cuerpo diferente.");
            return;
        }

        context.Response.StatusCode = existing.StatusCode;
        var isNoContent = existing.StatusCode is StatusCodes.Status204NoContent or StatusCodes.Status205ResetContent;

        StoredResponseEnvelope? envelope = null;
        try
        {
            envelope = JsonSerializer.Deserialize<StoredResponseEnvelope>(existing.ResponseJson);
        }
        catch (JsonException)
        {
            // Fallback below for legacy plain-JSON records.
        }

        if (envelope is { V: EnvelopeVersion })
        {
            if (envelope.Headers is not null)
            {
                foreach (var (name, value) in envelope.Headers)
                {
                    context.Response.Headers[name] = value;
                }
            }

            if (isNoContent || !envelope.HasBody)
            {
                return;
            }

            context.Response.ContentType = envelope.ContentType ?? "application/json; charset=utf-8";
            if (envelope.IsJson)
            {
                await context.Response.WriteAsync(envelope.Body?.GetRawText() ?? "null", context.RequestAborted);
            }
            else if (envelope.RawBody is not null)
            {
                await context.Response.WriteAsync(envelope.RawBody, context.RequestAborted);
            }

            return;
        }

        if (isNoContent)
        {
            return;
        }

        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(existing.ResponseJson, context.RequestAborted);
    }

    private static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message)
    {
        context.Response.StatusCode = statusCode;
        await context.Response.WriteAsJsonAsync(
            ApiErrorEnvelope.Create(code, message),
            context.RequestAborted);
    }
}
