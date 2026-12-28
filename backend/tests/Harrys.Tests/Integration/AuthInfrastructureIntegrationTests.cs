using System.Net;
using System.Text;
using System.Text.Json;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Auth.Models;
using Harrys.Api.Modules.Auth.Services;
using Harrys.Api.Modules.Configuracion.Models;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Notifications.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Harrys.Tests.Integration;

[Collection(PostgresIntegrationGroup.Name)]
public sealed class AuthInfrastructureIntegrationTests
{
    private sealed class MutableTimeProvider(DateTimeOffset initial) : TimeProvider
    {
        private DateTimeOffset _now = initial;

        public void Advance(TimeSpan delta) => _now += delta;

        public override DateTimeOffset GetUtcNow() => _now;
    }

    [Fact]
    public async Task SessionLifecycleEnforcesCapsSlidingAndAbsoluteTimeoutsPerPs01ToPs04()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();
        var clock = new MutableTimeProvider(new DateTimeOffset(2026, 12, 27, 18, 0, 0, TimeSpan.Zero));

        await PrepareCleanDbAsync(ownerCs, ct);
        try
        {
            long clienteCuentaId;
            long adminCuentaId;
            await using (var db = CreateContext(appCs))
            {
                var hasher = new Argon2idPasswordHasher();
                var clienteUser = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var adminUser = new Usuario { Rol = "ADMIN", Activo = true, CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                db.Usuarios.AddRange(clienteUser, adminUser);
                await db.SaveChangesAsync(ct);

                var clienteCuenta = new CuentaAcceso
                {
                    UsuarioId = clienteUser.Id,
                    Username = "cliente_t4",
                    Email = "cliente.t4@uaq.mx",
                    Telefono = "5500001001",
                    PasswordHash = hasher.Hash("ClaveSegura2026"),
                    CorreoVerificado = true,
                    AvisoPrivacidadAceptadoEn = clock.GetUtcNow(),
                    CreadoEn = clock.GetUtcNow(),
                    ActualizadoEn = clock.GetUtcNow(),
                };
                var adminCuenta = new CuentaAcceso
                {
                    UsuarioId = adminUser.Id,
                    Username = "admin_t4",
                    Email = "admin.t4@harrys.local",
                    Telefono = "5500001002",
                    PasswordHash = hasher.Hash("AdminClaveSegura2026!"),
                    CorreoVerificado = true,
                    AvisoPrivacidadAceptadoEn = clock.GetUtcNow(),
                    CreadoEn = clock.GetUtcNow(),
                    ActualizadoEn = clock.GetUtcNow(),
                };
                db.CuentasAcceso.AddRange(clienteCuenta, adminCuenta);
                await db.SaveChangesAsync(ct);

                clienteCuentaId = clienteCuenta.Id;
                adminCuentaId = adminCuenta.Id;
            }

            // PS-04: CLIENTE max 5 active sessions (6th revokes 1st).
            var clienteTokens = new List<string>();
            await using (var db = CreateContext(appCs))
            {
                var svc = new SesionService(db, clock);
                for (var i = 0; i < 6; i++)
                {
                    var created = await svc.CreateSessionAsync(clienteCuentaId, "CLIENTE", ct);
                    clienteTokens.Add(created.RawToken);
                    clock.Advance(TimeSpan.FromSeconds(1));
                }

                Assert.Null(await svc.ValidateAndSlideSessionAsync(clienteTokens[0], ct));
                Assert.NotNull(await svc.ValidateAndSlideSessionAsync(clienteTokens[5], ct));

                // PS-03: CLIENTE sliding 7d / absolute 30d (slide every 5 days to isolate absolute cap).
                for (var day = 0; day < 5; day++)
                {
                    clock.Advance(TimeSpan.FromDays(5));
                    Assert.NotNull(await svc.ValidateAndSlideSessionAsync(clienteTokens[5], ct));
                }

                // Day 30 reached -> absolute limit revokes session even though sliding window was refreshed at day 25.
                clock.Advance(TimeSpan.FromDays(6));
                Assert.Null(await svc.ValidateAndSlideSessionAsync(clienteTokens[5], ct));
            }

            // PS-04 & PS-03: ADMIN max 2 active sessions, 30m sliding / 12h absolute.
            await using (var db = CreateContext(appCs))
            {
                var svc = new SesionService(db, clock);
                var a1 = await svc.CreateSessionAsync(adminCuentaId, "ADMIN", ct);
                clock.Advance(TimeSpan.FromSeconds(1));
                var a2 = await svc.CreateSessionAsync(adminCuentaId, "ADMIN", ct);
                clock.Advance(TimeSpan.FromSeconds(1));
                var a3 = await svc.CreateSessionAsync(adminCuentaId, "ADMIN", ct);

                Assert.Null(await svc.ValidateAndSlideSessionAsync(a1.RawToken, ct));
                Assert.NotNull(await svc.ValidateAndSlideSessionAsync(a2.RawToken, ct));
                Assert.NotNull(await svc.ValidateAndSlideSessionAsync(a3.RawToken, ct));

                clock.Advance(TimeSpan.FromMinutes(31));
                Assert.Null(await svc.ValidateAndSlideSessionAsync(a2.RawToken, ct));

                // Logout revokes token.
                var a4 = await svc.CreateSessionAsync(adminCuentaId, "ADMIN", ct);
                Assert.True(await svc.RevokeSessionByTokenAsync(a4.RawToken, ct));
                Assert.Null(await svc.ValidateAndSlideSessionAsync(a4.RawToken, ct));
            }

            // PS-01, PS-42, PS-44 cookie attributes.
            var cookieSvc = new AuthCookieService(Options.Create(new AuthOptions { CookieSecure = true }));
            var httpCtx = new DefaultHttpContext();
            var exp = clock.GetUtcNow().AddMinutes(10);
            cookieSvc.AppendSessionCookie(httpCtx.Response, "tok_s", exp);
            cookieSvc.AppendTwoFactorCookie(httpCtx.Response, "tok_2fa", exp);
            cookieSvc.AppendDeviceCookie(httpCtx.Response, "tok_dev", exp);

            var setCookies = httpCtx.Response.Headers.SetCookie.ToArray();
            Assert.Contains(setCookies, c => c!.StartsWith("__Host-harrys_session=", StringComparison.Ordinal) && c.Contains("secure", StringComparison.OrdinalIgnoreCase) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase) && c.Contains("path=/", StringComparison.OrdinalIgnoreCase) && !c.Contains("domain=", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(setCookies, c => c!.StartsWith("__Host-harrys_2fa=", StringComparison.Ordinal) && c.Contains("samesite=strict", StringComparison.OrdinalIgnoreCase) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("path=/", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(setCookies, c => c!.StartsWith("__Host-harrys_device=", StringComparison.Ordinal) && c.Contains("samesite=lax", StringComparison.OrdinalIgnoreCase) && c.Contains("httponly", StringComparison.OrdinalIgnoreCase) && c.Contains("path=/", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            await CleanupOwnerAsync(ownerCs);
        }
    }

    [Fact]
    public async Task CsrfOriginAuthAuditAndAccountPartitionedRateLimiterWorkEndToEnd()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();
        var clock = new MutableTimeProvider(DateTimeOffset.UtcNow);

        await PrepareCleanDbAsync(ownerCs, ct);
        try
        {
            string tokenCliente1;
            string tokenCliente2;
            string tokenClienteMustChange;
            string tokenAdmin;
            long adminCuentaId;
            long adminUsuarioId;
            long c1UsuarioId;
            long c3UsuarioId;

            await using (var db = CreateContext(appCs))
            {
                var hasher = new Argon2idPasswordHasher();
                var admin = new Usuario { Rol = "ADMIN", Activo = true, CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var c1 = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var c2 = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var c3 = new Usuario { Rol = "CLIENTE", Activo = true, CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                db.ConfiguracionesSistema.Add(ConfiguracionDefaults.CreateDefaultEntity(clock.GetUtcNow()));
                db.Usuarios.AddRange(admin, c1, c2, c3);
                await db.SaveChangesAsync(ct);

                adminUsuarioId = admin.Id;
                c1UsuarioId = c1.Id;
                c3UsuarioId = c3.Id;

                var adminAcc = new CuentaAcceso { UsuarioId = admin.Id, Username = "admin_csrf", Email = "admin.csrf@harrys.local", Telefono = "5500002001", PasswordHash = hasher.Hash("AdminClaveSegura2026!"), CorreoVerificado = true, AvisoPrivacidadAceptadoEn = clock.GetUtcNow(), CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var c1Acc = new CuentaAcceso { UsuarioId = c1.Id, Username = "c1_csrf", Email = "c1.csrf@uaq.mx", Telefono = "5500002002", PasswordHash = hasher.Hash("ClienteClave2026"), CorreoVerificado = true, AvisoPrivacidadAceptadoEn = clock.GetUtcNow(), CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var c2Acc = new CuentaAcceso { UsuarioId = c2.Id, Username = "c2_csrf", Email = "c2.csrf@uaq.mx", Telefono = "5500002003", PasswordHash = hasher.Hash("ClienteClave2026"), CorreoVerificado = true, AvisoPrivacidadAceptadoEn = clock.GetUtcNow(), CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                var c3Acc = new CuentaAcceso { UsuarioId = c3.Id, Username = "c3_pwd", Email = "c3.pwd@uaq.mx", Telefono = "5500002004", PasswordHash = hasher.Hash("ClienteClave2026"), CorreoVerificado = true, DebeCambiarPassword = true, AvisoPrivacidadAceptadoEn = clock.GetUtcNow(), CreadoEn = clock.GetUtcNow(), ActualizadoEn = clock.GetUtcNow() };
                db.CuentasAcceso.AddRange(adminAcc, c1Acc, c2Acc, c3Acc);
                db.AvisosInApp.AddRange(
                    new AvisoInApp { UsuarioId = null, Tipo = AvisoTipos.Manual, Titulo = "Aviso Global", Mensaje = "Visible para todos", EsGlobal = true, Activo = true, IniciaEn = clock.GetUtcNow().AddMinutes(-5), CreadoEn = clock.GetUtcNow() },
                    new AvisoInApp { UsuarioId = adminUsuarioId, Tipo = AvisoTipos.Manual, Titulo = "Aviso Admin Privado", Mensaje = "Solo con TOTP", EsGlobal = false, Activo = true, IniciaEn = clock.GetUtcNow().AddMinutes(-5), CreadoEn = clock.GetUtcNow() },
                    new AvisoInApp { UsuarioId = c1UsuarioId, Tipo = AvisoTipos.Manual, Titulo = "Aviso C1 Privado", Mensaje = "Solo C1", EsGlobal = false, Activo = true, IniciaEn = clock.GetUtcNow().AddMinutes(-5), CreadoEn = clock.GetUtcNow() },
                    new AvisoInApp { UsuarioId = c3UsuarioId, Tipo = AvisoTipos.Manual, Titulo = "Aviso C3 Privado", Mensaje = "Solo tras cambio password", EsGlobal = false, Activo = true, IniciaEn = clock.GetUtcNow().AddMinutes(-5), CreadoEn = clock.GetUtcNow() });
                await db.SaveChangesAsync(ct);
                adminCuentaId = adminAcc.Id;

                var sesionSvc = new SesionService(db, clock);
                tokenAdmin = (await sesionSvc.CreateSessionAsync(adminAcc.Id, "ADMIN", ct)).RawToken;
                tokenCliente1 = (await sesionSvc.CreateSessionAsync(c1Acc.Id, "CLIENTE", ct)).RawToken;
                tokenCliente2 = (await sesionSvc.CreateSessionAsync(c2Acc.Id, "CLIENTE", ct)).RawToken;
                tokenClienteMustChange = (await sesionSvc.CreateSessionAsync(c3Acc.Id, "CLIENTE", ct)).RawToken;
            }

            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("CONNECTION_STRINGS:DEFAULT", appCs);
                    builder.UseSetting("SMTP:ENABLE_OUTBOX_WORKER", "false");
                    builder.UseSetting("AUTH:COOKIE_SECURE", "false");
                    builder.UseSetting("AUTH:ALLOWED_ORIGINS", "http://localhost:5173");
                    builder.UseSetting("RateLimiting:ClienteLecturaPerMinute", "2");
                });

            // S-26: Audit ALL registered /api/v1 endpoints for explicit AllowAnonymous or authorization policy.
            var endpointSource = factory.Services.GetRequiredService<EndpointDataSource>();
            foreach (var endpoint in endpointSource.Endpoints.OfType<RouteEndpoint>())
            {
                var pattern = endpoint.RoutePattern.RawText ?? string.Empty;
                if (!pattern.StartsWith("/api/v1", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var isPublic = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
                var hasAuth = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0;
                Assert.True(isPublic || hasAuth, $"Endpoint '{pattern}' lacks both AllowAnonymous and authorization policy.");

                if (pattern.StartsWith("/api/v1/admin", StringComparison.OrdinalIgnoreCase))
                {
                    Assert.False(isPublic);
                    Assert.Contains(
                        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>(),
                        a => string.Equals(a.Policy, AuthPolicyNames.AdminOnly, StringComparison.Ordinal));
                }
            }

            using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

            var sessionCookieName = AuthCookieNames.ResolveSession(cookieSecure: false);

            // PS-15: GET /api/v1/auth/csrf emits token + dev cookie (no __Host- over HTTP) + private, no-store.
            using var csrfRes = await client.GetAsync("/api/v1/auth/csrf", ct);
            Assert.Equal(HttpStatusCode.OK, csrfRes.StatusCode);
            AssertPrivateNoStore(csrfRes);
            Assert.Contains(
                csrfRes.Headers.GetValues("Set-Cookie"),
                c => c.StartsWith($"{AuthCookieNames.DevAntiforgery}=", StringComparison.Ordinal));

            // PS-15: Mutating request without CSRF token -> 403 ACCESO_DENEGADO and must NOT slide session expira_en.
            // Lower expira_en by 10m so a slide would unmistakably update the DB timestamp (> 1m ADMIN threshold).
            DateTimeOffset initialExpiry;
            var adminTokenHash = TokenCryptoHelper.ComputeSha256Hex(tokenAdmin);
            await using (var db = CreateContext(appCs))
            {
                initialExpiry = clock.GetUtcNow().AddMinutes(20);
                await db.SesionesUsuario
                    .Where(s => s.TokenHash == adminTokenHash)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.ExpiraEn, initialExpiry), ct);
                initialExpiry = await db.SesionesUsuario
                    .Where(s => s.TokenHash == adminTokenHash)
                    .Select(s => s.ExpiraEn)
                    .SingleAsync(ct);
            }

            using var noCsrfReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
            noCsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
            using var noCsrfRes = await client.SendAsync(noCsrfReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, noCsrfRes.StatusCode);

            // PR14-W1: Duplicate X-CSRF-TOKEN headers -> 403 without sliding session.
            using var dupCsrfReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
            dupCsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}; {AuthCookieNames.DevAntiforgery}=fake");
            dupCsrfReq.Headers.Add("X-CSRF-TOKEN", ["fake-1", "fake-2"]);
            using var dupCsrfRes = await client.SendAsync(dupCsrfReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, dupCsrfRes.StatusCode);

            // PR14-W1: Fake non-empty CSRF header/cookie -> 403 before auth without sliding session.
            using var fakeCsrfReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
            fakeCsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}; {AuthCookieNames.DevAntiforgery}=fake");
            fakeCsrfReq.Headers.Add("X-CSRF-TOKEN", "fake");
            using var fakeCsrfRes = await client.SendAsync(fakeCsrfReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, fakeCsrfRes.StatusCode);

            // PR14-W1: Valid anonymous CSRF pair replayed with authenticated session -> 403 without sliding session.
            using (var anonCsrfDoc = JsonDocument.Parse(await csrfRes.Content.ReadAsStringAsync(ct)))
            {
                var anonToken = anonCsrfDoc.RootElement.GetProperty("token").GetString()!;
                var anonCookie = csrfRes.Headers.GetValues("Set-Cookie").First().Split(';', 2)[0];
                using var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
                replayReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}; {anonCookie}");
                replayReq.Headers.Add("X-CSRF-TOKEN", anonToken);
                using var replayRes = await client.SendAsync(replayReq, ct);
                Assert.Equal(HttpStatusCode.Forbidden, replayRes.StatusCode);
            }

            await using (var db = CreateContext(appCs))
            {
                var afterExpiry = await db.SesionesUsuario
                    .Where(s => s.TokenHash == adminTokenHash)
                    .Select(s => s.ExpiraEn)
                    .SingleAsync(ct);
                Assert.Equal(initialExpiry, afterExpiry);
            }

            // PS-15: Mutating request with foreign Origin -> 403 ACCESO_DENEGADO.
            using var badOriginReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
            badOriginReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
            badOriginReq.Headers.Add("Origin", "https://evil.example");
            using var badOriginRes = await client.SendAsync(badOriginReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, badOriginRes.StatusCode);

            // PS-15: Mutating request with Origin: null -> 403 ACCESO_DENEGADO.
            using var nullOriginReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
            nullOriginReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
            nullOriginReq.Headers.Add("Origin", "null");
            using var nullOriginRes = await client.SendAsync(nullOriginReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, nullOriginRes.StatusCode);

            // PS-15: Mutating request with Sec-Fetch-Site: cross-site -> 403 ACCESO_DENEGADO.
            using var crossSiteReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer");
            crossSiteReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
            crossSiteReq.Headers.Add("Sec-Fetch-Site", "cross-site");
            using var crossSiteRes = await client.SendAsync(crossSiteReq, ct);
            Assert.Equal(HttpStatusCode.Forbidden, crossSiteRes.StatusCode);

            // PR14-W2: Restricted sessions on anonymous-compatible GET /api/v1/avisos receive ONLY global avisos.
            using (var restrictedAdminAvisosReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/avisos"))
            {
                restrictedAdminAvisosReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
                using var restrictedAdminAvisosRes = await client.SendAsync(restrictedAdminAvisosReq, ct);
                Assert.Equal(HttpStatusCode.OK, restrictedAdminAvisosRes.StatusCode);
                AssertPrivateNoStore(restrictedAdminAvisosRes);
                var body = await restrictedAdminAvisosRes.Content.ReadAsStringAsync(ct);
                Assert.Contains("Aviso Global", body, StringComparison.Ordinal);
                Assert.DoesNotContain("Aviso Admin Privado", body, StringComparison.Ordinal);
            }

            using (var restrictedC3AvisosReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/avisos"))
            {
                restrictedC3AvisosReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenClienteMustChange}");
                using var restrictedC3AvisosRes = await client.SendAsync(restrictedC3AvisosReq, ct);
                Assert.Equal(HttpStatusCode.OK, restrictedC3AvisosRes.StatusCode);
                AssertPrivateNoStore(restrictedC3AvisosRes);
                var body = await restrictedC3AvisosRes.Content.ReadAsStringAsync(ct);
                Assert.Contains("Aviso Global", body, StringComparison.Ordinal);
                Assert.DoesNotContain("Aviso C3 Privado", body, StringComparison.Ordinal);
            }

            // PS-39: ADMIN without active TOTP gets 403 TOTP_REQUERIDO even with valid CSRF.
            using (var adminNoTotpCsrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/csrf"))
            {
                adminNoTotpCsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
                using var adminNoTotpCsrfRes = await client.SendAsync(adminNoTotpCsrfReq, ct);
                adminNoTotpCsrfRes.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await adminNoTotpCsrfRes.Content.ReadAsStringAsync(ct));
                var csrfToken = doc.RootElement.GetProperty("token").GetString()!;
                var csrfCookie = adminNoTotpCsrfRes.Headers.GetValues("Set-Cookie").First().Split(';', 2)[0];

                using var deniedReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer")
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json"),
                };
                deniedReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}; {csrfCookie}");
                deniedReq.Headers.Add("X-CSRF-TOKEN", csrfToken);
                deniedReq.Headers.Add("Origin", "http://localhost");
                using var deniedRes = await client.SendAsync(deniedReq, ct);
                Assert.Equal(HttpStatusCode.Forbidden, deniedRes.StatusCode);
                using var errDoc = JsonDocument.Parse(await deniedRes.Content.ReadAsStringAsync(ct));
                Assert.Equal(ErrorCodes.TotpRequerido, errDoc.RootElement.GetProperty("code").GetString());
            }

            // Activate TOTP for ADMIN -> subsequent valid CSRF + AllowedOrigin (Vite dev) request succeeds (200).
            await using (var db = CreateContext(appCs))
            {
                db.CredencialesTotp.Add(new CredencialTotp
                {
                    CuentaAccesoId = adminCuentaId,
                    TotpSecretoCifrado = "encrypted-test-secret",
                    TotpActivo = true,
                    TotpUltimoPaso = 0,
                    ActivadoEn = clock.GetUtcNow(),
                    ActualizadoEn = clock.GetUtcNow(),
                });
                await db.SaveChangesAsync(ct);
            }

            // PS-15 + PR13-C2: Valid CSRF + configured AllowedOrigin succeeds (200).
            using (var adminCsrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/csrf"))
            {
                adminCsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}");
                using var adminCsrfRes = await client.SendAsync(adminCsrfReq, ct);
                adminCsrfRes.EnsureSuccessStatusCode();
                using var csrfDoc = JsonDocument.Parse(await adminCsrfRes.Content.ReadAsStringAsync(ct));
                var csrfToken = csrfDoc.RootElement.GetProperty("token").GetString()!;
                var csrfCookie = adminCsrfRes.Headers.GetValues("Set-Cookie").First().Split(';', 2)[0];

                using var okReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer")
                {
                    Content = new StringContent("{}", Encoding.UTF8, "application/json"),
                };
                okReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenAdmin}; {csrfCookie}");
                okReq.Headers.Add("X-CSRF-TOKEN", csrfToken);
                okReq.Headers.Add("Origin", "http://localhost:5173");
                using var okRes = await client.SendAsync(okReq, ct);
                Assert.Equal(HttpStatusCode.OK, okRes.StatusCode);
                AssertPrivateNoStore(okRes);
            }

            // PS-23 + PR14-W2 + unified ClienteLectura (limit=2/min):
            // Unrestricted cliente1 receives global + personal aviso, and GET + PATCH share the SAME account bucket.
            using (var c1AvisosReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/avisos"))
            {
                c1AvisosReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente1}");
                using var c1AvisosRes = await client.SendAsync(c1AvisosReq, ct);
                Assert.Equal(HttpStatusCode.OK, c1AvisosRes.StatusCode);
                AssertPrivateNoStore(c1AvisosRes);
                var body = await c1AvisosRes.Content.ReadAsStringAsync(ct);
                Assert.Contains("Aviso Global", body, StringComparison.Ordinal);
                Assert.Contains("Aviso C1 Privado", body, StringComparison.Ordinal);
            }

            // PS-14: CLIENTE with debe_cambiar_password=true gets 403 CAMBIO_PASSWORD_REQUERIDO.
            using (var c3CsrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/csrf"))
            {
                c3CsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenClienteMustChange}");
                using var c3CsrfRes = await client.SendAsync(c3CsrfReq, ct);
                c3CsrfRes.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await c3CsrfRes.Content.ReadAsStringAsync(ct));
                var csrfToken = doc.RootElement.GetProperty("token").GetString()!;
                var csrfCookie = c3CsrfRes.Headers.GetValues("Set-Cookie").First().Split(';', 2)[0];

                using var c3Req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/avisos/999999/leer");
                c3Req.Headers.Add("Cookie", $"{sessionCookieName}={tokenClienteMustChange}; {csrfCookie}");
                c3Req.Headers.Add("X-CSRF-TOKEN", csrfToken);
                using var c3Res = await client.SendAsync(c3Req, ct);
                Assert.Equal(HttpStatusCode.Forbidden, c3Res.StatusCode);
                using var errDoc = JsonDocument.Parse(await c3Res.Content.ReadAsStringAsync(ct));
                Assert.Equal(ErrorCodes.CambioPasswordRequerido, errDoc.RootElement.GetProperty("code").GetString());
            }

            // Forged mutating request WITHOUT CSRF must NOT consume cliente1's rate limit quota.
            for (var i = 0; i < 3; i++)
            {
                using var forged = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/avisos/999999/leer");
                forged.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente1}");
                using var forgedRes = await client.SendAsync(forged, ct);
                Assert.Equal(HttpStatusCode.Forbidden, forgedRes.StatusCode);
            }

            // Fetch valid CSRF pair for cliente1 and cliente2.
            string c1CsrfToken;
            string c1CsrfCookie;
            using (var c1CsrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/csrf"))
            {
                c1CsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente1}");
                using var c1CsrfRes = await client.SendAsync(c1CsrfReq, ct);
                c1CsrfRes.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await c1CsrfRes.Content.ReadAsStringAsync(ct));
                c1CsrfToken = doc.RootElement.GetProperty("token").GetString()!;
                c1CsrfCookie = c1CsrfRes.Headers.GetValues("Set-Cookie").First().Split(';', 2)[0];
            }

            string c2CsrfToken;
            string c2CsrfCookie;
            using (var c2CsrfReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/auth/csrf"))
            {
                c2CsrfReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente2}");
                using var c2CsrfRes = await client.SendAsync(c2CsrfReq, ct);
                c2CsrfRes.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await c2CsrfRes.Content.ReadAsStringAsync(ct));
                c2CsrfToken = doc.RootElement.GetProperty("token").GetString()!;
                c2CsrfCookie = c2CsrfRes.Headers.GetValues("Set-Cookie").First().Split(';', 2)[0];
            }

