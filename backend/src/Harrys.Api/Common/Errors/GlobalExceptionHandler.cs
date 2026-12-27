using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace Harrys.Api.Common.Errors;

public sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Unhandled exception for {Method} {Path}")]
    private partial void LogUnhandledException(Exception exception, string method, PathString path);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lock timeout (55P03) for {Method} {Path}")]
    private partial void LogLockTimeout(string method, PathString path);

    [LoggerMessage(Level = LogLevel.Information, Message = "Domain error {Code} ({StatusCode}) for {Method} {Path}")]
    private partial void LogDomainError(string code, int statusCode, string method, PathString path);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Client canceled request for {Method} {Path}")]
    private partial void LogClientCanceled(string method, PathString path);

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(exception);

        if (httpContext.Response.HasStarted)
        {
            return false;
        }

        // ExceptionHandlerMiddleware clears headers before calling TryHandleAsync; preserve no-store on admin routes (PS-23).
        if (httpContext.Request.Path.StartsWithSegments("/api/v1/admin", StringComparison.OrdinalIgnoreCase))
        {
            httpContext.Response.Headers.CacheControl = "private, no-store";
        }

        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            LogClientCanceled(httpContext.Request.Method, httpContext.Request.Path);
            httpContext.Response.StatusCode = 499;
            return true;
        }

        if (exception is ApiDomainException domainException)
        {
            LogDomainError(
                domainException.Code,
                domainException.StatusCode,
                httpContext.Request.Method,
                httpContext.Request.Path);

            httpContext.Response.StatusCode = domainException.StatusCode;
            await httpContext.Response.WriteAsJsonAsync(
                ApiErrorEnvelope.Create(domainException.Code, domainException.Message, domainException.Details),
                cancellationToken);
            return true;
        }

        if (FindPostgresException(exception) is { SqlState: PostgresErrorCodes.LockNotAvailable })
        {
            LogLockTimeout(httpContext.Request.Method, httpContext.Request.Path);

            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(
                ApiErrorEnvelope.Create(
                    ErrorCodes.OcupadoReintentar,
                    "El sistema está procesando una solicitud concurrente; intenta de nuevo."),
                cancellationToken);
            return true;
        }

        LogUnhandledException(exception, httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(
            ApiErrorEnvelope.Create(
                ErrorCodes.ErrorInterno,
                "Ocurrió un error inesperado al procesar la solicitud."),
            cancellationToken);
        return true;
    }

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException pgException)
            {
                return pgException;
            }
        }

        return null;
    }
}
