using System.Security.Cryptography;
using System.Text;
using Harrys.Api.Common.Security;
using Harrys.Api.Data;
using Harrys.Api.Modules.Auditoria.Services;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Configuracion.Models;
using Harrys.Api.Modules.Inventory.Entities;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Schedule.Entities;
using Microsoft.EntityFrameworkCore;

namespace Harrys.Api.Cli;

public sealed class CliCommandRunner(
    HarrysDbContext db,
    IPasswordHasher passwordHasher,
    IAuditoriaService auditoria,
    IConfiguration configuration,
    TimeProvider timeProvider,
    string environmentName,
    TextWriter stdout,
    TextWriter stderr)
{
    public const int AdminMinPasswordLength = 16;
    public const int AdminMaxPasswordLength = 128;

    // TODO: [2026-12-27] Cargar diccionario embebido de 10 000 contraseñas comunes (PS-06) en T4 junto con el módulo Auth.
    private static readonly HashSet<string> CommonWeakPasswords = new(StringComparer.OrdinalIgnoreCase)
    {
        "password12345678",
        "1234567890123456",
        "qwertyuiopasdfgh",
        "administrador123",
        "harrysadmin12345",
        "cambiar_admin_password_min_16_chars",
    };

    private static readonly HashSet<string> SupportedCommands = new(StringComparer.Ordinal)
    {
        "seed-base",
        "seed-demo",
        "admin-bootstrap",
        "admin-reset-totp",
    };

    private static readonly (string Nombre, int Orden)[] BaseCategorias =
    [
        ("Bebidas", 1),
        ("Snacks", 2),
        ("Dulces", 3),
        ("Comida del día", 4),
    ];

    public static bool IsCliCommand(string[] args) =>
        args.Length > 0 && SupportedCommands.Contains(args[0]);

    public async Task<int> RunAsync(string[] args, CancellationToken ct = default)
    {
        if (args.Length == 0 || !SupportedCommands.Contains(args[0]))
        {
            await stderr.WriteLineAsync("Comando CLI no reconocido. Use: seed-base | seed-demo | admin-bootstrap | admin-reset-totp");
            return 1;
        }

        if (args.Length > 1)
        {
            await stderr.WriteLineAsync($"ERROR: El comando '{args[0]}' no admite argumentos adicionales.");
            return 1;
        }

        return args[0] switch
        {
            "seed-base" => await SeedBaseAsync(ct),
            "seed-demo" => await SeedDemoAsync(ct),
            "admin-bootstrap" => await AdminBootstrapAsync(ct),
            "admin-reset-totp" => await AdminResetTotpAsync(ct),
            _ => 1,
        };
    }

    private async Task<int> SeedBaseAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();

        // Check ADMIN seed credentials BEFORE opening mutations if ADMIN does not exist yet (PS-14).
        var adminExists = await db.Usuarios.AnyAsync(u => u.Rol == "ADMIN", ct);
        string? adminUsername = null;
        string? adminEmail = null;
        string? adminPassword = null;

        const string adminTelefono = "0000000000";
        if (!adminExists)
        {
            adminUsername = (ResolveSetting("ADMIN_SEED:USERNAME", "ADMIN_SEED__USERNAME") ?? "admin").Trim().ToLowerInvariant();
            adminEmail = (ResolveSetting("ADMIN_SEED:EMAIL", "ADMIN_SEED__EMAIL") ?? "admin@harrys.local").Trim().ToLowerInvariant();
            adminPassword = ResolveSetting("ADMIN_SEED:PASSWORD", "ADMIN_SEED__PASSWORD");

            if (adminUsername.Length is 0 or > 40)
            {
                await stderr.WriteLineAsync("ERROR: ADMIN_SEED__USERNAME debe tener entre 1 y 40 caracteres.");
                return 1;
            }

            if (adminEmail.Length is 0 or > 160 || !adminEmail.Contains('@', StringComparison.Ordinal))
            {
                await stderr.WriteLineAsync("ERROR: ADMIN_SEED__EMAIL debe ser un correo válido de hasta 160 caracteres.");
                return 1;
            }

            if (string.IsNullOrEmpty(adminPassword) ||
                adminPassword.Length < AdminMinPasswordLength ||
                adminPassword.Length > AdminMaxPasswordLength)
            {
                await stderr.WriteLineAsync(
                    $"ERROR (PS-14/PS-06): ADMIN_SEED__PASSWORD es obligatorio al crear el administrador y debe tener entre {AdminMinPasswordLength} y {AdminMaxPasswordLength} caracteres.");
                return 1;
            }

            if (string.Equals(adminPassword, adminUsername, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(adminPassword, adminEmail, StringComparison.OrdinalIgnoreCase) ||
                CommonWeakPasswords.Contains(adminPassword))
            {
                await stderr.WriteLineAsync(
                    "ERROR (PS-06): ADMIN_SEED__PASSWORD no puede ser común ni coincidir con el usuario o correo del administrador.");
                return 1;
            }

            var collision = await db.CuentasAcceso.AnyAsync(
                c => c.Username == adminUsername || c.Email == adminEmail || c.Telefono == adminTelefono,
                ct);
            if (collision)
            {
                await stderr.WriteLineAsync(
                    "ERROR: Ya existe una cuenta con el usuario, correo o teléfono configurado para el administrador.");
                return 1;
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (!await db.ConfiguracionesSistema.AnyAsync(c => c.Id == ConfiguracionDefaults.SingletonId, ct))
        {
            db.ConfiguracionesSistema.Add(ConfiguracionDefaults.CreateDefaultEntity(now));
            await db.SaveChangesAsync(ct);
        }

        for (short dia = 1; dia <= 5; dia++)
        {
            var horario = await db.HorariosDia
                .Include(h => h.Ventanas)
                .FirstOrDefaultAsync(h => h.DiaSemana == dia, ct);

            if (horario is null)
            {
                horario = new HorarioDia
                {
                    DiaSemana = dia,
                    HoraApertura = new TimeOnly(8, 0),
                    HoraCierre = new TimeOnly(18, 0),
                    Activo = true,
                    ActualizadoEn = now,
                };
                db.HorariosDia.Add(horario);
                await db.SaveChangesAsync(ct);
            }

            if (horario.Ventanas.Count == 0)
            {
                db.VentanasEntrega.AddRange(
                    new VentanaEntrega
                    {
                        HorarioDiaId = horario.Id,
                        Nombre = "Matutina",
                        HoraInicio = new TimeOnly(10, 0),
                        HoraFin = new TimeOnly(12, 0),
                        CorteMinutos = ConfiguracionDefaults.CorteMinutosDefault,
                        CupoMaximo = null,
                        Activa = true,
                    },
                    new VentanaEntrega
                    {
                        HorarioDiaId = horario.Id,
                        Nombre = "Vespertina",
                        HoraInicio = new TimeOnly(14, 0),
                        HoraFin = new TimeOnly(16, 0),
                        CorteMinutos = ConfiguracionDefaults.CorteMinutosDefault,
                        CupoMaximo = null,
                        Activa = true,
                    });
                await db.SaveChangesAsync(ct);
            }
        }

        foreach (var (nombre, orden) in BaseCategorias)
        {
            if (!await db.Categorias.AnyAsync(c => c.Nombre == nombre, ct))
            {
                db.Categorias.Add(new Categoria
                {
                    Nombre = nombre,
                    OrdenVisual = orden,
                    Activo = true,
                });
            }
        }

        await db.SaveChangesAsync(ct);

        if (!adminExists && adminPassword is not null && adminUsername is not null && adminEmail is not null)
        {
            var usuario = new Usuario
            {
                Rol = "ADMIN",
                Activo = true,
                CreadoEn = now,
                ActualizadoEn = now,
            };
            db.Usuarios.Add(usuario);
            await db.SaveChangesAsync(ct);

            var cuenta = new CuentaAcceso
            {
                UsuarioId = usuario.Id,
                Username = adminUsername.Trim().ToLowerInvariant(),
                Email = adminEmail.Trim().ToLowerInvariant(),
                Telefono = adminTelefono,
                PasswordHash = passwordHasher.Hash(adminPassword),
                CorreoVerificado = true,
                DebeCambiarPassword = true,
                AvisoPrivacidadAceptadoEn = now,
                CreadoEn = now,
                ActualizadoEn = now,
            };
            db.CuentasAcceso.Add(cuenta);
            await db.SaveChangesAsync(ct);

            auditoria.Agregar(new AuditoriaEntrada(
                UsuarioId: null,
                ActorSistema: "cli:seed-base",
                Accion: "ADMIN_SEMBRADO",
                Entidad: "cuenta_acceso",
                EntidadId: cuenta.Id,
                Motivo: "Sembrado inicial del administrador único con cambio de contraseña obligatorio (PS-14)."));
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        await stdout.WriteLineAsync("seed-base completado correctamente.");
        return 0;
    }

    private async Task<int> SeedDemoAsync(CancellationToken ct)
    {
        if (!string.Equals(environmentName, "Development", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(environmentName, "Testing", StringComparison.OrdinalIgnoreCase))
        {
            await stderr.WriteLineAsync("ERROR: seed-demo solo está permitido en los entornos Development o Testing.");
            return 1;
        }

        var baseResult = await SeedBaseAsync(ct);
        if (baseResult != 0)
        {
            return baseResult;
        }

        var now = timeProvider.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var categorias = await db.Categorias.ToDictionaryAsync(c => c.Nombre, StringComparer.Ordinal, ct);
        (string Categoria, string Nombre, string Descripcion, long PrecioCentavos, decimal Costo, int Stock, bool EsDelDia)[] demoProducts =
        [
            ("Bebidas", "Agua Natural 600 ml", "Botella de agua purificada fría.", 1500, 7.50m, 24, false),
            ("Bebidas", "Café Americano", "Café recién hecho de la mañana.", 2500, 10.00m, 15, true),
            ("Snacks", "Papas Clásicas", "Bolsa individual de 45 g.", 2200, 13.00m, 18, false),
            ("Dulces", "Galletas de Avena", "Paquete con 4 piezas.", 2000, 11.50m, 16, false),
            ("Comida del día", "Sandwich de Jamón", "Preparado al día con pan integral.", 4500, 24.00m, 10, true),
        ];

        foreach (var item in demoProducts)
        {
            if (!categorias.TryGetValue(item.Categoria, out var cat))
            {
                continue;
            }

            if (!await db.Productos.AnyAsync(p => p.Nombre == item.Nombre, ct))
            {
                var producto = new Producto
                {
                    CategoriaId = cat.Id,
                    Nombre = item.Nombre,
                    Descripcion = item.Descripcion,
                    PrecioRegularCentavos = item.PrecioCentavos,
                    CostoPromedioPonderado = item.Costo,
                    StockFisico = item.Stock,
                    StockReservado = 0,
                    StockRemate = 0,
                    StockRemateReservado = 0,
                    UmbralStockBajo = 5,
                    EsDelDia = item.EsDelDia,
                    PermitePedidosDemanda = item.EsDelDia,
                    GeneraPuntos = true,
                    Activo = true,
                };
                db.Productos.Add(producto);
                await db.SaveChangesAsync(ct);

                db.MovimientosInventario.Add(new MovimientoInventario
                {
                    ProductoId = producto.Id,
                    Tipo = "ENTRADA_PAQUETE",
                    SubStock = "REGULAR",
                    CantidadDelta = item.Stock,
                    CostoUnitario = item.Costo,
                    Motivo = "Stock inicial de demostración (seed-demo).",
                    CreadoEn = now,
                });
            }
        }

        const string demoEmail = "demo.cliente@harrys.local";
        const string demoUsername = "cliente_demo";
        const string demoTelefono = "5512345678";
        var demoExists = await db.CuentasAcceso.AnyAsync(
            c => c.Email == demoEmail || c.Username == demoUsername || c.Telefono == demoTelefono,
            ct);
        if (!demoExists)
        {
            var demoUser = new Usuario
            {
                Rol = "CLIENTE",
                Activo = true,
                CreadoEn = now,
                ActualizadoEn = now,
            };
            db.Usuarios.Add(demoUser);
            await db.SaveChangesAsync(ct);

            db.CuentasAcceso.Add(new CuentaAcceso
            {
                UsuarioId = demoUser.Id,
                Username = demoUsername,
                Email = demoEmail,
                Telefono = demoTelefono,
                PasswordHash = passwordHasher.Hash("DemoCliente2026!"),
                CorreoVerificado = true,
                DebeCambiarPassword = false,
                AvisoPrivacidadAceptadoEn = now,
                CreadoEn = now,
                ActualizadoEn = now,
            });

            db.Clientes.Add(new Cliente
            {
                UsuarioId = demoUser.Id,
                NombreCompleto = "Cliente Demo Harry´S",
                IdentificadorEscolar = "DEMO0001",
                CreadoEn = now,
                ActualizadoEn = now,
            });
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await stdout.WriteLineAsync("seed-demo completado correctamente.");
        return 0;
    }

    private async Task<int> AdminBootstrapAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var adminCuenta = await db.CuentasAcceso
            .FromSqlRaw(
                """
                SELECT ca.*
                FROM cuenta_acceso ca
                INNER JOIN usuario u ON u.id = ca.usuario_id
                WHERE u.rol = 'ADMIN'
                FOR UPDATE OF ca
                """)
            .Include(c => c.CredencialTotp)
            .FirstOrDefaultAsync(ct);

        if (adminCuenta is null)
        {
            await tx.RollbackAsync(ct);
            await stderr.WriteLineAsync("ERROR: No existe cuenta de administrador. Ejecute seed-base primero.");
            return 1;
        }

        if (adminCuenta.CredencialTotp is { TotpActivo: true })
        {
            await tx.RollbackAsync(ct);
            await stderr.WriteLineAsync("ERROR (PS-39): El administrador ya tiene TOTP activo. Use admin-reset-totp primero.");
            return 1;
        }

        var code = SecretCodeGenerator.GenerateBootstrapCode(12);
        var expiraEn = now.AddMinutes(15);

        var previos = await db.CodigosVerificacion
            .Where(c => c.CuentaAccesoId == adminCuenta.Id && c.Proposito == "ADMIN_BOOTSTRAP" && c.UsadoEn == null)
            .ToListAsync(ct);
        foreach (var previo in previos)
        {
            previo.UsadoEn = now;
        }

        db.CodigosVerificacion.Add(new CodigoVerificacion
        {
            CuentaAccesoId = adminCuenta.Id,
            Proposito = "ADMIN_BOOTSTRAP",
            NuevoEmail = null,
            CodigoHash = passwordHasher.Hash(code),
            IntentosFallidos = 0,
            ExpiraEn = expiraEn,
            CreadoEn = now,
        });

        auditoria.Agregar(new AuditoriaEntrada(
            UsuarioId: null,
            ActorSistema: GetOsActor(),
            Accion: "ADMIN_BOOTSTRAP_EMITIDO",
            Entidad: "cuenta_acceso",
            EntidadId: adminCuenta.Id,
            Motivo: "Emisión de código de arranque de un solo uso para enrolamiento TOTP del administrador (PS-39)."));

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        // Print plaintext code ONCE to stdout; never stored or logged.
        await stdout.WriteLineAsync($"CODIGO: {code}");
        await stdout.WriteLineAsync($"EXPIRA_EN: {expiraEn:O}");
        return 0;
    }

    private async Task<int> AdminResetTotpAsync(CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '2s'", ct);

        var adminCuenta = await db.CuentasAcceso
            .FromSqlRaw(
                """
                SELECT ca.*
                FROM cuenta_acceso ca
                INNER JOIN usuario u ON u.id = ca.usuario_id
                WHERE u.rol = 'ADMIN'
                FOR UPDATE OF ca
                """)
            .Include(c => c.CredencialTotp)
            .FirstOrDefaultAsync(ct);

        if (adminCuenta is null)
        {
            await tx.RollbackAsync(ct);
            await stderr.WriteLineAsync("ERROR: No existe cuenta de administrador.");
            return 1;
        }

        var actor = GetOsActor();

        if (adminCuenta.CredencialTotp is not null)
        {
            db.CredencialesTotp.Remove(adminCuenta.CredencialTotp);
        }

        var sesiones = await db.SesionesUsuario
            .Where(s => s.CuentaAccesoId == adminCuenta.Id && s.RevocadoEn == null)
            .ToListAsync(ct);
        foreach (var sesion in sesiones)
        {
            sesion.RevocadoEn = now;
        }

        var sesiones2Fa = await db.Sesiones2Fa
            .Where(s => s.CuentaAccesoId == adminCuenta.Id && s.ConsumidoEn == null)
            .ToListAsync(ct);
        foreach (var s2fa in sesiones2Fa)
        {
            s2fa.ConsumidoEn = now;
        }

        var dispositivos = await db.DispositivosVerificados
            .Where(d => d.CuentaAccesoId == adminCuenta.Id && d.RevocadoEn == null)
            .ToListAsync(ct);
        foreach (var disp in dispositivos)
        {
            disp.RevocadoEn = now;
        }

        var bootstrapCodes = await db.CodigosVerificacion
            .Where(c => c.CuentaAccesoId == adminCuenta.Id && c.Proposito == "ADMIN_BOOTSTRAP" && c.UsadoEn == null)
            .ToListAsync(ct);
        foreach (var code in bootstrapCodes)
        {
            code.UsadoEn = now;
        }

        auditoria.Agregar(new AuditoriaEntrada(
            UsuarioId: null,
            ActorSistema: actor,
            Accion: "ADMIN_TOTP_REINICIADO",
            Entidad: "cuenta_acceso",
            EntidadId: adminCuenta.Id,
            Motivo: "Reinicio de TOTP del administrador por CLI del servidor (PS-46)."));

        // Non-PII security event per PS-47 / RF-117.
        // TODO: [2026-12-26] Migrar a HMAC-SHA256 con clave de servidor cuando T4 incorpore Data Protection.
        db.EventosSeguridad.Add(new EventoSeguridad
        {
            CuentaAccesoId = adminCuenta.Id,
            IdentificadorHash = Sha256Hex(adminCuenta.Username),
            Tipo = "TOTP_RESET",
            IpHash = Sha256Hex(actor),
            CreadoEn = now,
        });

        // P1 security alert enqueued asynchronously (RN-01 / PS-47).
        db.EmailOutbox.Add(new EmailOutbox
        {
            UsuarioId = adminCuenta.UsuarioId,
            DestinatarioEmail = adminCuenta.Email,
            Asunto = "Alerta de seguridad: TOTP reiniciado por CLI",
            CuerpoTexto = "Se reinició la verificación en dos pasos (TOTP) de la cuenta de administrador desde la CLI del servidor. Se revocaron sesiones y dispositivos verificados.",
            Prioridad = "P1",
            Estado = "PENDIENTE",
            Intentos = 0,
            ProximoIntentoEn = now,
            CreadoEn = now,
        });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await stdout.WriteLineAsync("admin-reset-totp completado. Ejecute admin-bootstrap para emitir un nuevo código de arranque.");
        return 0;
    }

    private static string Sha256Hex(string value) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private string? ResolveSetting(params string[] keys)
    {
        foreach (var key in keys)
        {
            var value = configuration[key];
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    private static string GetOsActor()
    {
        var osUser = string.IsNullOrWhiteSpace(Environment.UserName) ? "desconocido" : Environment.UserName.Trim();
        var actor = $"cli:{osUser}";
        return actor.Length <= 80 ? actor : actor[..80];
    }
}