            // Unified ClienteLectura: cliente1 already used 1/2 via GET /api/v1/avisos; 1 PATCH consumes 2/2.
            using (var r = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/avisos/999999/leer"))
            {
                r.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente1}; {c1CsrfCookie}");
                r.Headers.Add("X-CSRF-TOKEN", c1CsrfToken);
                using var res = await client.SendAsync(r, ct);
                Assert.NotEqual(HttpStatusCode.TooManyRequests, res.StatusCode);
            }

            using (var limitedReq = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/avisos/999999/leer"))
            {
                limitedReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente1}; {c1CsrfCookie}");
                limitedReq.Headers.Add("X-CSRF-TOKEN", c1CsrfToken);
                using var limitedRes = await client.SendAsync(limitedReq, ct);
                Assert.Equal(HttpStatusCode.TooManyRequests, limitedRes.StatusCode);
                Assert.True(limitedRes.Headers.Contains("Retry-After"));
                using var doc = JsonDocument.Parse(await limitedRes.Content.ReadAsStringAsync(ct));
                Assert.Equal(ErrorCodes.LimiteExcedido, doc.RootElement.GetProperty("code").GetString());
            }

            // Cliente 2 from the exact same IP is NOT rate-limited on GET or PATCH (PS-33)!
            using (var c2AvisosReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/avisos"))
            {
                c2AvisosReq.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente2}");
                using var c2AvisosRes = await client.SendAsync(c2AvisosReq, ct);
                Assert.Equal(HttpStatusCode.OK, c2AvisosRes.StatusCode);
            }

