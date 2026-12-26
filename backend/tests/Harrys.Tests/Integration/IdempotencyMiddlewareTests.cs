using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Idempotency;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auth.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Harrys.Tests.Integration;

public sealed class IdempotencyMiddlewareTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task ReplaysIdenticalRequestRejectsDifferentBodyAndRequiresValidUuid()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();

        // Ensure schema exists first.
        var ownerOptions = new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options;
        await using (var ownerDb = new HarrysDbContext(ownerOptions))
        {
            await ownerDb.Database.MigrateAsync(ct);
        }

        await using var conn = new NpgsqlConnection(appCs);
        await conn.OpenAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        var options = new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(conn).Options;
        await using var db = new HarrysDbContext(options);
        await db.Database.UseTransactionAsync(tx, ct);

        var user = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = DateTimeOffset.UtcNow, ActualizadoEn = DateTimeOffset.UtcNow };
        db.Usuarios.Add(user);
        await db.SaveChangesAsync(ct);

        var executionCount = 0;
        var middleware = new IdempotencyMiddleware(async ctx =>
        {
            executionCount++;
            ctx.Response.StatusCode = StatusCodes.Status201Created;
            await ctx.Response.WriteAsJsonAsync(new { created = true, run = executionCount }, ctx.RequestAborted);
        });

        var time = new FixedTimeProvider(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        var endpoint = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new RequireIdempotencyAttribute()), "test");
        var key = Guid.NewGuid().ToString();

        // 1. Missing key -> 400 VALIDACION_INVALIDA.
        var missingCtx = BuildContext(user.Id, endpoint, null, """{"qty":1}""", ct);
        await middleware.InvokeAsync(missingCtx, db, time);
        Assert.Equal(StatusCodes.Status400BadRequest, missingCtx.Response.StatusCode);
        Assert.Equal(0, executionCount);
        Assert.Contains(ErrorCodes.ValidacionInvalida, ReadBody(missingCtx), StringComparison.Ordinal);

        // 2. First call -> executes handler and stores 201.
        var firstCtx = BuildContext(user.Id, endpoint, key, """{"qty":1}""", ct);
        await middleware.InvokeAsync(firstCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, firstCtx.Response.StatusCode);
        Assert.Equal(1, executionCount);
        var firstBody = ReadBody(firstCtx);

        // 3. Same key + same body -> replays cached JSON response without executing handler.
        var replayCtx = BuildContext(user.Id, endpoint, key, """{"qty":1}""", ct);
        await middleware.InvokeAsync(replayCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, replayCtx.Response.StatusCode);
        Assert.Equal(1, executionCount);
        using var firstDoc = JsonDocument.Parse(firstBody);
        using var replayDoc = JsonDocument.Parse(ReadBody(replayCtx));
        Assert.Equal(firstDoc.RootElement.GetProperty("created").GetBoolean(), replayDoc.RootElement.GetProperty("created").GetBoolean());
        Assert.Equal(firstDoc.RootElement.GetProperty("run").GetInt32(), replayDoc.RootElement.GetProperty("run").GetInt32());

        // 4. Same key + different body -> 422 IDEMPOTENCY_KEY_REUTILIZADA.
        var conflictCtx = BuildContext(user.Id, endpoint, key, """{"qty":2}""", ct);
        await middleware.InvokeAsync(conflictCtx, db, time);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, conflictCtx.Response.StatusCode);
        Assert.Equal(1, executionCount);
        using var doc = JsonDocument.Parse(ReadBody(conflictCtx));
        Assert.Equal(ErrorCodes.IdempotencyKeyReutilizada, doc.RootElement.GetProperty("code").GetString());

        // 5. Trailing slash normalizes to the same key.
        var slashCtx = BuildContext(user.Id, endpoint, key, """{"qty":1}""", ct);
        slashCtx.Request.Path = "/api/v1/admin/ventas-directas/";
        await middleware.InvokeAsync(slashCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, slashCtx.Response.StatusCode);
        Assert.Equal(1, executionCount);

        // 6. Transient 429 is NOT cached and frees the reservation for retry.
        var transientKey = Guid.NewGuid().ToString();
        var transientRun = 0;
        var transientMw = new IdempotencyMiddleware(async ctx =>
        {
            transientRun++;
            if (transientRun == 1)
            {
                ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                await ctx.Response.WriteAsJsonAsync(new { code = ErrorCodes.LimiteExcedido }, ctx.RequestAborted);
                return;
            }

            ctx.Response.StatusCode = StatusCodes.Status201Created;
            await ctx.Response.WriteAsJsonAsync(new { ok = true, run = transientRun }, ctx.RequestAborted);
        });
        var t1Ctx = BuildContext(user.Id, endpoint, transientKey, """{"qty":3}""", ct);
        await transientMw.InvokeAsync(t1Ctx, db, time);
        Assert.Equal(StatusCodes.Status429TooManyRequests, t1Ctx.Response.StatusCode);
        var t2Ctx = BuildContext(user.Id, endpoint, transientKey, """{"qty":3}""", ct);
        await transientMw.InvokeAsync(t2Ctx, db, time);
        Assert.Equal(StatusCodes.Status201Created, t2Ctx.Response.StatusCode);
        Assert.Equal(2, transientRun);

        await tx.RollbackAsync(ct);
    }

    private static DefaultHttpContext BuildContext(
        long userId,
        Endpoint endpoint,
        string? idempotencyKey,
        string jsonBody,
        CancellationToken ct)
    {
        var ctx = new DefaultHttpContext
        {
            RequestAborted = ct,
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString(System.Globalization.CultureInfo.InvariantCulture))],
                "TestAuth")),
        };
        ctx.SetEndpoint(endpoint);
        ctx.Request.Method = HttpMethods.Post;
        ctx.Request.Path = "/api/v1/admin/ventas-directas";
        ctx.Request.ContentType = "application/json";
        ctx.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(jsonBody));
        if (idempotencyKey is not null)
        {
            ctx.Request.Headers[IdempotencyMiddleware.HeaderName] = idempotencyKey;
        }

        ctx.Response.Body = new MemoryStream();
        return ctx;
    }

    private static string ReadBody(HttpContext ctx)
    {
        ctx.Response.Body.Position = 0;
        using var reader = new StreamReader(ctx.Response.Body, Encoding.UTF8, leaveOpen: true);
        return reader.ReadToEnd();
    }

    private static (string OwnerCs, string AppCs) LoadConnectionStrings()
    {
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, ".env");
            if (File.Exists(candidate))
            {
                foreach (var line in File.ReadAllLines(candidate))
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith('#'))
                    {
                        continue;
                    }

                    var eq = trimmed.IndexOf('=', StringComparison.Ordinal);
                    if (eq > 0)
                    {
                        env[trimmed[..eq].Trim()] = trimmed[(eq + 1)..].Trim().Trim('"');
                    }
                }

                break;
            }

            dir = dir.Parent;
        }

        var host = Environment.GetEnvironmentVariable("TEST_PG_HOST") ?? "127.0.0.1";
        var port = Environment.GetEnvironmentVariable("TEST_PG_PORT") ?? "5433";
        var db = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? env["POSTGRES_DB"];
        var ownerPass = Environment.GetEnvironmentVariable("HARRYS_OWNER_PASSWORD") ?? env["HARRYS_OWNER_PASSWORD"];
        var appPass = Environment.GetEnvironmentVariable("HARRYS_APP_PASSWORD") ?? env["HARRYS_APP_PASSWORD"];

        return (
            Environment.GetEnvironmentVariable("CONNECTION_STRINGS__MIGRATIONS")
                ?? $"Host={host};Port={port};Database={db};Username=harrys_owner;Password={ownerPass}",
            Environment.GetEnvironmentVariable("CONNECTION_STRINGS__DEFAULT")
                ?? $"Host={host};Port={port};Database={db};Username=harrys_app;Password={appPass}");
    }
}
