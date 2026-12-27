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

    private sealed record StoredResponseEnvelope(
        int V,
        bool HasBody,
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
                await ReleaseReservationAsync(dbContext, reservation.Id, logger);
            }
        }

        var statusCode = context.Response.StatusCode;
        var isNoContent = statusCode is StatusCodes.Status204NoContent or StatusCodes.Status205ResetContent;

        // Read and persist using CancellationToken.None so a client disconnect post-commit cannot strand an in-flight lock.
        string responseText = string.Empty;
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
            try
            {
                await dbContext.ClavesIdempotencia
                    .Where(x => x.Id == reservation.Id)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(x => x.StatusCode, checked((short)statusCode))
                            .SetProperty(x => x.ResponseJson, envelopeJson)
                            .SetProperty(x => x.ExpiraEn, now.Add(KeyTtl)),
                        CancellationToken.None);
            }
            catch (Exception ex)
            {
                if (logger is not null)
                {
                    LogPersistFailed(logger, ex, reservation.Id);
                }

                await ReleaseReservationAsync(dbContext, reservation.Id, logger);
            }
        }
        else
        {
            await ReleaseReservationAsync(dbContext, reservation.Id, logger);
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
        HarrysDbContext dbContext,
        long reservationId,
        ILogger? logger)
    {
        try
        {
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
        return key.Length <= 120 ? key : key[..120];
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

    private static string SerializeEnvelope(
        int statusCode,
        string responseText,
        string? contentType,
        IHeaderDictionary responseHeaders)
    {
        var isNoContent = statusCode is StatusCodes.Status204NoContent or StatusCodes.Status205ResetContent;
        var hasBody = !isNoContent && responseText.Length > 0;

        Dictionary<string, string>? safeHeaders = null;
        foreach (var headerName in PreservedHeaderNames)
        {
            if (responseHeaders.TryGetValue(headerName, out var values) && !string.IsNullOrEmpty(values.ToString()))
            {
                safeHeaders ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                safeHeaders[headerName] = SanitizeJsonString(values.ToString());
            }
        }

        JsonElement? jsonBody = null;
        string? rawBody = null;

        if (hasBody)
        {
            var sanitized = SanitizeJsonString(responseText);
            try
            {
                using var doc = JsonDocument.Parse(sanitized);
                jsonBody = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                rawBody = sanitized;
            }
        }

        var envelope = new StoredResponseEnvelope(
            EnvelopeVersion,
            hasBody,
            hasBody ? SanitizeJsonString(contentType ?? "application/json; charset=utf-8") : null,
            safeHeaders,
            jsonBody,
            rawBody);

        return JsonSerializer.Serialize(envelope);
    }

    private static string SanitizeJsonString(string value) =>
        value.Contains('\0', StringComparison.Ordinal)
            ? value.Replace("\0", string.Empty, StringComparison.Ordinal)
            : value;

    private static long? ResolveUserId(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) && id > 0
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
            if (envelope.Body.HasValue)
            {
                await context.Response.WriteAsync(envelope.Body.Value.GetRawText(), context.RequestAborted);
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
