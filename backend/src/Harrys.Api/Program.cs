using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Idempotency;
using Harrys.Api.Data;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Npgsql;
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

var defaultConnection = builder.Configuration["CONNECTION_STRINGS__DEFAULT"]
    ?? builder.Configuration.GetConnectionString("Default")
    ?? string.Empty;

var healthChecks = builder.Services.AddHealthChecks();
if (!string.IsNullOrWhiteSpace(defaultConnection))
{
    var csBuilder = new NpgsqlConnectionStringBuilder(defaultConnection);
    if (!defaultConnection.Contains("Maximum Pool Size", StringComparison.OrdinalIgnoreCase)
        && !defaultConnection.Contains("MaxPoolSize", StringComparison.OrdinalIgnoreCase))
    {
        csBuilder.MaxPoolSize = 50;
    }

    var pooledConnection = csBuilder.ConnectionString;
    builder.Services.AddDbContext<HarrysDbContext>(options =>
        options.UseNpgsql(pooledConnection));
    healthChecks.AddNpgSql(pooledConnection, name: "postgresql");
}
else
{
    builder.Services.AddDbContext<HarrysDbContext>(options =>
        options.UseNpgsql());
}

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddOpenApi();
}

var app = builder.Build();

app.UseMiddleware<RequestIdMiddleware>();
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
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
        context.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString(),
            timestamp = TimeProvider.System.GetUtcNow().ToString("O"),
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    },
});

app.Run();

public partial class Program;
