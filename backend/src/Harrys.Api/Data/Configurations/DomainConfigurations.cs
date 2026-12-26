using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Inventory.Entities;
using Harrys.Api.Modules.Orders.Entities;
using Harrys.Api.Modules.Schedule.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Harrys.Api.Data.Configurations;

internal sealed class HorarioDiaConfiguration : IEntityTypeConfiguration<HorarioDia>
{
    public void Configure(EntityTypeBuilder<HorarioDia> builder)
    {
        builder.ToTable("horario_dia", t =>
        {
            t.HasCheckConstraint("ck_horario_dia_semana", "dia_semana BETWEEN 1 AND 5");
            t.HasCheckConstraint("ck_horario_dia_rango", "hora_cierre > hora_apertura");
        });

        builder.HasKey(x => x.Id).HasName("pk_horario_dia");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.DiaSemana).HasColumnName("dia_semana").IsRequired();
        builder.Property(x => x.HoraApertura).HasColumnName("hora_apertura").HasColumnType("time").IsRequired();
        builder.Property(x => x.HoraCierre).HasColumnName("hora_cierre").HasColumnType("time").IsRequired();
        builder.Property(x => x.Activo).HasColumnName("activo").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasIndex(x => x.DiaSemana).HasDatabaseName("uq_horario_dia_semana").IsUnique();
    }
}

internal sealed class VentanaEntregaConfiguration : IEntityTypeConfiguration<VentanaEntrega>
{
    public void Configure(EntityTypeBuilder<VentanaEntrega> builder)
    {
        builder.ToTable("ventana_entrega", t =>
        {
            t.HasCheckConstraint("ck_ventana_rango", "hora_fin > hora_inicio");
            t.HasCheckConstraint("ck_ventana_corte", "corte_minutos >= 0");
            t.HasCheckConstraint("ck_ventana_cupo", "cupo_maximo IS NULL OR cupo_maximo > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_ventana_entrega");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.HorarioDiaId).HasColumnName("horario_dia_id").IsRequired();
        builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(60).IsRequired();
        builder.Property(x => x.HoraInicio).HasColumnName("hora_inicio").HasColumnType("time").IsRequired();
        builder.Property(x => x.HoraFin).HasColumnName("hora_fin").HasColumnType("time").IsRequired();
        builder.Property(x => x.CorteMinutos).HasColumnName("corte_minutos").IsRequired();
        builder.Property(x => x.CupoMaximo).HasColumnName("cupo_maximo");
        builder.Property(x => x.Activa).HasColumnName("activa").HasDefaultValue(true).IsRequired();

        builder.HasOne(x => x.HorarioDia)
            .WithMany(h => h.Ventanas)
            .HasForeignKey(x => x.HorarioDiaId)
            .HasConstraintName("fk_ventana_horario")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class CategoriaConfiguration : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> builder)
    {
        builder.ToTable("categoria");
        builder.HasKey(x => x.Id).HasName("pk_categoria");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(80).IsRequired();
        builder.Property(x => x.OrdenVisual).HasColumnName("orden_visual").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.Activo).HasColumnName("activo").HasDefaultValue(true).IsRequired();

        builder.HasIndex(x => x.Nombre).HasDatabaseName("uq_categoria_nombre").IsUnique();
    }
}

