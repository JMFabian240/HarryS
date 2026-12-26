using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Harrys.Api.Common.Idempotency;

public sealed class IdempotencyMiddleware(RequestDelegate next)
{
    public const string HeaderName = "Idempotency-Key";
    private const short InFlightStatusCode = 0;
    private static readonly TimeSpan KeyTtl = TimeSpan.FromHours(24);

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

        var rawKey = context.Request.Headers[HeaderName].ToString();
        if (!Guid.TryParseExact(rawKey, "D", out var claveUuid) || claveUuid == Guid.Empty)
        {
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidacionInvalida,
                "La cabecera Idempotency-Key debe ser un UUID válido.");
            return;
        }

        var endpointPath = NormalizePath(context.Request.Path.Value);
        var requestHash = await ComputeRequestHashAsync(context.Request, context.RequestAborted);
        var now = timeProvider.GetUtcNow();

        // Reserve the idempotency slot atomically BEFORE running the handler so concurrent
        // duplicate requests cannot execute side effects twice.
        var reservation = await TryReserveAsync(
            dbContext,
            userId.Value,
            endpointPath,
            claveUuid,
            requestHash,
            now,
            context.RequestAborted);

        if (reservation is null)
        {
            var existing = await dbContext.ClavesIdempotencia
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.UsuarioId == userId.Value && x.Endpoint == endpointPath && x.ClaveUuid == claveUuid,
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
                endpointPath,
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
                await ReleaseReservationAsync(dbContext, reservation.Id);
            }
        }

        buffer.Position = 0;
        var responseText = await new StreamReader(buffer, Encoding.UTF8).ReadToEndAsync(context.RequestAborted);
        var statusCode = context.Response.StatusCode;

        // Only cache successful 2xx responses (never transient 401/403/408/409/429 or 5xx).
        if (statusCode is >= 200 and < 300)
        {
            var storedJson = ToValidJsonPayload(responseText);
            await dbContext.ClavesIdempotencia
                .Where(x => x.Id == reservation.Id)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(x => x.StatusCode, checked((short)statusCode))
                        .SetProperty(x => x.ResponseJson, storedJson),
                    context.RequestAborted);
        }
        else
        {
            await ReleaseReservationAsync(dbContext, reservation.Id);
        }

        buffer.Position = 0;
        await buffer.CopyToAsync(originalBody, context.RequestAborted);
    }

    private static async Task<ClaveIdempotencia?> TryReserveAsync(
        HarrysDbContext dbContext,
        long usuarioId,
        string endpointPath,
        Guid claveUuid,
        string requestHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var record = new ClaveIdempotencia
        {
            UsuarioId = usuarioId,
            Endpoint = endpointPath,
            ClaveUuid = claveUuid,
            RequestHash = requestHash,
            StatusCode = InFlightStatusCode,
            ResponseJson = "{}",
            ExpiraEn = now.Add(KeyTtl),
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

    private static async Task ReleaseReservationAsync(HarrysDbContext dbContext, long reservationId)
    {
        await dbContext.ClavesIdempotencia
            .Where(x => x.Id == reservationId && x.StatusCode == InFlightStatusCode)
            .ExecuteDeleteAsync(CancellationToken.None);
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

    private static string ToValidJsonPayload(string responseText)
    {
        if (string.IsNullOrWhiteSpace(responseText))
        {
            return "{}";
        }

        try
        {
            using var _ = JsonDocument.Parse(responseText);
            return responseText;
        }
        catch (JsonException)
        {
            return JsonSerializer.Serialize(new { raw = responseText });
        }
    }

    private static long? ResolveUserId(ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        return long.TryParse(raw, out var id) ? id : null;
    }

    private static async Task<string> ComputeRequestHashAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        request.EnableBuffering();
        request.Body.Position = 0;
        var hashBytes = await SHA256.HashDataAsync(request.Body, cancellationToken);
        request.Body.Position = 0;
        return Convert.ToHexStringLower(hashBytes);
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
