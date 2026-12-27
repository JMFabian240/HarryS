using Harrys.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace Harrys.Tests.Unit;

public sealed class ModelSnapshotSyncTests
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

    [Fact]
    public void DbContextContainsAll28Entrega1Tables()
    {
        var options = new DbContextOptionsBuilder<HarrysDbContext>()
            .UseNpgsql("Host=localhost;Database=harrys;Username=harrys_app")
            .Options;

        using var dbContext = new HarrysDbContext(options);
        var actualTables = dbContext.Model.GetEntityTypes()
            .Select(e => e.GetTableName())
            .Where(name => name is not null)
            .Distinct()
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(28, actualTables.Count);
        foreach (var expected in ExpectedTables)
        {
            Assert.Contains(expected, actualTables);
        }
    }

    [Fact]
    public void MigrationSnapshotHasNoPendingModelChanges()
    {
        var options = new DbContextOptionsBuilder<HarrysDbContext>()
            .UseNpgsql("Host=localhost;Database=harrys;Username=harrys_app")
            .Options;

        using var dbContext = new HarrysDbContext(options);
        var migrationsAssembly = dbContext.GetService<IMigrationsAssembly>();
        var modelDiffer = dbContext.GetService<IMigrationsModelDiffer>();
        var designTimeModel = dbContext.GetService<IDesignTimeModel>();
        var modelInitializer = dbContext.GetService<IModelRuntimeInitializer>();

        Assert.NotNull(migrationsAssembly.ModelSnapshot);

        var snapshotModel = modelInitializer.Initialize(
            migrationsAssembly.ModelSnapshot!.Model,
            designTime: true,
            validationLogger: null);

        var hasChanges = modelDiffer.HasDifferences(
            snapshotModel.GetRelationalModel(),
            designTimeModel.Model.GetRelationalModel());

        Assert.False(hasChanges, "El ModelSnapshot no coincide con el modelo actual de HarrysDbContext.");
    }
}
