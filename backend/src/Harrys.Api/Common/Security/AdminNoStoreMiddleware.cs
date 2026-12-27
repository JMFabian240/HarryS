using Microsoft.Net.Http.Headers;

namespace Harrys.Api.Common.Security;

/// <summary>
/// Enforces <c>Cache-Control: private, no-store</c> on <c>/api/v1/admin/*</c> responses (PS-23).
/// Must be registered BEFORE <c>app.UseExceptionHandler()</c> so that, due to LIFO execution of
/// <see cref="HttpResponse.OnStarting"/>, this callback runs AFTER
/// <c>ExceptionHandlerMiddlewareImpl.ClearCacheHeaders</c> and also covers <c>UseStatusCodePages</c>.
/// </summary>
// TODO: [2026-12-27] Extender cobertura PS-23 a rutas autenticadas de cliente cuando T4 incorpore Auth.
public sealed class AdminNoStoreMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Request.Path.StartsWithSegments("/api/v1/admin", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.OnStarting(static state =>
            {
                var response = (HttpResponse)state;
                response.Headers[HeaderNames.CacheControl] = "private, no-store";
                return Task.CompletedTask;
            }, context.Response);
        }

        return next(context);
    }
}