internal sealed class ProductoConfiguration : IEntityTypeConfiguration<Producto>
{
    public void Configure(EntityTypeBuilder<Producto> builder)
    {
        builder.ToTable("producto", t =>
        {
            t.HasCheckConstraint("ck_producto_precio", "precio_regular_centavos >= 0");
            t.HasCheckConstraint(
                "ck_producto_stock",
                "stock_fisico >= 0 AND stock_reservado >= 0 AND stock_reservado <= stock_fisico AND stock_remate >= 0 AND stock_remate_reservado >= 0 AND stock_remate_reservado <= stock_remate");
            t.HasCheckConstraint("ck_producto_tope_demanda", "tope_pedidos_diario IS NULL OR tope_pedidos_diario > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_producto");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CategoriaId).HasColumnName("categoria_id").IsRequired();
        builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120).IsRequired();
        builder.Property(x => x.Descripcion).HasColumnName("descripcion").HasColumnType("text");
        builder.Property(x => x.ImagenUrl).HasColumnName("imagen_url").HasMaxLength(255);
        builder.Property(x => x.PrecioRegularCentavos).HasColumnName("precio_regular_centavos").IsRequired();
        builder.Property(x => x.CostoPromedioPonderado).HasColumnName("costo_promedio_ponderado").HasColumnType("numeric(10,2)").HasDefaultValue(0.00m).IsRequired();
        builder.Property(x => x.StockFisico).HasColumnName("stock_fisico").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.StockReservado).HasColumnName("stock_reservado").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.StockRemate).HasColumnName("stock_remate").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.StockRemateReservado).HasColumnName("stock_remate_reservado").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.UmbralStockBajo).HasColumnName("umbral_stock_bajo").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.EsDelDia).HasColumnName("es_del_dia").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.PermitePedidosDemanda).HasColumnName("permite_pedidos_demanda").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.TopePedidosDiario).HasColumnName("tope_pedidos_diario");
        builder.Property(x => x.GeneraPuntos).HasColumnName("genera_puntos").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.Activo).HasColumnName("activo").HasDefaultValue(true).IsRequired();

        builder.HasOne(x => x.Categoria)
            .WithMany(c => c.Productos)
            .HasForeignKey(x => x.CategoriaId)
            .HasConstraintName("fk_producto_categoria")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Nombre).HasDatabaseName("uq_producto_nombre").IsUnique();
    }
}

internal sealed class InsumoConfiguration : IEntityTypeConfiguration<Insumo>
{
    public void Configure(EntityTypeBuilder<Insumo> builder)
    {
        builder.ToTable("insumo", t =>
        {
            t.HasCheckConstraint("ck_insumo_stock", "stock_fisico >= 0 AND umbral_stock_bajo >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_insumo");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.Nombre).HasColumnName("nombre").HasMaxLength(120).IsRequired();
        builder.Property(x => x.UnidadMedida).HasColumnName("unidad_medida").HasMaxLength(24).IsRequired();
        builder.Property(x => x.EsConsumibleMenor).HasColumnName("es_consumible_menor").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.CostoPromedioPonderado).HasColumnName("costo_promedio_ponderado").HasColumnType("numeric(10,2)").HasDefaultValue(0.00m).IsRequired();
        builder.Property(x => x.StockFisico).HasColumnName("stock_fisico").HasColumnType("numeric(12,3)").HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.UmbralStockBajo).HasColumnName("umbral_stock_bajo").HasColumnType("numeric(12,3)").HasDefaultValue(0m).IsRequired();
        builder.Property(x => x.Activo).HasColumnName("activo").HasDefaultValue(true).IsRequired();

        builder.HasIndex(x => x.Nombre).HasDatabaseName("uq_insumo_nombre").IsUnique();
    }
}

internal sealed class ProductoInsumoConfiguration : IEntityTypeConfiguration<ProductoInsumo>
{
    public void Configure(EntityTypeBuilder<ProductoInsumo> builder)
    {
        builder.ToTable("producto_insumo", t =>
        {
            t.HasCheckConstraint(
                "ck_producto_insumo_modo",
                "(cantidad_por_unidad IS NOT NULL AND cantidad_por_unidad > 0 AND rendimiento_estimado IS NULL) OR (rendimiento_estimado IS NOT NULL AND rendimiento_estimado > 0 AND cantidad_por_unidad IS NULL)");
        });

        builder.HasKey(x => x.Id).HasName("pk_producto_insumo");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.ProductoId).HasColumnName("producto_id").IsRequired();
        builder.Property(x => x.InsumoId).HasColumnName("insumo_id").IsRequired();
        builder.Property(x => x.CantidadPorUnidad).HasColumnName("cantidad_por_unidad").HasColumnType("numeric(10,3)");
        builder.Property(x => x.RendimientoEstimado).HasColumnName("rendimiento_estimado").HasColumnType("numeric(10,2)");

