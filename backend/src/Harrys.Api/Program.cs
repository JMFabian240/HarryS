using System.Text.Json;
using Harrys.Api.Cli;
using Harrys.Api.Common.Configuration;
using Harrys.Api.Common.Email;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Idempotency;
using Harrys.Api.Common.Security;
using Harrys.Api.Data;
using Harrys.Api.Infrastructure.BackgroundWorkers;
using Harrys.Api.Infrastructure.Email;
using Harrys.Api.Modules.Auditoria.Services;
using Harrys.Api.Modules.Auth.Endpoints;
using Harrys.Api.Modules.Auth.Infrastructure;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Configuracion.Endpoints;
using Harrys.Api.Modules.Configuracion.Services;
using Harrys.Api.Modules.Notifications.Endpoints;
using Harrys.Api.Modules.Notifications.Services;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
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

var isCliCommand = CliCommandRunner.IsCliCommand(args);
var requireStrictEnvironment = !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing");
var smtpOptions = new SmtpOptions();
var authOptions = new AuthOptions();
if (!isCliCommand)
{
    smtpOptions = SmtpOptionsBinder.Bind(builder.Configuration);
    SmtpOptionsValidator.ValidateForEnvironment(smtpOptions, allowInsecureLocalSmtp: !requireStrictEnvironment);
    builder.Services.Configure<SmtpOptions>(opts => SmtpOptionsBinder.Apply(builder.Configuration, opts));

    authOptions = AuthOptionsBinder.Bind(builder.Configuration);
    AuthOptionsValidator.ValidateForEnvironment(authOptions, requireStrictEnvironment);
    builder.Services.AddHarrysAuthInfrastructure(builder.Configuration, authOptions, requireStrictEnvironment);
    builder.Services.Configure<ForwardedHeadersOptions>(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        options.ForwardLimit = 1;
        var (proxyAddresses, proxyNetworks) = AuthOptionsBinder.ParseTrustedProxies(authOptions.TrustedProxies);
        if (requireStrictEnvironment || proxyAddresses.Count > 0 || proxyNetworks.Count > 0)
        {
            options.KnownProxies.Clear();
            options.KnownIPNetworks.Clear();
        }

        foreach (var proxyIp in proxyAddresses)
        {
            options.KnownProxies.Add(proxyIp);
        }

        foreach (var network in proxyNetworks)
        {
            options.KnownIPNetworks.Add(network);
        }
    });
}
else
{
    builder.Services.Configure<SmtpOptions>(_ => { });
    builder.Services.Configure<AuthOptions>(_ => { });
}

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IPasswordHasher, Argon2idPasswordHasher>();
builder.Services.AddScoped<IAuditoriaService, AuditoriaService>();
builder.Services.AddScoped<IConfiguracionService, ConfiguracionService>();
builder.Services.AddScoped<IEmailSender, MailKitEmailSender>();
builder.Services.AddScoped<INotificationOutboxService, NotificationOutboxService>();
builder.Services.AddScoped<IOutboxProcessor, OutboxProcessor>();
builder.Services.AddScoped<IAvisosService, AvisosService>();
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

    if (!isCliCommand && smtpOptions.EnableOutboxWorker)
    {
        builder.Services.AddHostedService<OutboxWorker>();
    }
}
else
{
    if (requireStrictEnvironment)
    {
        throw new InvalidOperationException(
            "CONNECTION_STRINGS__DEFAULT is required in non-Development/Testing environments.");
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

await using var app = builder.Build();

if (isCliCommand)
{
    await using var scope = app.Services.CreateAsyncScope();
    var runner = new CliCommandRunner(
        scope.ServiceProvider.GetRequiredService<HarrysDbContext>(),
        scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
        scope.ServiceProvider.GetRequiredService<IAuditoriaService>(),
        scope.ServiceProvider.GetRequiredService<IConfiguration>(),
        scope.ServiceProvider.GetRequiredService<TimeProvider>(),
        app.Environment.EnvironmentName,
        Console.Out,
        Console.Error);
    Environment.ExitCode = await runner.RunAsync(args);
    return;
}

app.UseForwardedHeaders();
app.UseMiddleware<RequestIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseMiddleware<AdminNoStoreMiddleware>();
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

app.UseMiddleware<OriginCheckMiddleware>();
app.UseAuthentication();
app.UseMiddleware<CsrfAndOriginMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<IdempotencyMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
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
}).AllowAnonymous();

app.MapAuthCsrfEndpoints();
app.MapConfiguracionEndpoints();
app.MapAvisosEndpoints();
app.MapAdminAvisosEndpoints();

app.Run();

public partial class Program;
