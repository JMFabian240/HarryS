using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Entities;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Configuracion.Entities;
using Harrys.Api.Modules.Inventory.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace Harrys.Tests.Integration;

[Collection(PostgresIntegrationGroup.Name)]
public sealed class InitialMigrationAndData02Tests
{
    private static readonly string[] ExpectedTables =
    [
        "usuario", "cuenta_acceso", "cliente", "credencial_totp", "codigo_recuperacion_totp",
        "codigo_verificacion", "sesion_usuario", "sesion_2fa", "dispositivo_verificado",
        "evento_seguridad", "solicitud_arco",
        "configuracion_sistema", "registro_auditoria", "clave_idempotencia",
        "email_proveedor_uso", "email_outbox", "aviso_in_app",
        "horario_dia", "ventana_entrega",
        "categoria", "producto", "insumo", "producto_insumo", "entrada_surtido", "movimiento_inventario",
        "orden", "orden_linea", "pago",
    ];

    private static (string OwnerCs, string AppCs) LoadConnectionStrings()
    {
        var env = LoadDotEnv();
        var host = Environment.GetEnvironmentVariable("TEST_PG_HOST") ?? "127.0.0.1";
        var port = Environment.GetEnvironmentVariable("TEST_PG_PORT") ?? "5433";
        var db = GetSetting("POSTGRES_DB", env);
        var ownerPass = GetSetting("HARRYS_OWNER_PASSWORD", env);
        var appPass = GetSetting("HARRYS_APP_PASSWORD", env);

        var owner = Environment.GetEnvironmentVariable("CONNECTION_STRINGS__MIGRATIONS")
            ?? $"Host={host};Port={port};Database={db};Username=harrys_owner;Password={ownerPass}";
        var app = Environment.GetEnvironmentVariable("CONNECTION_STRINGS__DEFAULT")
            ?? $"Host={host};Port={port};Database={db};Username=harrys_app;Password={appPass}";

        return (owner, app);
    }

    private static Dictionary<string, string> LoadDotEnv()
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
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
                    if (eq <= 0)
                    {
                        continue;
                    }