        builder.HasOne(x => x.Producto)
            .WithMany(p => p.InsumosVinculados)
            .HasForeignKey(x => x.ProductoId)
            .HasConstraintName("fk_producto_insumo_producto")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Insumo)
            .WithMany(i => i.ProductosVinculados)
            .HasForeignKey(x => x.InsumoId)
            .HasConstraintName("fk_producto_insumo_insumo")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ProductoId, x.InsumoId })
            .HasDatabaseName("uq_producto_insumo")
            .IsUnique();
    }
}

internal sealed class EntradaSurtidoConfiguration : IEntityTypeConfiguration<EntradaSurtido>
{
    public void Configure(EntityTypeBuilder<EntradaSurtido> builder)
    {
        builder.ToTable("entrada_surtido", t =>
        {
            t.HasCheckConstraint("ck_entrada_surtido_tipo", "tipo IN ('PAQUETE', 'MIX')");
            t.HasCheckConstraint("ck_entrada_surtido_costo", "costo_total_centavos >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_entrada_surtido");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(16).IsRequired();
        builder.Property(x => x.CostoTotalCentavos).HasColumnName("costo_total_centavos").IsRequired();
        builder.Property(x => x.ProveedorNota).HasColumnName("proveedor_nota").HasColumnType("text");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
    }
}

internal sealed class MovimientoInventarioConfiguration : IEntityTypeConfiguration<MovimientoInventario>
{
    public void Configure(EntityTypeBuilder<MovimientoInventario> builder)
    {
        builder.ToTable("movimiento_inventario", t =>
        {
            t.HasCheckConstraint(
                "ck_mov_inv_producto_xor_insumo",
                "(producto_id IS NOT NULL AND insumo_id IS NULL) OR (producto_id IS NULL AND insumo_id IS NOT NULL)");
            t.HasCheckConstraint(
                "ck_mov_inv_tipo",
                "tipo IN ('ENTRADA_PAQUETE', 'ENTRADA_MIX', 'PREPARACION_DIA', 'RESERVA', 'LIBERACION', 'VENTA', 'CANJE', 'BAJA_MERMA', 'BAJA_AUTOCONSUMO', 'AJUSTE_FISICO', 'DEVOLUCION')");
            t.HasCheckConstraint(
                "ck_mov_inv_sub_stock",
                "sub_stock IN ('REGULAR', 'REMATE', 'INSUMO')");
        });

        builder.HasKey(x => x.Id).HasName("pk_movimiento_inventario");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.ProductoId).HasColumnName("producto_id");
        builder.Property(x => x.InsumoId).HasColumnName("insumo_id");
        builder.Property(x => x.OrdenLineaId).HasColumnName("orden_linea_id");
        builder.Property(x => x.CanjeId).HasColumnName("canje_id");
        builder.Property(x => x.EntradaSurtidoId).HasColumnName("entrada_surtido_id");
        builder.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(24).IsRequired();
        builder.Property(x => x.SubStock).HasColumnName("sub_stock").HasMaxLength(16).IsRequired();
        builder.Property(x => x.CantidadDelta).HasColumnName("cantidad_delta").HasColumnType("numeric(12,3)").IsRequired();
        builder.Property(x => x.CostoUnitario).HasColumnName("costo_unitario").HasColumnType("numeric(10,2)").IsRequired();
        builder.Property(x => x.Motivo).HasColumnName("motivo").HasColumnType("text");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.Producto)
            .WithMany()
            .HasForeignKey(x => x.ProductoId)
            .HasConstraintName("fk_mov_inv_producto")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Insumo)
            .WithMany()
            .HasForeignKey(x => x.InsumoId)
            .HasConstraintName("fk_mov_inv_insumo")
            .OnDelete(DeleteBehavior.Restrict);

