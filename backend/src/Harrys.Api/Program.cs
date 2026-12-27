using System.Text.Json;
using Harrys.Api.Common.Configuration;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Idempotency;
using Harrys.Api.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(new JsonFormatter());
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

var defaultConnection = ConnectionStringHelper.ResolveDefaultConnection(builder.Configuration);
var healthChecks = builder.Services.AddHealthChecks();

if (!string.IsNullOrWhiteSpace(defaultConnection))
{
    var pooledConnection = ConnectionStringHelper.BuildPooledConnectionString(defaultConnection);
    builder.Services.AddDbContext<HarrysDbContext>(options =>
        options.UseNpgsql(pooledConnection));
    healthChecks.AddNpgSql(pooledConnection, name: "postgresql");
}
else
{
    if (builder.Environment.IsProduction())
    {
        throw new InvalidOperationException(
            "CONNECTION_STRINGS__DEFAULT is required in Production environment.");
    }

    builder.Services.AddDbContext<HarrysDbContext>(options =>
        options.UseNpgsql());
    healthChecks.AddCheck(
        "postgresql",
        () => HealthCheckResult.Unhealthy("PostgreSQL no está configurado."));
}

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddOpenApi();
}

var app = builder.Build();

app.UseMiddleware<RequestIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;
    if (response.HasStarted)
    {
        return;
    }

    var (code, message) = response.StatusCode switch
    {
        StatusCodes.Status401Unauthorized => (ErrorCodes.SesionRequerida, "Debes iniciar sesión para continuar."),
        StatusCodes.Status403Forbidden => (ErrorCodes.AccesoDenegado, "No tienes permisos para ejecutar esta operación."),
        StatusCodes.Status404NotFound => (ErrorCodes.RecursoNoEncontrado, "El recurso no existe o no pertenece a tu cuenta."),
        StatusCodes.Status405MethodNotAllowed => (ErrorCodes.ValidacionInvalida, "Método HTTP no permitido."),
        _ => (string.Empty, string.Empty),
    };

    if (code.Length == 0)
    {
        return;
    }

    await response.WriteAsJsonAsync(
        ApiErrorEnvelope.Create(code, message),
        statusCodeContext.HttpContext.RequestAborted);
});

// NOTE: When Auth/CSRF/RateLimiter are added in T4, place UseAuthentication(), UseAuthorization(),
// CSRF validation, and UseRateLimiter() BEFORE IdempotencyMiddleware.
app.UseMiddleware<IdempotencyMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

app.MapHealthChecks("/api/v1/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        var timeProvider = context.RequestServices.GetRequiredService<TimeProvider>();
        var timestamp = timeProvider.GetUtcNow().ToString("O");
        var isHealthy = report.Status == HealthStatus.Healthy;

        context.Response.ContentType = "application/json; charset=utf-8";

        if (isHealthy)
        {
            var payload = new
            {
                status = "healthy",
                database = "ok",
                timestamp,
            };
            await context.Response.WriteAsync(JsonSerializer.Serialize(payload), context.RequestAborted);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        var errorPayload = ApiErrorEnvelope.Create(
            ErrorCodes.ServicioNoDisponible,
            "Servicio temporalmente no disponible.",
            new Dictionary<string, object?>
            {
                ["status"] = "unhealthy",
                ["database"] = "error",
                ["timestamp"] = timestamp,
            });
        await context.Response.WriteAsJsonAsync(errorPayload, context.RequestAborted);
    },
});

app.Run();

public partial class Program;
