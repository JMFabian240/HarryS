using System.Net;
using System.Text.Json;
using Harrys.Api.Common.Configuration;
using Harrys.Api.Common.Errors;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class CommonInfrastructureTests
{
    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Levels.Add(logLevel);
    }

    [Fact]
    public void ResolveDefaultConnectionReadsNormalizedAspNetCoreKeyAndAppliesMaxPoolSize()
    {
        var configNormalized = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CONNECTION_STRINGS:DEFAULT"] = "Host=db;Database=harrys;Username=harrys_app;Password=secret",
            })
            .Build();

        var resolved = ConnectionStringHelper.ResolveDefaultConnection(configNormalized);
        Assert.Equal("Host=db;Database=harrys;Username=harrys_app;Password=secret", resolved);

        var pooled = ConnectionStringHelper.BuildPooledConnectionString(resolved);
        Assert.Contains("Maximum Pool Size=50", pooled, StringComparison.OrdinalIgnoreCase);

        var explicitPool = ConnectionStringHelper.BuildPooledConnectionString(
            "Host=db;Database=harrys;Maximum Pool Size=25");
        Assert.Contains("Maximum Pool Size=25", explicitPool, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Maximum Pool Size=50", explicitPool, StringComparison.OrdinalIgnoreCase);

        var explicitAlias = ConnectionStringHelper.BuildPooledConnectionString(
            "Host=db;Database=harrys;MaxPoolSize=30");
        Assert.Contains("Maximum Pool Size=30", explicitAlias, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Maximum Pool Size=50", explicitAlias, StringComparison.OrdinalIgnoreCase);

        var configLegacy = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CONNECTION_STRINGS__DEFAULT"] = "Host=legacy;Database=harrys",
            })
            .Build();
        Assert.Equal("Host=legacy;Database=harrys", ConnectionStringHelper.ResolveDefaultConnection(configLegacy));

        var configSection = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Host=section;Database=harrys",
            })
            .Build();
        Assert.Equal("Host=section;Database=harrys", ConnectionStringHelper.ResolveDefaultConnection(configSection));
    }

    [Fact]
    public async Task RequestIdMiddlewareRejectsTrailingNewline()
    {
        var middleware = new RequestIdMiddleware(_ => Task.CompletedTask);
        var ctx = new DefaultHttpContext();
        ctx.Request.Headers[RequestIdMiddleware.HeaderName] = "valid-id\n";

        await middleware.InvokeAsync(ctx);

        Assert.NotEqual("valid-id\n", ctx.TraceIdentifier);
        Assert.DoesNotContain("\n", ctx.TraceIdentifier, StringComparison.Ordinal);
        Assert.Matches("^[a-f0-9]{32}$", ctx.TraceIdentifier);
    }

    [Fact]
    public async Task GlobalExceptionHandlerHandlesClientCancellationWithoutErrorLogOr500()
    {
        var logger = new CapturingLogger<GlobalExceptionHandler>();
        var handler = new GlobalExceptionHandler(logger);

        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        var ctx = new DefaultHttpContext
        {
            RequestAborted = cts.Token,
        };
        ctx.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(ctx, new OperationCanceledException(cts.Token), cts.Token);

        Assert.True(handled);
        Assert.Equal(499, ctx.Response.StatusCode);
        Assert.DoesNotContain(LogLevel.Error, logger.Levels);
    }

    [Fact]
    public async Task HealthReturns503ErrorEnvelopeWhenUnconfiguredAnd404UsesErrorEnvelope()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("CONNECTION_STRINGS:DEFAULT", "");
                builder.UseSetting("CONNECTION_STRINGS__DEFAULT", "");
                builder.UseSetting("ConnectionStrings:Default", "");
            });

        using var client = factory.CreateClient();

        using var healthResponse = await client.GetAsync("/api/v1/health", ct);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, healthResponse.StatusCode);

        var healthJson = await healthResponse.Content.ReadAsStringAsync(ct);
        using (var doc = JsonDocument.Parse(healthJson))
        {
            var root = doc.RootElement;
            Assert.Equal(ErrorCodes.ServicioNoDisponible, root.GetProperty("code").GetString());
            var details = root.GetProperty("details");
            Assert.Equal("unhealthy", details.GetProperty("status").GetString());
            Assert.Equal("error", details.GetProperty("database").GetString());
            Assert.False(string.IsNullOrWhiteSpace(details.GetProperty("timestamp").GetString()));
        }

        // Fail-closed FallbackPolicy (S-26): unauthenticated requests to unknown routes return 401 envelope.
        using var notFoundResponse = await client.GetAsync("/api/v1/ruta-inexistente", ct);
        Assert.Equal(HttpStatusCode.Unauthorized, notFoundResponse.StatusCode);

        var notFoundJson = await notFoundResponse.Content.ReadAsStringAsync(ct);
        using (var doc = JsonDocument.Parse(notFoundJson))
        {
            Assert.Equal(ErrorCodes.SesionRequerida, doc.RootElement.GetProperty("code").GetString());
        }
    }
}