        // FK escalar [ADP]: sin propiedad de navegación hacia Orders.
        builder.HasOne<OrdenLinea>()
            .WithMany()
            .HasForeignKey(x => x.OrdenLineaId)
            .HasConstraintName("fk_mov_inv_orden_linea_adp")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.EntradaSurtido)
            .WithMany()
            .HasForeignKey(x => x.EntradaSurtidoId)
            .HasConstraintName("fk_mov_inv_entrada_surtido")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.ProductoId, x.CreadoEn })
            .HasDatabaseName("ix_mov_inv_producto_fecha")
            .HasFilter("producto_id IS NOT NULL");
    }
}

internal sealed class OrdenConfiguration : IEntityTypeConfiguration<Orden>
{
    public void Configure(EntityTypeBuilder<Orden> builder)
    {
        builder.ToTable("orden", t =>
        {
            t.HasCheckConstraint(
                "ck_orden_modalidad",
                "modalidad IN ('VENTA_DIRECTA', 'COMPRA', 'APARTADO', 'PEDIDO')");
            t.HasCheckConstraint(
                "ck_orden_estado",
                "estado_orden IN ('CONFIRMADA', 'ENTREGADA', 'CANCELADA_CLIENTE', 'CANCELADA_ADMIN', 'REEMPLAZADA', 'EXPIRADA', 'ANULADA')");
            t.HasCheckConstraint("ck_orden_total", "total_centavos >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_orden");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.ClienteId).HasColumnName("cliente_id");
        builder.Property(x => x.OrdenOrigenId).HasColumnName("orden_origen_id");
        builder.Property(x => x.VentanaEntregaId).HasColumnName("ventana_entrega_id");
        builder.Property(x => x.VentanaOriginalId).HasColumnName("ventana_original_id");
        builder.Property(x => x.CodigoCorto).HasColumnName("codigo_corto").HasMaxLength(6).IsRequired();
        builder.Property(x => x.Modalidad).HasColumnName("modalidad").HasMaxLength(20).IsRequired();
        builder.Property(x => x.EstadoOrden).HasColumnName("estado_orden").HasMaxLength(24).IsRequired();
        builder.Property(x => x.FechaEntrega).HasColumnName("fecha_entrega").HasColumnType("date").IsRequired();
        builder.Property(x => x.FechaOriginal).HasColumnName("fecha_original").HasColumnType("date");
        builder.Property(x => x.Reprogramada).HasColumnName("reprogramada").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.Reasignada).HasColumnName("reasignada").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.Revertida).HasColumnName("revertida").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.GraciaHasta).HasColumnName("gracia_hasta").HasColumnType("timestamptz");
        builder.Property(x => x.TotalCentavos).HasColumnName("total_centavos").IsRequired();
        builder.Property(x => x.MotivoCierre).HasColumnName("motivo_cierre").HasColumnType("text");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne<Cliente>()
            .WithMany()
            .HasForeignKey(x => x.ClienteId)
            .HasConstraintName("fk_orden_cliente")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.OrdenOrigen)
            .WithMany()
            .HasForeignKey(x => x.OrdenOrigenId)
            .HasConstraintName("fk_orden_origen")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<VentanaEntrega>()
            .WithMany()
            .HasForeignKey(x => x.VentanaEntregaId)
            .HasConstraintName("fk_orden_ventana_entrega")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<VentanaEntrega>()
            .WithMany()
            .HasForeignKey(x => x.VentanaOriginalId)
            .HasConstraintName("fk_orden_ventana_original")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.CodigoCorto).HasDatabaseName("uq_orden_codigo_corto").IsUnique();
        builder.HasIndex(x => x.OrdenOrigenId)
            .HasDatabaseName("ux_orden_origen")
            .IsUnique()
            .HasFilter("orden_origen_id IS NOT NULL");
        builder.HasIndex(x => new { x.FechaEntrega, x.EstadoOrden }).HasDatabaseName("ix_orden_fecha_estado");
        builder.HasIndex(x => new { x.ClienteId, x.EstadoOrden }).HasDatabaseName("ix_orden_cliente_estado");
    }
}

