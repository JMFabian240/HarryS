using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Idempotency;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auth.Entities;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace Harrys.Tests.Integration;

[Collection(PostgresIntegrationGroup.Name)]
public sealed class IdempotencyMiddlewareTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task ReplaysIdenticalRequestPreservesHeadersSupports204AndValidatesContract()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();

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

        var userA = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = DateTimeOffset.UtcNow, ActualizadoEn = DateTimeOffset.UtcNow };
        var userB = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = DateTimeOffset.UtcNow, ActualizadoEn = DateTimeOffset.UtcNow };
        db.Usuarios.AddRange(userA, userB);
        await db.SaveChangesAsync(ct);

        var executionCount = 0;
        var middleware = new IdempotencyMiddleware(async ctx =>
        {
            executionCount++;
            ctx.Response.StatusCode = StatusCodes.Status201Created;
            ctx.Response.Headers.CacheControl = "private, no-store";
            ctx.Response.Headers.Location = $"/api/v1/admin/ventas-directas/{executionCount}";
            await ctx.Response.WriteAsJsonAsync(new { created = true, run = executionCount }, ctx.RequestAborted);
        });

        var time = new FixedTimeProvider(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero));
        var endpoint = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new RequireIdempotencyAttribute()), "test");
        var key = Guid.NewGuid().ToString();

        // 1. Missing Idempotency-Key -> optional per OpenAPI common.yaml, passes straight through (PR6-C3).
        var missingCtx = BuildContext(userA.Id, endpoint, null, """{"qty":1}""", ct);
        await middleware.InvokeAsync(missingCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, missingCtx.Response.StatusCode);
        Assert.Equal(1, executionCount);

        // 2. Empty/invalid/multi-value header -> 400 VALIDACION_INVALIDA.
        var emptyCtx = BuildContext(userA.Id, endpoint, "", """{"qty":1}""", ct);
        await middleware.InvokeAsync(emptyCtx, db, time);
        Assert.Equal(StatusCodes.Status400BadRequest, emptyCtx.Response.StatusCode);
        Assert.Contains(ErrorCodes.ValidacionInvalida, ReadBody(emptyCtx), StringComparison.Ordinal);

        var multiCtx = BuildContext(userA.Id, endpoint, null, """{"qty":1}""", ct);
        multiCtx.Request.Headers[IdempotencyMiddleware.HeaderName] = new Microsoft.Extensions.Primitives.StringValues([Guid.NewGuid().ToString(), Guid.NewGuid().ToString()]);
        await middleware.InvokeAsync(multiCtx, db, time);
        Assert.Equal(StatusCodes.Status400BadRequest, multiCtx.Response.StatusCode);
        Assert.Equal(1, executionCount);

        // 3. Unauthenticated or non-positive userId -> 401 SESION_REQUERIDA (PR6-W3).
        var unauthCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct, authenticated: false);
        await middleware.InvokeAsync(unauthCtx, db, time);
        Assert.Equal(StatusCodes.Status401Unauthorized, unauthCtx.Response.StatusCode);
        Assert.Contains(ErrorCodes.SesionRequerida, ReadBody(unauthCtx), StringComparison.Ordinal);

        var zeroIdCtx = BuildContext(0, endpoint, key, """{"qty":1}""", ct);
        await middleware.InvokeAsync(zeroIdCtx, db, time);
        Assert.Equal(StatusCodes.Status401Unauthorized, zeroIdCtx.Response.StatusCode);

        // 4. First keyed call -> executes handler and stores 201 + safe headers.
        var firstCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct);
        await middleware.InvokeAsync(firstCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, firstCtx.Response.StatusCode);
        Assert.Equal(2, executionCount);
        var firstBody = ReadBody(firstCtx);

        // 5. Same key + same body -> replays 201 + Cache-Control + Location (PR6-C5).
        var replayCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct);
        await middleware.InvokeAsync(replayCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, replayCtx.Response.StatusCode);
        Assert.Equal(2, executionCount);
        Assert.Equal("private, no-store", replayCtx.Response.Headers.CacheControl.ToString());
        Assert.Equal("/api/v1/admin/ventas-directas/2", replayCtx.Response.Headers.Location.ToString());
        using var firstDoc = JsonDocument.Parse(firstBody);
        using var replayDoc = JsonDocument.Parse(ReadBody(replayCtx));
        Assert.Equal(firstDoc.RootElement.GetProperty("run").GetInt32(), replayDoc.RootElement.GetProperty("run").GetInt32());

        // 6. Same key + different body -> 422 IDEMPOTENCY_KEY_REUTILIZADA.
        var conflictCtx = BuildContext(userA.Id, endpoint, key, """{"qty":2}""", ct);
        await middleware.InvokeAsync(conflictCtx, db, time);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, conflictCtx.Response.StatusCode);
        Assert.Equal(2, executionCount);
        using var doc = JsonDocument.Parse(ReadBody(conflictCtx));
        Assert.Equal(ErrorCodes.IdempotencyKeyReutilizada, doc.RootElement.GetProperty("code").GetString());

        // 7. Same key + different query string -> 422 IDEMPOTENCY_KEY_REUTILIZADA (PR6-W3).
        var queryConflictCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct);
        queryConflictCtx.Request.QueryString = new QueryString("?canal=WEB");
        await middleware.InvokeAsync(queryConflictCtx, db, time);
        Assert.Equal(StatusCodes.Status422UnprocessableEntity, queryConflictCtx.Response.StatusCode);
        Assert.Equal(2, executionCount);

        // 8. Different HTTP method scopes separately (PR6-W3).
        var putCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct);
        putCtx.Request.Method = HttpMethods.Put;
        await middleware.InvokeAsync(putCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, putCtx.Response.StatusCode);
        Assert.Equal(3, executionCount);

        // 9. Cross-user isolation: user B reusing user A's key executes independently (PR6-S4).
        var userBCtx = BuildContext(userB.Id, endpoint, key, """{"qty":1}""", ct);
        await middleware.InvokeAsync(userBCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, userBCtx.Response.StatusCode);
        Assert.Equal(4, executionCount);

        // 10. Trailing slash normalizes to the same key.
        var slashCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct);
        slashCtx.Request.Path = "/api/v1/admin/ventas-directas/";
        await middleware.InvokeAsync(slashCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, slashCtx.Response.StatusCode);
        Assert.Equal(4, executionCount);

        // 11. 204 No Content replay emits NO body and NO Content-Type (PR6-C5).
        var key204 = Guid.NewGuid().ToString();
        var runs204 = 0;
        var mw204 = new IdempotencyMiddleware(ctx =>
        {
            runs204++;
            ctx.Response.StatusCode = StatusCodes.Status204NoContent;
            ctx.Response.Headers.CacheControl = "private, no-store";
            return Task.CompletedTask;
        });
        var first204 = BuildContext(userA.Id, endpoint, key204, "{}", ct);
        await mw204.InvokeAsync(first204, db, time);
        Assert.Equal(StatusCodes.Status204NoContent, first204.Response.StatusCode);
        Assert.Equal(1, runs204);

        var replay204 = BuildContext(userA.Id, endpoint, key204, "{}", ct);
        await mw204.InvokeAsync(replay204, db, time);
        Assert.Equal(StatusCodes.Status204NoContent, replay204.Response.StatusCode);
        Assert.Equal(1, runs204);
        Assert.Empty(ReadBody(replay204));
        Assert.True(string.IsNullOrEmpty(replay204.Response.ContentType));
        Assert.Equal("private, no-store", replay204.Response.Headers.CacheControl.ToString());

        // 12. Handler exception propagates unmasked and releases reservation for retry (PR6-C4).
        var keyErr = Guid.NewGuid().ToString();
        var runsErr = 0;
        var mwErr = new IdempotencyMiddleware(async ctx =>
        {
            runsErr++;
            if (runsErr == 1)
            {
                throw new InvalidOperationException("boom-handler");
            }

            ctx.Response.StatusCode = StatusCodes.Status201Created;
            await ctx.Response.WriteAsJsonAsync(new { recovered = true }, ctx.RequestAborted);
        });
        var errCtx = BuildContext(userA.Id, endpoint, keyErr, """{"err":1}""", ct);
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => mwErr.InvokeAsync(errCtx, db, time));
        Assert.Equal("boom-handler", thrown.Message);

        var retryErrCtx = BuildContext(userA.Id, endpoint, keyErr, """{"err":1}""", ct);
        await mwErr.InvokeAsync(retryErrCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, retryErrCtx.Response.StatusCode);
        Assert.Equal(2, runsErr);

        // 13. Stale in-flight lease (status_code = 0, expira_en <= now) is reclaimed on retry (PR6-C4).
        var staleKey = Guid.NewGuid();
        db.ClavesIdempotencia.Add(new ClaveIdempotencia
        {
            UsuarioId = userA.Id,
            Endpoint = "POST /api/v1/admin/ventas-directas",
            ClaveUuid = staleKey,
            RequestHash = "stale-hash",
            StatusCode = 0,
            ResponseJson = "{}",
            ExpiraEn = time.GetUtcNow().AddSeconds(-5),
            CreadoEn = time.GetUtcNow().AddSeconds(-35),
        });
        await db.SaveChangesAsync(ct);

        var staleCtx = BuildContext(userA.Id, endpoint, staleKey.ToString("D"), """{"stale":1}""", ct);
        await middleware.InvokeAsync(staleCtx, db, time);
        Assert.Equal(StatusCodes.Status201Created, staleCtx.Response.StatusCode);
        Assert.Equal(5, executionCount);

        // 14. Transient 429 is NOT cached and frees the reservation for retry.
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
        var t1Ctx = BuildContext(userA.Id, endpoint, transientKey, """{"qty":3}""", ct);
        await transientMw.InvokeAsync(t1Ctx, db, time);
        Assert.Equal(StatusCodes.Status429TooManyRequests, t1Ctx.Response.StatusCode);
        var t2Ctx = BuildContext(userA.Id, endpoint, transientKey, """{"qty":3}""", ct);
        await transientMw.InvokeAsync(t2Ctx, db, time);
        Assert.Equal(StatusCodes.Status201Created, t2Ctx.Response.StatusCode);
        Assert.Equal(2, transientRun);

        // 15. Strict ResolveUserId rejects "+1" and " 1 " (PR6-R2-S1).
        var plusClaimCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct, rawUserIdClaim: $"+{userA.Id}");
        await middleware.InvokeAsync(plusClaimCtx, db, time);
        Assert.Equal(StatusCodes.Status401Unauthorized, plusClaimCtx.Response.StatusCode);

        var paddedClaimCtx = BuildContext(userA.Id, endpoint, key, """{"qty":1}""", ct, rawUserIdClaim: $" {userA.Id} ");
        await middleware.InvokeAsync(paddedClaimCtx, db, time);
        Assert.Equal(StatusCodes.Status401Unauthorized, paddedClaimCtx.Response.StatusCode);

        // 16. Escaped \u0000 NUL in JSON is sanitized for PostgreSQL jsonb while preserving literal \\u0000 (PR6-R2-C2).
        var nulKey = Guid.NewGuid().ToString();
        var nulRuns = 0;
        var nulMw = new IdempotencyMiddleware(async ctx =>
        {
            nulRuns++;
            ctx.Response.StatusCode = StatusCodes.Status201Created;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            await ctx.Response.WriteAsync("""{"msg":"ok\u0000bad","literal":"keep\\u0000text"}""", ctx.RequestAborted);
        });
        var nul1Ctx = BuildContext(userA.Id, endpoint, nulKey, """{"nul":1}""", ct);
        await nulMw.InvokeAsync(nul1Ctx, db, time);
        Assert.Equal(StatusCodes.Status201Created, nul1Ctx.Response.StatusCode);
        Assert.Equal(1, nulRuns);

        var nul2Ctx = BuildContext(userA.Id, endpoint, nulKey, """{"nul":1}""", ct);
        await nulMw.InvokeAsync(nul2Ctx, db, time);
        Assert.Equal(StatusCodes.Status201Created, nul2Ctx.Response.StatusCode);
        Assert.Equal(1, nulRuns);
        using (var nulDoc = JsonDocument.Parse(ReadBody(nul2Ctx)))
        {
            Assert.Equal("okbad", nulDoc.RootElement.GetProperty("msg").GetString());
            Assert.Equal(@"keep\u0000text", nulDoc.RootElement.GetProperty("literal").GetString());
        }

        // 17. JSON literal "null" body replays as exact "null" (PR6-R2-W2).
        var nullBodyKey = Guid.NewGuid().ToString();
        var nullBodyRuns = 0;
        var nullBodyMw = new IdempotencyMiddleware(async ctx =>
        {
            nullBodyRuns++;
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            ctx.Response.ContentType = "application/json; charset=utf-8";
            await ctx.Response.WriteAsync("null", ctx.RequestAborted);
        });
        var nb1Ctx = BuildContext(userA.Id, endpoint, nullBodyKey, """{"nullbody":1}""", ct);
        await nullBodyMw.InvokeAsync(nb1Ctx, db, time);
        Assert.Equal(StatusCodes.Status200OK, nb1Ctx.Response.StatusCode);

        var nb2Ctx = BuildContext(userA.Id, endpoint, nullBodyKey, """{"nullbody":1}""", ct);
        await nullBodyMw.InvokeAsync(nb2Ctx, db, time);
        Assert.Equal(StatusCodes.Status200OK, nb2Ctx.Response.StatusCode);
        Assert.Equal(1, nullBodyRuns);
        Assert.Contains("application/json", nb2Ctx.Response.ContentType ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("null", ReadBody(nb2Ctx));

        // 18. RequestAborted canceled post-commit STILL persists 201 and replays (PR6-R2-W4).
        var abortKey = Guid.NewGuid().ToString();
        var abortRuns = 0;
        using var abortCts = new CancellationTokenSource();
        var abortMw = new IdempotencyMiddleware(async ctx =>
        {
            abortRuns++;
            ctx.Response.StatusCode = StatusCodes.Status201Created;
            await ctx.Response.WriteAsJsonAsync(new { aborted = true, run = abortRuns }, CancellationToken.None);
            await abortCts.CancelAsync();
        });
        var ab1Ctx = BuildContext(userA.Id, endpoint, abortKey, """{"abort":1}""", abortCts.Token);
        await abortMw.InvokeAsync(ab1Ctx, db, time);
        Assert.Equal(StatusCodes.Status201Created, ab1Ctx.Response.StatusCode);
        Assert.Equal(1, abortRuns);

        var ab2Ctx = BuildContext(userA.Id, endpoint, abortKey, """{"abort":1}""", ct);
        await abortMw.InvokeAsync(ab2Ctx, db, time);
        Assert.Equal(StatusCodes.Status201Created, ab2Ctx.Response.StatusCode);
        Assert.Equal(1, abortRuns);

        await tx.RollbackAsync(ct);
    }

    [Fact]
    public async Task ReleasesReservationViaIsolatedScopeWhenHandlerAbortsTransaction25P02()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();

        var ownerOptions = new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options;
        await using (var ownerDb = new HarrysDbContext(ownerOptions))
        {
            await ownerDb.Database.MigrateAsync(ct);
        }

        long userId;
        await using (var setupDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
        {
            var user = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = DateTimeOffset.UtcNow, ActualizadoEn = DateTimeOffset.UtcNow };
            setupDb.Usuarios.Add(user);
            await setupDb.SaveChangesAsync(ct);
            userId = user.Id;
        }

        var key = Guid.NewGuid().ToString("D");
        try
        {
            var services = new ServiceCollection();
            services.AddDbContext<HarrysDbContext>(o => o.UseNpgsql(appCs));
            await using var provider = services.BuildServiceProvider();

            var endpoint = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new RequireIdempotencyAttribute()), "test");
            var time = new FixedTimeProvider(DateTimeOffset.UtcNow);
            var runs = 0;

            await using var reqDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options);
            var mw = new IdempotencyMiddleware(async ctx =>
            {
                runs++;
                if (runs == 1)
                {
                    await using var badTx = await reqDb.Database.BeginTransactionAsync(ct);
                    await reqDb.Database.ExecuteSqlRawAsync("SELECT * FROM tabla_que_no_existe_25p02", ct);
                }

                ctx.Response.StatusCode = StatusCodes.Status201Created;
                await ctx.Response.WriteAsJsonAsync(new { recovered = true }, ctx.RequestAborted);
            });

            var ctx1 = BuildContext(userId, endpoint, key, """{"tx":1}""", ct);
            ctx1.RequestServices = provider;
            await Assert.ThrowsAsync<PostgresException>(() => mw.InvokeAsync(ctx1, reqDb, time));

            // Reservation must be immediately deleted via isolated scope (even though reqDb hit 25P02).
            await using var retryDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options);
            var ctx2 = BuildContext(userId, endpoint, key, """{"tx":1}""", ct);
            ctx2.RequestServices = provider;
            await mw.InvokeAsync(ctx2, retryDb, time);
            Assert.Equal(StatusCodes.Status201Created, ctx2.Response.StatusCode);
            Assert.Equal(2, runs);
        }
        finally
        {
            await using var cleanupDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options);
            await cleanupDb.ClavesIdempotencia.Where(x => x.UsuarioId == userId).ExecuteDeleteAsync(CancellationToken.None);
            await cleanupDb.Usuarios.Where(x => x.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task KeepsReservationWhenPostCommitPersistFailsSoRetryCannotDoubleExecute()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();

        var ownerOptions = new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options;
        await using (var ownerDb = new HarrysDbContext(ownerOptions))
        {
            await ownerDb.Database.MigrateAsync(ct);
        }

        long userId;
        await using (var setupDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
        {
            var user = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = DateTimeOffset.UtcNow, ActualizadoEn = DateTimeOffset.UtcNow };
            setupDb.Usuarios.Add(user);
            await setupDb.SaveChangesAsync(ct);
            userId = user.Id;
        }

        var key = Guid.NewGuid();
        try
        {
            var services = new ServiceCollection();
            services.AddDbContext<HarrysDbContext>(o => o.UseNpgsql(appCs));
            await using var provider = services.BuildServiceProvider();

            var endpoint = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new RequireIdempotencyAttribute()), "test");
            var time = new FixedTimeProvider(DateTimeOffset.UtcNow);
            var reqDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options);

            var mw = new IdempotencyMiddleware(async ctx =>
            {
                ctx.Response.StatusCode = StatusCodes.Status201Created;
                await ctx.Response.WriteAsJsonAsync(new { ok = true }, ctx.RequestAborted);
                // Force post-commit ExecuteUpdateAsync to fail by disposing the scoped DbContext.
                await reqDb.DisposeAsync();
            });

            var ctx1 = BuildContext(userId, endpoint, key.ToString("D"), """{"persist":1}""", ct);
            ctx1.RequestServices = provider;
            await mw.InvokeAsync(ctx1, reqDb, time);
            Assert.Equal(StatusCodes.Status201Created, ctx1.Response.StatusCode);

            // CRITICAL (PR6-R2-C1): The reservation MUST STILL EXIST after post-commit failure.
            await using var checkDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options);
            var row = await checkDb.ClavesIdempotencia
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UsuarioId == userId && x.ClaveUuid == key, ct);
            Assert.NotNull(row);
        }
        finally
        {
            await using var cleanupDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options);
            await cleanupDb.ClavesIdempotencia.Where(x => x.UsuarioId == userId).ExecuteDeleteAsync(CancellationToken.None);
            await cleanupDb.Usuarios.Where(x => x.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task ConcurrentDuplicateRequestsReturnOne201AndOne409()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();

        var ownerOptions = new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options;
        await using (var ownerDb = new HarrysDbContext(ownerOptions))
        {
            await ownerDb.Database.MigrateAsync(ct);
        }

        long userId;
        var setupOptions = new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options;
        await using (var setupDb = new HarrysDbContext(setupOptions))
        {
            var user = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = DateTimeOffset.UtcNow, ActualizadoEn = DateTimeOffset.UtcNow };
            setupDb.Usuarios.Add(user);
            await setupDb.SaveChangesAsync(ct);
            userId = user.Id;
        }

        var key = Guid.NewGuid();
        try
        {
            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var endpoint = new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(new RequireIdempotencyAttribute()), "test");
            var time = new FixedTimeProvider(DateTimeOffset.UtcNow);
            var executionCount = 0;

            var mw = new IdempotencyMiddleware(async ctx =>
            {
                Interlocked.Increment(ref executionCount);
                entered.TrySetResult();
                await release.Task.WaitAsync(ct);
                ctx.Response.StatusCode = StatusCodes.Status201Created;
                await ctx.Response.WriteAsJsonAsync(new { ok = true }, ctx.RequestAborted);
            });

            var ctx1 = BuildContext(userId, endpoint, key.ToString("D"), """{"concurrent":true}""", ct);
            var ctx2 = BuildContext(userId, endpoint, key.ToString("D"), """{"concurrent":true}""", ct);

            await using var db1 = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options);
            await using var db2 = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options);

            var task1 = mw.InvokeAsync(ctx1, db1, time);
            await entered.Task.WaitAsync(ct);

            var task2 = mw.InvokeAsync(ctx2, db2, time);
            await task2;

            release.SetResult();
            await task1;

            var statuses = new[] { ctx1.Response.StatusCode, ctx2.Response.StatusCode }.Order().ToArray();
            Assert.Equal([StatusCodes.Status201Created, StatusCodes.Status409Conflict], statuses);
            Assert.Equal(1, executionCount);
            Assert.Contains(ErrorCodes.OcupadoReintentar, ReadBody(ctx2), StringComparison.Ordinal);
        }
        finally
        {
            await using var cleanupDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options);
            await cleanupDb.ClavesIdempotencia.Where(x => x.UsuarioId == userId).ExecuteDeleteAsync(CancellationToken.None);
            await cleanupDb.Usuarios.Where(x => x.Id == userId).ExecuteDeleteAsync(CancellationToken.None);
        }
    }

    private static DefaultHttpContext BuildContext(
        long userId,
        Endpoint endpoint,
        string? idempotencyKey,
        string jsonBody,
        CancellationToken ct,
        bool authenticated = true,
        string? rawUserIdClaim = null)
    {
        var identity = authenticated
            ? new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, rawUserIdClaim ?? userId.ToString(CultureInfo.InvariantCulture))],
                "TestAuth")
            : new ClaimsIdentity();

        var ctx = new DefaultHttpContext
        {
            RequestAborted = ct,
            User = new ClaimsPrincipal(identity),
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
