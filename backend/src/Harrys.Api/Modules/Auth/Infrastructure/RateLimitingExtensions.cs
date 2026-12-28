using System.Globalization;
using System.Threading.RateLimiting;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Modules.Auth.Models;

namespace Harrys.Api.Modules.Auth.Infrastructure;

/// <summary>
/// Configures ASP.NET Core RateLimiter policies aligned with politica-seguridad-harrys.md §9.1 (PS-33, PS-37).
/// Primary control partitions by account ID (avoiding campus NAT false positives); IP acts only as an abuse cap.
/// </summary>
public static class RateLimitingExtensions
{
    public static IServiceCollection AddHarrysRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var options = new RateLimitOptions();
        configuration.GetSection("RateLimiting").Bind(options);
        services.AddSingleton(options);

        services.AddRateLimiter(limiterOptions =>
        {
            limiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiterOptions.OnRejected = async (context, cancellationToken) =>
            {
                var retryAfterSeconds = 1;
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    retryAfterSeconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
                }

                context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                context.HttpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

                await context.HttpContext.Response.WriteAsJsonAsync(
                    ApiErrorEnvelope.Create(
                        ErrorCodes.LimiteExcedido,
                        "Demasiadas solicitudes. Espera un momento e intenta de nuevo."),
                    cancellationToken);
            };

            limiterOptions.AddPolicy(RateLimitPolicyNames.AuthLogin, ctx =>
                FixedWindow(GetIpKey(ctx), options.AuthLoginIpPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AuthSegundoFactor, ctx =>
                FixedWindow(GetIpKey(ctx), options.AuthSegundoFactorIpPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AuthRegistro, ctx =>
                FixedWindow(GetIpKey(ctx), options.AuthRegistroIpPerHour, TimeSpan.FromHours(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AuthVerificarOtp, ctx =>
                FixedWindow(GetIpKey(ctx), options.AuthVerificarOtpIpPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AuthReenvioOtp, ctx =>
                FixedWindow(GetIpKey(ctx), options.AuthReenvioOtpIpPerHour, TimeSpan.FromHours(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AuthRecuperar, ctx =>
                FixedWindow(GetIpKey(ctx), options.AuthRecuperarIpPerHour, TimeSpan.FromHours(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.PublicoLectura, ctx =>
                FixedWindow(GetIpKey(ctx), options.PublicoLecturaIpPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AvisosLectura, ctx =>
                ctx.User.TryGetUsuarioId(out var usuarioId)
                    ? FixedWindow($"user:{usuarioId.ToString(CultureInfo.InvariantCulture)}", options.ClienteLecturaPerMinute, TimeSpan.FromMinutes(1))
                    : FixedWindow(GetIpKey(ctx), options.PublicoLecturaIpPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.ClienteLectura, ctx =>
                FixedWindow(GetAccountOrIpKey(ctx), options.ClienteLecturaPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.CambiosCuenta, ctx =>
                FixedWindow(GetAccountOrIpKey(ctx), options.CambiosCuentaPerHour, TimeSpan.FromHours(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.Admin, ctx =>
                FixedWindow(GetAccountOrIpKey(ctx), options.AdminPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.AdminSubidaImagen, ctx =>
                FixedWindow(GetAccountOrIpKey(ctx), options.AdminSubidaImagenPerMinute, TimeSpan.FromMinutes(1)));

            limiterOptions.AddPolicy(RateLimitPolicyNames.ClienteOperaciones, ctx =>
                RateLimitPartition.Get(
                    GetAccountOrIpKey(ctx),
                    key => new ChainedRateLimiter(
                        new ConcurrencyLimiter(new ConcurrencyLimiterOptions
                        {
                            PermitLimit = Math.Max(1, options.ClienteOperacionesConcurrency),
                            QueueLimit = 0,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        }),
                        new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = Math.Max(1, options.ClienteOperacionesPerMinute),
                            Window = TimeSpan.FromMinutes(1),
                            QueueLimit = 0,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        }))));
        });

        return services;
    }

    private static RateLimitPartition<string> FixedWindow(string partitionKey, int permitLimit, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, permitLimit),
                Window = window,
                QueueLimit = 0,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
            });

    private static string GetAccountOrIpKey(HttpContext context) =>
        context.User.TryGetUsuarioId(out var usuarioId)
            ? $"user:{usuarioId.ToString(CultureInfo.InvariantCulture)}"
            : GetIpKey(context);

    private static string GetIpKey(HttpContext context) =>
        $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

    private sealed class ChainedRateLimiter(RateLimiter first, RateLimiter second) : RateLimiter
    {
        public override TimeSpan? IdleDuration =>
            first.IdleDuration is { } a && second.IdleDuration is { } b
                ? (a < b ? a : b)
                : null;

        public override RateLimiterStatistics? GetStatistics() => second.GetStatistics();

        protected override RateLimitLease AttemptAcquireCore(int permitCount)
        {
            var firstLease = first.AttemptAcquire(permitCount);
            if (!firstLease.IsAcquired)
            {
                return firstLease;
            }

            RateLimitLease secondLease;
            try
            {
                secondLease = second.AttemptAcquire(permitCount);
            }
            catch
            {
                firstLease.Dispose();
                throw;
            }

            if (!secondLease.IsAcquired)
            {
                firstLease.Dispose();
                return secondLease;
            }

            return new CombinedLease(firstLease, secondLease);
        }

        protected override async ValueTask<RateLimitLease> AcquireAsyncCore(int permitCount, CancellationToken cancellationToken)
        {
            var firstLease = await first.AcquireAsync(permitCount, cancellationToken);
            if (!firstLease.IsAcquired)
            {
                return firstLease;
            }

            RateLimitLease secondLease;
            try
            {
                secondLease = await second.AcquireAsync(permitCount, cancellationToken);
            }
            catch
            {
                firstLease.Dispose();
                throw;
            }

            if (!secondLease.IsAcquired)
            {
                firstLease.Dispose();
                return secondLease;
            }

            return new CombinedLease(firstLease, secondLease);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                first.Dispose();
                second.Dispose();
            }

            base.Dispose(disposing);
        }

        private sealed class CombinedLease(RateLimitLease first, RateLimitLease second) : RateLimitLease
        {
            public override bool IsAcquired => first.IsAcquired && second.IsAcquired;

            public override IEnumerable<string> MetadataNames => first.MetadataNames.Concat(second.MetadataNames);

            public override bool TryGetMetadata(string metadataName, out object? metadata) =>
                first.TryGetMetadata(metadataName, out metadata) || second.TryGetMetadata(metadataName, out metadata);

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    second.Dispose();
                    first.Dispose();
                }

                base.Dispose(disposing);
            }
        }
    }
}