internal sealed class OrdenLineaConfiguration : IEntityTypeConfiguration<OrdenLinea>
{
    public void Configure(EntityTypeBuilder<OrdenLinea> builder)
    {
        builder.ToTable("orden_linea", t =>
        {
            t.HasCheckConstraint("ck_orden_linea_cantidad", "cantidad > 0");
            t.HasCheckConstraint("ck_orden_linea_precio", "precio_unitario_congelado >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_orden_linea");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.OrdenId).HasColumnName("orden_id").IsRequired();
        builder.Property(x => x.ProductoId).HasColumnName("producto_id").IsRequired();
        builder.Property(x => x.ProductoEntregadoId).HasColumnName("producto_entregado_id");
        builder.Property(x => x.RemateConfigId).HasColumnName("remate_config_id");
        builder.Property(x => x.Cantidad).HasColumnName("cantidad").IsRequired();
        builder.Property(x => x.EsRemate).HasColumnName("es_remate").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.BajoDemanda).HasColumnName("bajo_demanda").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.PromocionAplicada).HasColumnName("promocion_aplicada").HasMaxLength(40);
        builder.Property(x => x.PrecioUnitarioCongelado).HasColumnName("precio_unitario_congelado").IsRequired();
        builder.Property(x => x.CogsUnitarioCongelado).HasColumnName("cogs_unitario_congelado").HasColumnType("numeric(10,2)").IsRequired();
        builder.Property(x => x.GeneraPuntosCongelado).HasColumnName("genera_puntos_congelado").IsRequired();
        builder.Property(x => x.TasaPuntosCongelada).HasColumnName("tasa_puntos_congelada").HasColumnType("numeric(10,2)").IsRequired();

        builder.HasOne(x => x.Orden)
            .WithMany(o => o.Lineas)
            .HasForeignKey(x => x.OrdenId)
            .HasConstraintName("fk_orden_linea_orden")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Producto>()
            .WithMany()
            .HasForeignKey(x => x.ProductoId)
            .HasConstraintName("fk_orden_linea_producto")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Producto>()
            .WithMany()
            .HasForeignKey(x => x.ProductoEntregadoId)
            .HasConstraintName("fk_orden_linea_producto_entregado")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class PagoConfiguration : IEntityTypeConfiguration<Pago>
{
    public void Configure(EntityTypeBuilder<Pago> builder)
    {
        builder.ToTable("pago", t =>
        {
            t.HasCheckConstraint(
                "ck_pago_estado",
                "estado_pago IN ('PENDIENTE', 'PAGADO', 'FIADO', 'CONDONADO_INCOBRABLE', 'REVERTIDO')");
            t.HasCheckConstraint(
                "ck_pago_metodo",
                "metodo_pago IS NULL OR metodo_pago IN ('EFECTIVO', 'TARJETA_TERMINAL', 'TRANSFERENCIA')");
            t.HasCheckConstraint("ck_pago_monto", "monto_centavos >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_pago");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.OrdenId).HasColumnName("orden_id").IsRequired();
        builder.Property(x => x.EstadoPago).HasColumnName("estado_pago").HasMaxLength(24).IsRequired();
        builder.Property(x => x.MetodoPago).HasColumnName("metodo_pago").HasMaxLength(24);
        builder.Property(x => x.MontoCentavos).HasColumnName("monto_centavos").IsRequired();
        builder.Property(x => x.PagadoEn).HasColumnName("pagado_en").HasColumnType("timestamptz");
        builder.Property(x => x.CondonadoEn).HasColumnName("condonado_en").HasColumnType("timestamptz");
        builder.Property(x => x.MotivoCondonacion).HasColumnName("motivo_condonacion").HasColumnType("text");
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.Orden)
            .WithOne(o => o.Pago)
            .HasForeignKey<Pago>(x => x.OrdenId)
            .HasConstraintName("fk_pago_orden")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrdenId).HasDatabaseName("uq_pago_orden").IsUnique();
    }
}
