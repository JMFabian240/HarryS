using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Harrys.Api.Cli;
using Harrys.Api.Common.Errors;
using Harrys.Api.Common.Security;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Services;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Configuracion.Models;
using Harrys.Api.Modules.Configuracion.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit;

namespace Harrys.Tests.Integration;

[Collection(PostgresIntegrationGroup.Name)]
public sealed class ConfiguracionAndCliTests
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "TestHeader";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!Request.Headers.TryGetValue("X-Test-Role", out var roleValues))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var role = roleValues.ToString();
            var userId = Request.Headers.TryGetValue("X-Test-UserId", out var idValues)
                ? idValues.ToString()
                : "1";

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim(ClaimTypes.Role, role),
                new Claim(HarrysClaimTypes.DebeCambiarPassword, "false"),
                new Claim(HarrysClaimTypes.TotpActivo, string.Equals(role, "ADMIN", StringComparison.OrdinalIgnoreCase) ? "true" : "false"),
            };
            var identity = new ClaimsIdentity(claims, SchemeName);
            var principal = new ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        protected override Task HandleChallengeAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }
    }

    private sealed class ThrowingConfiguracionService : IConfiguracionService
    {
        public Task<ConfiguracionSistemaDto> ObtenerAsync(CancellationToken ct = default) =>
            throw new InvalidOperationException("boom");

        public Task<ConfiguracionSistemaDto> ActualizarAsync(JsonElement patch, long adminUsuarioId, CancellationToken ct = default) =>
            throw new InvalidOperationException("boom");

        public Task<ConfiguracionSistemaDto> RestablecerFabricaAsync(long adminUsuarioId, CancellationToken ct = default) =>
            throw new InvalidOperationException("boom");
    }

    [Fact]
    public async Task AdminUnhandledExceptionReturns500WithPrivateNoStore()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("AUTH:COOKIE_SECURE", "false");
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IConfiguracionService>();
                    services.AddScoped<IConfiguracionService, ThrowingConfiguracionService>();
                    services.AddAuthentication(options =>
                        {
                            options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                            options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                            options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                        })
                        .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
                });
            });

        using var client = factory.CreateClient();
        using var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/configuracion");
        req.Headers.Add("X-Test-Role", "ADMIN");
        req.Headers.Add("X-Test-UserId", "1");

        using var res = await client.SendAsync(req, ct);
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        AssertPrivateNoStore(res);
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
        Assert.Equal(ErrorCodes.ErrorInterno, doc.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task CliSeedBaseBootstrapResetAndConfiguracionEndpointsWorkEndToEnd()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();
        var now = new DateTimeOffset(2026, 12, 26, 18, 0, 0, TimeSpan.Zero);
        var time = new FixedTimeProvider(now);
        var hasher = new Argon2idPasswordHasher();

        // Ensure clean schema state on ephemeral test DB.
        await using (var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options))
        {
            await ownerDb.Database.MigrateAsync(ct);
            await CleanupAsync(ownerDb, CancellationToken.None);
        }

        try
        {
            // 1. seed-base MUST FAIL on extra args, invalid username/email, weak/common/<16/>128/equal passwords (PS-14, PS-06). Runs as harrys_app!
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                var weakConfig = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ADMIN_SEED:USERNAME"] = "admin_t2",
                        ["ADMIN_SEED:EMAIL"] = "admin-t2@harrys.local",
                        ["ADMIN_SEED:PASSWORD"] = "ShortPass123!",
                    })
                    .Build();

                using var output = new StringWriter();
                using var error = new StringWriter();
                var runner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), weakConfig, time, "Development", output, error);
                Assert.NotEqual(0, await runner.RunAsync(["seed-base", "--dry-run"], ct));
                var exitCode = await runner.RunAsync(["seed-base"], ct);

                Assert.NotEqual(0, exitCode);
                Assert.Contains("16", error.ToString(), StringComparison.Ordinal);
                Assert.False(await db.Usuarios.AnyAsync(u => u.Rol == "ADMIN", ct));
                Assert.False(await db.ConfiguracionesSistema.AnyAsync(ct));

                var commonConfig = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ADMIN_SEED:USERNAME"] = "admin_t2",
                        ["ADMIN_SEED:EMAIL"] = "admin-t2@harrys.local",
                        ["ADMIN_SEED:PASSWORD"] = "password12345678",
                    })
                    .Build();
                using var out2 = new StringWriter();
                using var err2 = new StringWriter();
                var commonRunner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), commonConfig, time, "Development", out2, err2);
                Assert.NotEqual(0, await commonRunner.RunAsync(["seed-base"], ct));
                Assert.False(await db.ConfiguracionesSistema.AnyAsync(ct));

                // PS-06: >128 chars, equal to username, equal to email
                var invalidPasswords = new[]
                {
                    ("admin_t2", "admin-t2@harrys.local", new string('A', 129)),
                    ("admin_t2_16chars", "admin-t2@harrys.local", "admin_t2_16chars"),
                    ("admin_t2", "admin-t2@harrys.local", "admin-t2@harrys.local"),
                };
                foreach (var (u, e, p) in invalidPasswords)
                {
                    var cfg = new ConfigurationBuilder()
                        .AddInMemoryCollection(new Dictionary<string, string?>
                        {
                            ["ADMIN_SEED:USERNAME"] = u,
                            ["ADMIN_SEED:EMAIL"] = e,
                            ["ADMIN_SEED:PASSWORD"] = p,
                        })
                        .Build();
                    using var o = new StringWriter();
                    using var er = new StringWriter();
                    var r = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), cfg, time, "Development", o, er);
                    Assert.NotEqual(0, await r.RunAsync(["seed-base"], ct));
                    Assert.False(await db.ConfiguracionesSistema.AnyAsync(ct));
                }

                // Pre-check uniqueness collision BEFORE inserting configuracion_sistema (id=1).
                var collidingUser = new Usuario
                {
                    Rol = "CLIENTE",
                    Activo = true,
                    CreadoEn = now,
                    ActualizadoEn = now,
                };
                db.Usuarios.Add(collidingUser);
                await db.SaveChangesAsync(ct);
                db.CuentasAcceso.Add(new CuentaAcceso
                {
                    UsuarioId = collidingUser.Id,
                    Username = "admin_t2",
                    Email = "otro@harrys.local",
                    Telefono = "5500001111",
                    PasswordHash = hasher.Hash("ClienteClave123!"),
                    CorreoVerificado = true,
                    DebeCambiarPassword = false,
                    AvisoPrivacidadAceptadoEn = now,
                    CreadoEn = now,
                    ActualizadoEn = now,
                });
                await db.SaveChangesAsync(ct);

                var collideConfig = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ADMIN_SEED:USERNAME"] = "admin_t2",
                        ["ADMIN_SEED:EMAIL"] = "admin-t2@harrys.local",
                        ["ADMIN_SEED:PASSWORD"] = "AdminStrongPassword2026!",
                    })
                    .Build();
                using var collideOut = new StringWriter();
                using var collideErr = new StringWriter();
                var collideRunner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), collideConfig, time, "Development", collideOut, collideErr);
                Assert.NotEqual(0, await collideRunner.RunAsync(["seed-base"], ct));
                Assert.False(await db.ConfiguracionesSistema.AnyAsync(ct));

                await using var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options);
                await CleanupAsync(ownerDb, CancellationToken.None);
            }

            // 2. seed-base succeeds with >=16 chars as harrys_app, sets DebeCambiarPassword=true, seeds singleton + L-V schedules + categories.
            long adminUserId;
            long adminCuentaId;
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                var strongConfig = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ADMIN_SEED:USERNAME"] = "admin_t2",
                        ["ADMIN_SEED:EMAIL"] = "admin-t2@harrys.local",
                        ["ADMIN_SEED:PASSWORD"] = "AdminStrongPassword2026!",
                    })
                    .Build();

                using var output = new StringWriter();
                using var error = new StringWriter();
                var runner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), strongConfig, time, "Development", output, error);
                var exitCode = await runner.RunAsync(["seed-base"], ct);

                Assert.Equal(0, exitCode);

                var configRow = await db.ConfiguracionesSistema.AsNoTracking().SingleAsync(c => c.Id == 1, ct);
                Assert.Equal(ConfiguracionDefaults.PuntoFijo, configRow.PuntoFijo);
                Assert.Equal(ConfiguracionDefaults.ExpiracionVentanaMin, configRow.ExpiracionVentanaMin);

                var horarios = await db.HorariosDia.Include(h => h.Ventanas).AsNoTracking().ToListAsync(ct);
                Assert.Equal(5, horarios.Count);
                Assert.All(horarios, h =>
                {
                    Assert.InRange(h.DiaSemana, (short)1, (short)5);
                    Assert.True(h.Ventanas.Count >= 1);
                });

                var adminCuenta = await db.CuentasAcceso
                    .Include(c => c.Usuario)
                    .AsNoTracking()
                    .SingleAsync(c => c.Usuario.Rol == "ADMIN", ct);
                Assert.True(adminCuenta.CorreoVerificado);
                Assert.True(adminCuenta.DebeCambiarPassword);
                Assert.True(hasher.Verify("AdminStrongPassword2026!", adminCuenta.PasswordHash));
                adminUserId = adminCuenta.UsuarioId;
                adminCuentaId = adminCuenta.Id;
            }

            // 3. seed-base second run is idempotent as harrys_app EVEN after removing ADMIN_SEED__PASSWORD (PS-14).
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                var emptyConfig = new ConfigurationBuilder().Build();
                using var output = new StringWriter();
                using var error = new StringWriter();
                var runner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), emptyConfig, time, "Production", output, error);
                var exitCode = await runner.RunAsync(["seed-base"], ct);

                Assert.Equal(0, exitCode);
                Assert.Equal(1, await db.ConfiguracionesSistema.CountAsync(ct));
                Assert.Equal(5, await db.HorariosDia.CountAsync(ct));
                Assert.Equal(1, await db.Usuarios.CountAsync(u => u.Rol == "ADMIN", ct));
            }

            // 4. seed-demo fails closed outside Development/Testing (Production AND Staging) and runs idempotently as harrys_app.
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                var emptyConfig = new ConfigurationBuilder().Build();
                using var prodOut = new StringWriter();
                using var prodErr = new StringWriter();
                var prodRunner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), emptyConfig, time, "Production", prodOut, prodErr);
                Assert.NotEqual(0, await prodRunner.RunAsync(["seed-demo"], ct));

                using var stagingOut = new StringWriter();
                using var stagingErr = new StringWriter();
                var stagingRunner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), emptyConfig, time, "Staging", stagingOut, stagingErr);
                Assert.NotEqual(0, await stagingRunner.RunAsync(["seed-demo"], ct));

                using var devOut1 = new StringWriter();
                using var devErr1 = new StringWriter();
                var devRunner1 = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), emptyConfig, time, "Development", devOut1, devErr1);
                Assert.Equal(0, await devRunner1.RunAsync(["seed-demo"], ct));
                var productCount1 = await db.Productos.CountAsync(ct);
                Assert.True(productCount1 > 0);
                Assert.Equal(1, await db.Clientes.CountAsync(ct));

                using var devOut2 = new StringWriter();
                using var devErr2 = new StringWriter();
                var devRunner2 = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), emptyConfig, time, "Development", devOut2, devErr2);
                Assert.Equal(0, await devRunner2.RunAsync(["seed-demo"], ct));
                Assert.Equal(productCount1, await db.Productos.CountAsync(ct));
                Assert.Equal(1, await db.Clientes.CountAsync(ct));
                Assert.Equal(productCount1, await db.MovimientosInventario.CountAsync(m => m.Tipo == "ENTRADA_PAQUETE", ct));
            }

            // 5. admin-bootstrap emits 12-char unambiguous code hashed in codigo_verificacion (15 min expiry), no plaintext in audit (PS-39). Runs as harrys_app.
            string bootstrapCode;
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                using var output = new StringWriter();
                using var error = new StringWriter();
                var runner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), new ConfigurationBuilder().Build(), time, "Production", output, error);
                var exitCode = await runner.RunAsync(["admin-bootstrap"], ct);

                Assert.Equal(0, exitCode);
                var outText = output.ToString();
                var codeLine = outText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                    .First(line => line.StartsWith("CODIGO:", StringComparison.Ordinal));
                bootstrapCode = codeLine["CODIGO:".Length..].Trim();
                Assert.Equal(12, bootstrapCode.Length);

                var row = await db.CodigosVerificacion.AsNoTracking()
                    .SingleAsync(c => c.CuentaAccesoId == adminCuentaId && c.Proposito == "ADMIN_BOOTSTRAP" && c.UsadoEn == null, ct);
                Assert.Null(row.NuevoEmail);
                Assert.Equal(now.AddMinutes(15), row.ExpiraEn);
                Assert.True(hasher.Verify(bootstrapCode, row.CodigoHash));

                var audit = await db.RegistrosAuditoria.AsNoTracking()
                    .Where(a => a.Accion == "ADMIN_BOOTSTRAP_EMITIDO")
                    .SingleAsync(ct);
                Assert.DoesNotContain(bootstrapCode, audit.Motivo, StringComparison.Ordinal);
                Assert.DoesNotContain(bootstrapCode, audit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
            }

            // 6. admin-bootstrap MUST FAIL if ADMIN already has active TOTP (runs as harrys_app).
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                var cred = new CredencialTotp
                {
                    CuentaAccesoId = adminCuentaId,
                    TotpSecretoCifrado = "enc-secret",
                    TotpActivo = true,
                    TotpUltimoPaso = 1,
                    ActivadoEn = now,
                    ActualizadoEn = now,
                };
                db.CredencialesTotp.Add(cred);
                await db.SaveChangesAsync(ct);

                db.CodigosRecuperacionTotp.Add(new CodigoRecuperacionTotp
                {
                    CredencialTotpId = cred.Id,
                    CodigoHash = hasher.Hash("RECUP12345"),
                    CreadoEn = now,
                });
                db.SesionesUsuario.Add(new SesionUsuario
                {
                    CuentaAccesoId = adminCuentaId,
                    TokenHash = "session-hash-t2",
                    ExpiraEn = now.AddDays(1),
                    CreadoEn = now,
                });
                db.Sesiones2Fa.Add(new Sesion2Fa
                {
                    CuentaAccesoId = adminCuentaId,
                    TokenHash = "s2fa-hash-t2",
                    ExpiraEn = now.AddMinutes(10),
                    CreadoEn = now,
                });
                db.DispositivosVerificados.Add(new DispositivoVerificado
                {
                    CuentaAccesoId = adminCuentaId,
                    TokenHash = "device-hash-t2",
                    NombreDescriptivo = "Laptop Admin",
                    UltimoUsoEn = now,
                    ExpiraEn = now.AddDays(30),
                    CreadoEn = now,
                });
                await db.SaveChangesAsync(ct);

                using var output = new StringWriter();
                using var error = new StringWriter();
                var runner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), new ConfigurationBuilder().Build(), time, "Production", output, error);
                Assert.NotEqual(0, await runner.RunAsync(["admin-bootstrap"], ct));
            }

            // 7. admin-reset-totp rejects extra args without mutating state, then resets TOTP/sessions/devices and logs event + P1 alert. Runs as harrys_app.
            await using (var db = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(appCs).Options))
            {
                using var helpOut = new StringWriter();
                using var helpErr = new StringWriter();
                var helpRunner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), new ConfigurationBuilder().Build(), time, "Production", helpOut, helpErr);
                Assert.NotEqual(0, await helpRunner.RunAsync(["admin-reset-totp", "--help"], ct));
                Assert.True(await db.CredencialesTotp.AnyAsync(c => c.CuentaAccesoId == adminCuentaId, ct));
                Assert.All(await db.SesionesUsuario.Where(s => s.CuentaAccesoId == adminCuentaId).ToListAsync(ct), s => Assert.Null(s.RevocadoEn));

                // Fail-closed in Production when SECURITY__EVENT_HMAC_KEY is missing (PS-47).
                using var noKeyOut = new StringWriter();
                using var noKeyErr = new StringWriter();
                var noKeyRunner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), new ConfigurationBuilder().Build(), time, "Production", noKeyOut, noKeyErr);
                Assert.NotEqual(0, await noKeyRunner.RunAsync(["admin-reset-totp"], ct));
                Assert.True(await db.CredencialesTotp.AnyAsync(c => c.CuentaAccesoId == adminCuentaId, ct));
                Assert.All(await db.SesionesUsuario.Where(s => s.CuentaAccesoId == adminCuentaId).ToListAsync(ct), s => Assert.Null(s.RevocadoEn));

                const string hmacSecret = "test-security-event-hmac-key-at-least-32-bytes-long!";
                var hmacConfig = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["SECURITY__EVENT_HMAC_KEY"] = hmacSecret,
                    })
                    .Build();

                using var output = new StringWriter();
                using var error = new StringWriter();
                var runner = new CliCommandRunner(db, hasher, new AuditoriaService(db, time), hmacConfig, time, "Production", output, error);
                var exitCode = await runner.RunAsync(["admin-reset-totp"], ct);

                Assert.Equal(0, exitCode);
                Assert.False(await db.CredencialesTotp.AnyAsync(c => c.CuentaAccesoId == adminCuentaId, ct));
                Assert.False(await db.CodigosRecuperacionTotp.AnyAsync(ct));
                Assert.All(await db.SesionesUsuario.Where(s => s.CuentaAccesoId == adminCuentaId).ToListAsync(ct), s => Assert.NotNull(s.RevocadoEn));
                Assert.All(await db.Sesiones2Fa.Where(s => s.CuentaAccesoId == adminCuentaId).ToListAsync(ct), s => Assert.NotNull(s.ConsumidoEn));
                Assert.All(await db.DispositivosVerificados.Where(d => d.CuentaAccesoId == adminCuentaId).ToListAsync(ct), d => Assert.NotNull(d.RevocadoEn));
                Assert.All(await db.CodigosVerificacion.Where(c => c.CuentaAccesoId == adminCuentaId && c.Proposito == "ADMIN_BOOTSTRAP").ToListAsync(ct), c => Assert.NotNull(c.UsadoEn));

                var audit = await db.RegistrosAuditoria.AsNoTracking()
                    .SingleAsync(a => a.Accion == "ADMIN_TOTP_REINICIADO", ct);
                Assert.StartsWith("cli:", audit.ActorSistema, StringComparison.Ordinal);

                var secEvent = await db.EventosSeguridad.AsNoTracking()
                    .SingleAsync(e => e.CuentaAccesoId == adminCuentaId && e.Tipo == "TOTP_RESET", ct);
                Assert.Equal(64, secEvent.IdentificadorHash.Length);
                Assert.Equal(64, secEvent.IpHash.Length);
                Assert.Equal(
                    TokenCryptoHelper.ComputeHmacSha256Hex("admin_t2", Encoding.UTF8.GetBytes(hmacSecret)),
                    secEvent.IdentificadorHash);
                Assert.NotEqual(
                    TokenCryptoHelper.ComputeSha256Hex("admin_t2"),
                    secEvent.IdentificadorHash);

                var outboxAlert = await db.EmailOutbox.AsNoTracking()
                    .SingleAsync(e => e.UsuarioId == adminUserId && e.Prioridad == "P1", ct);
                Assert.Equal("PENDIENTE", outboxAlert.Estado);
                Assert.Contains("TOTP", outboxAlert.Asunto, StringComparison.Ordinal);
            }

            // 8. HTTP endpoints via WebApplicationFactory with test role header middleware (harrys_app role).
            await using var factory = new WebApplicationFactory<Program>()
                .WithWebHostBuilder(builder =>
                {
                    builder.UseEnvironment("Development");
                    builder.UseSetting("CONNECTION_STRINGS:DEFAULT", appCs);
                    builder.UseSetting("SMTP:ENABLE_OUTBOX_WORKER", "false");
                    builder.UseSetting("AUTH:COOKIE_SECURE", "false");
                    builder.ConfigureTestServices(services =>
                    {
                        services.RemoveAll<TimeProvider>();
                        services.AddSingleton<TimeProvider>(time);
                        services.AddAuthentication(options =>
                            {
                                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                                options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                            })
                            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
                    });
                });

            using var client = factory.CreateClient();

            // Unauthenticated -> 401 with private, no-store
            using (var res = await client.GetAsync("/api/v1/admin/configuracion", ct))
            {
                Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
                AssertPrivateNoStore(res);
            }

            // CLIENTE -> 403 with private, no-store
            using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/configuracion"))
            {
                req.Headers.Add("X-Test-Role", "CLIENTE");
                req.Headers.Add("X-Test-UserId", "999");
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
                AssertPrivateNoStore(res);
            }

            // Unknown admin route -> 404 via UseStatusCodePages with private, no-store
            using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/configuracion/inexistente"))
            {
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
                AssertPrivateNoStore(res);
            }

            // Disallowed method -> 405 via UseStatusCodePages with private, no-store
            using (var req = new HttpRequestMessage(HttpMethod.Delete, "/api/v1/admin/configuracion"))
            {
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.MethodNotAllowed, res.StatusCode);
                AssertPrivateNoStore(res);
            }

            // ADMIN GET -> 200 + Cache-Control: private, no-store
            using (var req = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/configuracion"))
            {
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                AssertPrivateNoStore(res);

                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
                Assert.Equal(ConfiguracionDefaults.PuntoFijo, doc.RootElement.GetProperty("punto_fijo").GetString());
                Assert.Equal(ConfiguracionDefaults.FiadoActivo, doc.RootElement.GetProperty("fiado_general_activo").GetBoolean());
                Assert.Equal(1000L, doc.RootElement.GetProperty("tasa_centavos_por_punto").GetInt64());
            }

            // ADMIN PATCH (application/merge-patch+json) -> updates fields, preserves unpatched bank subfields, normalizes 1.50 -> 1.5, & writes immutable audit row.
            using (var req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/configuracion"))
            {
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                req.Content = new StringContent(
                    """{"punto_fijo":"Explanada Norte","banco":"BBVA","fiado_general_activo":false,"tasa_centavos_por_punto":1250,"expiracion_horas":1.50}""",
                    Encoding.UTF8);
                req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/merge-patch+json");

                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.True(res.Headers.CacheControl?.Private == true && res.Headers.CacheControl?.NoStore == true);

                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
                Assert.Equal("Explanada Norte", doc.RootElement.GetProperty("punto_fijo").GetString());
                Assert.Equal("BBVA", doc.RootElement.GetProperty("banco").GetString());
                Assert.Equal(ConfiguracionDefaults.Titular, doc.RootElement.GetProperty("titular").GetString());
                Assert.Equal(ConfiguracionDefaults.ClabeOCuenta, doc.RootElement.GetProperty("clabe_o_cuenta").GetString());
                Assert.Equal(ConfiguracionDefaults.ReferenciaInstruccion, doc.RootElement.GetProperty("referencia_instruccion").GetString());
                Assert.False(doc.RootElement.GetProperty("fiado_general_activo").GetBoolean());
                Assert.Equal(1250L, doc.RootElement.GetProperty("tasa_centavos_por_punto").GetInt64());
                Assert.Equal("1.5", doc.RootElement.GetProperty("expiracion_horas").GetRawText());
            }

            // ADMIN PATCH empty merge-patch {} -> 200 OK without adding an extra audit row.
            int auditCountBeforeEmpty;
            await using (var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options))
            {
                auditCountBeforeEmpty = await ownerDb.RegistrosAuditoria.CountAsync(ct);
            }

            using (var req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/configuracion"))
            {
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                req.Content = new StringContent("{}", Encoding.UTF8);
                req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/merge-patch+json");
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
            }

            await using (var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options))
            {
                Assert.Equal(auditCountBeforeEmpty, await ownerDb.RegistrosAuditoria.CountAsync(ct));
            }

            // ADMIN PATCH unsupported Content-Type (application/json) & non-UTF-8 charset -> 415 with private, no-store.
            foreach (var badMediaType in new[] { "application/json", "application/merge-patch+json; charset=iso-8859-1" })
            {
                using var req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/configuracion");
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                req.Content = new StringContent("{}", Encoding.UTF8);
                req.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(badMediaType);
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.UnsupportedMediaType, res.StatusCode);
                AssertPrivateNoStore(res);
            }

            // ADMIN PATCH invalid payloads (unknown prop, null, out-of-range, duplicates, NUL byte, non-object, malformed) -> 400 VALIDACION_INVALIDA.
            string[] badPatches =
            [
                """{"propiedad_desconocida":1}""",
                """{"punto_fijo":null}""",
                """{"expiracion_ventana_min":4}""",
                """{"expiracion_horas":1.25}""",
                """{"depuracion_cuentas_horas":12}""",
                """{"limite_strikes":3,"limite_strikes":5}""",
                """{"punto_fijo":"Edificio\u0000A"}""",
                """[]""",
                """{malformed""",
                "",
            ];
            foreach (var badJson in badPatches)
            {
                using var req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/configuracion");
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                req.Content = new StringContent(badJson, Encoding.UTF8);
                req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/merge-patch+json");

                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
                AssertPrivateNoStore(res);
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
                Assert.Equal(ErrorCodes.ValidacionInvalida, doc.RootElement.GetProperty("code").GetString());
            }

            // Lock timeout (55P03) -> 409 OCUPADO_REINTENTAR with private, no-store (PS-23).
            await using (var lockConn = new NpgsqlConnection(appCs))
            {
                await lockConn.OpenAsync(ct);
                await using var lockTx = await lockConn.BeginTransactionAsync(ct);
                await using (var lockCmd = new NpgsqlCommand("SELECT 1 FROM configuracion_sistema WHERE id = 1 FOR UPDATE", lockConn, lockTx))
                {
                    await lockCmd.ExecuteScalarAsync(ct);
                }

                using var req = new HttpRequestMessage(HttpMethod.Patch, "/api/v1/admin/configuracion");
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                req.Content = new StringContent("""{"punto_fijo":"Bloqueado"}""", Encoding.UTF8);
                req.Content.Headers.ContentType = new MediaTypeHeaderValue("application/merge-patch+json");

                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
                AssertPrivateNoStore(res);
                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
                Assert.Equal(ErrorCodes.OcupadoReintentar, doc.RootElement.GetProperty("code").GetString());

                await lockTx.RollbackAsync(ct);
            }

            // Mutate horario_dia before restablecer to prove RF-122 does NOT touch schedules.
            await using (var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options))
            {
                var lunes = await ownerDb.HorariosDia.SingleAsync(h => h.DiaSemana == 1, ct);
                lunes.HoraCierre = new TimeOnly(17, 30);
                await ownerDb.SaveChangesAsync(ct);
            }

            // ADMIN POST /restablecer -> resets configuracion_sistema (id=1) in-place, keeps horarios, writes audit.
            using (var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/configuracion/restablecer"))
            {
                req.Headers.Add("X-Test-Role", "ADMIN");
                req.Headers.Add("X-Test-UserId", adminUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                using var res = await TestCsrfClientHelper.SendWithCsrfAsync(client, req, ct);
                Assert.Equal(HttpStatusCode.OK, res.StatusCode);
                Assert.True(res.Headers.CacheControl?.Private == true && res.Headers.CacheControl?.NoStore == true);

                using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct));
                Assert.Equal(ConfiguracionDefaults.PuntoFijo, doc.RootElement.GetProperty("punto_fijo").GetString());
                Assert.Equal(ConfiguracionDefaults.FiadoActivo, doc.RootElement.GetProperty("fiado_general_activo").GetBoolean());
                Assert.Equal(1000L, doc.RootElement.GetProperty("tasa_centavos_por_punto").GetInt64());
            }

            await using (var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options))
            {
                var lunes = await ownerDb.HorariosDia.AsNoTracking().SingleAsync(h => h.DiaSemana == 1, ct);
                Assert.Equal(new TimeOnly(17, 30), lunes.HoraCierre);

                var auditRows = await ownerDb.RegistrosAuditoria.AsNoTracking().ToListAsync(ct);
                var auditActions = auditRows.Select(a => a.Accion).ToList();
                Assert.Contains("CONFIGURACION_ACTUALIZADA", auditActions);
                Assert.Contains("CONFIGURACION_RESTABLECIDA", auditActions);

                var updateAudit = auditRows.Single(a => a.Accion == "CONFIGURACION_ACTUALIZADA");
                Assert.DoesNotContain("BBVA", updateAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(ConfiguracionDefaults.Titular, updateAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(ConfiguracionDefaults.ClabeOCuenta, updateAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(ConfiguracionDefaults.ReferenciaInstruccion, updateAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
                Assert.Contains("[REDACTADO]", updateAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);

                var resetAudit = auditRows.Single(a => a.Accion == "CONFIGURACION_RESTABLECIDA");
                Assert.DoesNotContain(ConfiguracionDefaults.Titular, resetAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(ConfiguracionDefaults.ClabeOCuenta, resetAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
                Assert.DoesNotContain(ConfiguracionDefaults.ReferenciaInstruccion, resetAudit.SnapshotJson ?? string.Empty, StringComparison.Ordinal);
            }
        }
        finally
        {
            await using var ownerDb = new HarrysDbContext(new DbContextOptionsBuilder<HarrysDbContext>().UseNpgsql(ownerCs).Options);
            await CleanupAsync(ownerDb, CancellationToken.None);
        }
    }

    private static void AssertPrivateNoStore(HttpResponseMessage response) =>
        Assert.True(
            response.Headers.CacheControl?.Private == true && response.Headers.CacheControl?.NoStore == true,
            $"Expected Cache-Control to include 'private' and 'no-store', got '{response.Headers.CacheControl}'.");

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