            using (var c2Req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/avisos/999999/leer"))
            {
                c2Req.Headers.Add("Cookie", $"{sessionCookieName}={tokenCliente2}; {c2CsrfCookie}");
                c2Req.Headers.Add("X-CSRF-TOKEN", c2CsrfToken);
                using var c2Res = await client.SendAsync(c2Req, ct);
                Assert.NotEqual(HttpStatusCode.TooManyRequests, c2Res.StatusCode);
            }
        }
        finally
        {
            await CleanupOwnerAsync(ownerCs);
        }
    }

    private static HarrysDbContext CreateContext(string connectionString) =>
        new(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(connectionString).Options);

    private static void AssertPrivateNoStore(HttpResponseMessage response) =>
        Assert.True(
            response.Headers.CacheControl?.Private == true && response.Headers.CacheControl?.NoStore == true,
            $"Expected Cache-Control to include 'private' and 'no-store', got '{response.Headers.CacheControl}'.");

    private static async Task PrepareCleanDbAsync(string ownerCs, CancellationToken ct)
    {
        await using var ownerDb = CreateContext(ownerCs);
        await ownerDb.Database.MigrateAsync(ct);
        await CleanupAsync(ownerDb, ct);
    }

    private static async Task CleanupOwnerAsync(string ownerCs)
    {
        await using var ownerDb = CreateContext(ownerCs);
        await CleanupAsync(ownerDb, CancellationToken.None);
    }

    private static async Task CleanupAsync(HarrysDbContext ownerDb, CancellationToken ct)
    {
        await ownerDb.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                movimiento_inventario,
                entrada_surtido,
                producto_insumo,
                insumo,
                producto,
                categoria,
                ventana_entrega,
                horario_dia,
                registro_auditoria,
                clave_idempotencia,
                email_outbox,
                email_proveedor_uso,
                aviso_in_app,
                solicitud_arco,
                evento_seguridad,
                dispositivo_verificado,
                sesion_2fa,
                sesion_usuario,
                codigo_verificacion,
                codigo_recuperacion_totp,
                credencial_totp,
                cliente,
                cuenta_acceso,
                usuario,
                pago,
                orden_linea,
                orden,
                configuracion_sistema
            RESTART IDENTITY CASCADE;
            """,
            ct);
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