                    var key = trimmed[..eq].Trim();
                    var value = trimmed[(eq + 1)..].Trim().Trim('"');
                    result[key] = value;
                }

                break;
            }

            dir = dir.Parent;
        }

        return result;
    }

    private static string GetSetting(string key, Dictionary<string, string> env) =>
        Environment.GetEnvironmentVariable(key)
        ?? (env.TryGetValue(key, out var val) ? val : throw new InvalidOperationException($"Missing required setting: {key}"));

    [Fact]
    public async Task MigrateCreates28TablesEnforcesConstraintsAndHardensHarrysApp()
    {
        var ct = TestContext.Current.CancellationToken;
        var (ownerCs, appCs) = LoadConnectionStrings();

        var ownerOptions = new DbContextOptionsBuilder<HarrysDbContext>()
            .UseNpgsql(ownerCs)
            .Options;

        await using (var ownerDb = new HarrysDbContext(ownerOptions))
        {
            await ownerDb.Database.MigrateAsync(ct);

            var actualTables = await ownerDb.Database.SqlQueryRaw<string>(
                "SELECT tablename FROM pg_tables WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory'")
                .ToListAsync(ct);

            Assert.Equal(28, actualTables.Count);
            foreach (var expected in ExpectedTables)
            {
                Assert.Contains(expected, actualTables);
            }
        }

        // Verify constraints and DATA-02 immutability using harrys_app role.
        await using var appConnection = new NpgsqlConnection(appCs);
        await appConnection.OpenAsync(ct);
        await using var tx = await appConnection.BeginTransactionAsync(ct);

        var appOptions = new DbContextOptionsBuilder<HarrysDbContext>()
            .UseNpgsql(appConnection)
            .Options;

        await using var appDb = new HarrysDbContext(appOptions);
        await appDb.Database.UseTransactionAsync(tx, ct);

        // 1. Insert immutable audit row and verify UPDATE/DELETE are denied (42501).
        var audit = new RegistroAuditoria
        {
            ActorSistema = "TEST",
            Accion = "TEST_DATA02",
            Entidad = "sistema",
            Motivo = "Verificacion inmutabilidad DATA-02",
            CreadoEn = DateTimeOffset.UtcNow,
        };
        appDb.RegistrosAuditoria.Add(audit);
        await appDb.SaveChangesAsync(ct);

        await using (var sp1 = await SavepointAsync(tx, "sp_audit_upd", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "UPDATE registro_auditoria SET motivo = 'alterado' WHERE id = {0}",
                    [audit.Id],
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp1.RollbackAsync(ct);
        }

        await using (var sp2 = await SavepointAsync(tx, "sp_audit_del", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "DELETE FROM registro_auditoria WHERE id = {0}",
                    [audit.Id],
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp2.RollbackAsync(ct);
        }

        // 2. Insert movimiento_inventario and verify UPDATE/DELETE are denied (42501).
        var cat = new Categoria { Nombre = $"Cat-{Guid.NewGuid():N}"[..20], OrdenVisual = 1 };
        appDb.Categorias.Add(cat);
        await appDb.SaveChangesAsync(ct);

        var prod = new Producto
        {
            CategoriaId = cat.Id,
            Nombre = $"Prod-{Guid.NewGuid():N}"[..20],
            PrecioRegularCentavos = 1500,
            StockFisico = 10,
            StockReservado = 0,
        };
        appDb.Productos.Add(prod);
        await appDb.SaveChangesAsync(ct);

        var mov = new MovimientoInventario
        {
            ProductoId = prod.Id,
            Tipo = "AJUSTE_FISICO",
            SubStock = "REGULAR",
            CantidadDelta = 10m,
            CostoUnitario = 8.50m,
            Motivo = "Test DATA-02",
            CreadoEn = DateTimeOffset.UtcNow,
        };
        appDb.MovimientosInventario.Add(mov);
        await appDb.SaveChangesAsync(ct);

        await using (var sp3 = await SavepointAsync(tx, "sp_mov_upd", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "UPDATE movimiento_inventario SET motivo = 'alterado' WHERE id = {0}",
                    [mov.Id],
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp3.RollbackAsync(ct);
        }

        await using (var sp4 = await SavepointAsync(tx, "sp_mov_del", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "DELETE FROM movimiento_inventario WHERE id = {0}",
                    [mov.Id],
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp4.RollbackAsync(ct);
        }

        // 3. Constraint check: ck_producto_stock (stock_reservado > stock_fisico).
        await using (var sp5 = await SavepointAsync(tx, "sp_stock_ck", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "UPDATE producto SET stock_reservado = 99 WHERE id = {0}",
                    [prod.Id],
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
            await sp5.RollbackAsync(ct);
        }

        // 4. Constraint check: ck_mov_inv_producto_xor_insumo (neither set).
        await using (var sp6 = await SavepointAsync(tx, "sp_xor_ck", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "INSERT INTO movimiento_inventario (tipo, sub_stock, cantidad_delta, costo_unitario) VALUES ('AJUSTE_FISICO', 'REGULAR', 1, 1.00)",
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
            await sp6.RollbackAsync(ct);
        }

        // 5. Constraint check: ux_usuario_admin_unico (at most 1 ADMIN).
        await using (var sp7 = await SavepointAsync(tx, "sp_admin_ux", ct))
        {
            await appDb.Database.ExecuteSqlRawAsync(
                "INSERT INTO usuario (rol) SELECT 'ADMIN' WHERE NOT EXISTS (SELECT 1 FROM usuario WHERE rol = 'ADMIN')",
                ct);
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync("INSERT INTO usuario (rol) VALUES ('ADMIN')", ct);
            });
            Assert.Equal(PostgresErrorCodes.UniqueViolation, ex.SqlState);
            await sp7.RollbackAsync(ct);
        }

        // 6. Constraint check: ck_config_singleton (id must be 1).
        await using (var sp8 = await SavepointAsync(tx, "sp_cfg_ck", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    "INSERT INTO configuracion_sistema (id, datos_bancarios_json, punto_fijo, limite_fiado_general_centavos) OVERRIDING SYSTEM VALUE VALUES (2, '{{}}'::jsonb, 'Entrada', 0)",
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
            await sp8.RollbackAsync(ct);
        }

        // 7. Privilege hardening: harrys_app must NOT be able to INSERT/UPDATE/DELETE __EFMigrationsHistory (PR6-W5).
        await using (var sp9 = await SavepointAsync(tx, "sp_mig_ins", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    """INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion") VALUES ('20990101_Fake', '10.0.0')""",
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp9.RollbackAsync(ct);
        }

        await using (var sp10 = await SavepointAsync(tx, "sp_mig_upd", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    """UPDATE "__EFMigrationsHistory" SET "ProductVersion" = '0.0.0'""",
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp10.RollbackAsync(ct);
        }

        await using (var sp11 = await SavepointAsync(tx, "sp_mig_del", ct))
        {
            var ex = await Assert.ThrowsAsync<PostgresException>(async () =>
            {
                await appDb.Database.ExecuteSqlRawAsync(
                    """DELETE FROM "__EFMigrationsHistory" """,
                    ct);
            });
            Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, ex.SqlState);
            await sp11.RollbackAsync(ct);
        }

        await tx.RollbackAsync(ct);
    }

    private static async Task<SavepointScope> SavepointAsync(
        NpgsqlTransaction tx,
        string name,
        CancellationToken ct)
    {
        await tx.SaveAsync(name, ct);
        return new SavepointScope(tx, name);
    }

    private sealed class SavepointScope(NpgsqlTransaction tx, string name) : IAsyncDisposable
    {
        private bool _rolledBack;

        public async Task RollbackAsync(CancellationToken ct)
        {
            await tx.RollbackAsync(name, ct);
            _rolledBack = true;
        }

        public async ValueTask DisposeAsync()
        {
            if (!_rolledBack)
            {
                await tx.ReleaseAsync(name);
            }
        }
    }
}
