using Harrys.Api.Common.Idempotency;
using Harrys.Api.Modules.Auditoria.Entities;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Configuracion.Entities;
using Harrys.Api.Modules.Inventory.Entities;
using Harrys.Api.Modules.Notifications.Entities;
using Harrys.Api.Modules.Orders.Entities;
using Harrys.Api.Modules.Schedule.Entities;
using Microsoft.EntityFrameworkCore;

namespace Harrys.Api.Data;

public sealed class HarrysDbContext(DbContextOptions<HarrysDbContext> options) : DbContext(options)
{
    // Auth (11)
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<CuentaAcceso> CuentasAcceso => Set<CuentaAcceso>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<CredencialTotp> CredencialesTotp => Set<CredencialTotp>();
    public DbSet<CodigoRecuperacionTotp> CodigosRecuperacionTotp => Set<CodigoRecuperacionTotp>();
    public DbSet<CodigoVerificacion> CodigosVerificacion => Set<CodigoVerificacion>();
    public DbSet<SesionUsuario> SesionesUsuario => Set<SesionUsuario>();
    public DbSet<Sesion2Fa> Sesiones2Fa => Set<Sesion2Fa>();
    public DbSet<DispositivoVerificado> DispositivosVerificados => Set<DispositivoVerificado>();
    public DbSet<EventoSeguridad> EventosSeguridad => Set<EventoSeguridad>();
    public DbSet<SolicitudArco> SolicitudesArco => Set<SolicitudArco>();

    // Base transversal (6)
    public DbSet<ConfiguracionSistema> ConfiguracionesSistema => Set<ConfiguracionSistema>();
    public DbSet<RegistroAuditoria> RegistrosAuditoria => Set<RegistroAuditoria>();
    public DbSet<ClaveIdempotencia> ClavesIdempotencia => Set<ClaveIdempotencia>();
    public DbSet<EmailProveedorUso> EmailProveedoresUso => Set<EmailProveedorUso>();
    public DbSet<EmailOutbox> EmailOutbox => Set<EmailOutbox>();
    public DbSet<AvisoInApp> AvisosInApp => Set<AvisoInApp>();

    // Schedule base (2)
    public DbSet<HorarioDia> HorariosDia => Set<HorarioDia>();
    public DbSet<VentanaEntrega> VentanasEntrega => Set<VentanaEntrega>();

    // Inventory base (6)
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Insumo> Insumos => Set<Insumo>();
    public DbSet<ProductoInsumo> ProductosInsumos => Set<ProductoInsumo>();
    public DbSet<EntradaSurtido> EntradasSurtido => Set<EntradaSurtido>();
    public DbSet<MovimientoInventario> MovimientosInventario => Set<MovimientoInventario>();

    // Orders base (3)
    public DbSet<Orden> Ordenes => Set<Orden>();
    public DbSet<OrdenLinea> OrdenLineas => Set<OrdenLinea>();
    public DbSet<Pago> Pagos => Set<Pago>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HarrysDbContext).Assembly);
    }
}
