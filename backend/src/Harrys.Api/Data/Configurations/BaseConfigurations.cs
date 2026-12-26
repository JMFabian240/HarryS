using Harrys.Api.Common.Idempotency;
using Harrys.Api.Modules.Auditoria.Entities;
using Harrys.Api.Modules.Auth.Entities;
using Harrys.Api.Modules.Configuracion.Entities;
using Harrys.Api.Modules.Notifications.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Harrys.Api.Data.Configurations;

internal sealed class ConfiguracionSistemaConfiguration : IEntityTypeConfiguration<ConfiguracionSistema>
{
    public void Configure(EntityTypeBuilder<ConfiguracionSistema> builder)
    {
        builder.ToTable("configuracion_sistema", t =>
        {
            t.HasCheckConstraint("ck_config_singleton", "id = 1");
            t.HasCheckConstraint("ck_config_corte", "corte_minutos_default >= 0");
            t.HasCheckConstraint("ck_config_cancelacion", "limite_cancelacion_min >= 0");
            t.HasCheckConstraint("ck_config_gracia", "gracia_cancelacion_min >= 0");
            t.HasCheckConstraint("ck_config_expiracion_ventana", "expiracion_ventana_min BETWEEN 5 AND 120");
            t.HasCheckConstraint("ck_config_expiracion", "expiracion_horas BETWEEN 1.0 AND 2.0");
            t.HasCheckConstraint("ck_config_depuracion_cuentas", "depuracion_cuentas_horas BETWEEN 24 AND 48");
            t.HasCheckConstraint("ck_config_max_unidades_app", "max_unidades_por_producto_app >= 1");
            t.HasCheckConstraint("ck_config_max_ordenes", "max_ordenes_activas_cliente >= 1");
            t.HasCheckConstraint("ck_config_max_canjes", "max_canjes_activos_cliente >= 1");
            t.HasCheckConstraint("ck_config_max_dias_reprog", "max_dias_reprogramacion >= 1");
            t.HasCheckConstraint("ck_config_limite_strikes", "limite_strikes >= 1");
            t.HasCheckConstraint("ck_config_meta_rehab", "meta_rehabilitacion_strikes >= 1");
            t.HasCheckConstraint("ck_config_limite_fiado", "limite_fiado_general_centavos >= 0");
            t.HasCheckConstraint("ck_config_depuracion_correos", "depuracion_correos_dias >= 1");
            t.HasCheckConstraint("ck_config_tasa_puntos", "tasa_pesos_por_punto > 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_configuracion_sistema");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.DatosBancariosJson).HasColumnName("datos_bancarios_json").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.PuntoFijo).HasColumnName("punto_fijo").HasMaxLength(200).IsRequired();
        builder.Property(x => x.CorteMinutosDefault).HasColumnName("corte_minutos_default").HasDefaultValue(10).IsRequired();
        builder.Property(x => x.LimiteCancelacionMin).HasColumnName("limite_cancelacion_min").HasDefaultValue(30).IsRequired();
        builder.Property(x => x.GraciaCancelacionMin).HasColumnName("gracia_cancelacion_min").HasDefaultValue((short)5).IsRequired();
        builder.Property(x => x.ExpiracionVentanaMin).HasColumnName("expiracion_ventana_min").HasDefaultValue((short)15).IsRequired();
        builder.Property(x => x.ExpiracionHoras).HasColumnName("expiracion_horas").HasColumnType("numeric(3,1)").HasDefaultValue(1.0m).IsRequired();
        builder.Property(x => x.DepuracionCuentasHoras).HasColumnName("depuracion_cuentas_horas").HasDefaultValue(24).IsRequired();
        builder.Property(x => x.ExcepcionViernesActiva).HasColumnName("excepcion_viernes_activa").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.MaxUnidadesPorProductoApp).HasColumnName("max_unidades_por_producto_app").HasDefaultValue((short)5).IsRequired();
        builder.Property(x => x.MaxOrdenesActivasCliente).HasColumnName("max_ordenes_activas_cliente").HasDefaultValue((short)2).IsRequired();
        builder.Property(x => x.MaxCanjesActivosCliente).HasColumnName("max_canjes_activos_cliente").HasDefaultValue((short)1).IsRequired();
        builder.Property(x => x.MaxDiasReprogramacion).HasColumnName("max_dias_reprogramacion").HasDefaultValue((short)5).IsRequired();
        builder.Property(x => x.LimiteStrikes).HasColumnName("limite_strikes").HasDefaultValue((short)3).IsRequired();
        builder.Property(x => x.MetaRehabilitacionStrikes).HasColumnName("meta_rehabilitacion_strikes").HasDefaultValue((short)3).IsRequired();
        builder.Property(x => x.FiadoActivo).HasColumnName("fiado_activo").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.LimiteFiadoGeneralCentavos).HasColumnName("limite_fiado_general_centavos").IsRequired();
        builder.Property(x => x.DepuracionCorreosDias).HasColumnName("depuracion_correos_dias").HasDefaultValue(30).IsRequired();
        builder.Property(x => x.TasaPesosPorPunto).HasColumnName("tasa_pesos_por_punto").HasColumnType("numeric(10,2)").HasDefaultValue(10.00m).IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
    }
}

internal sealed class RegistroAuditoriaConfiguration : IEntityTypeConfiguration<RegistroAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroAuditoria> builder)
    {
        builder.ToTable("registro_auditoria");
        builder.HasKey(x => x.Id).HasName("pk_registro_auditoria");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        builder.Property(x => x.ActorSistema).HasColumnName("actor_sistema").HasMaxLength(80);
        builder.Property(x => x.Accion).HasColumnName("accion").HasMaxLength(60).IsRequired();
        builder.Property(x => x.Entidad).HasColumnName("entidad").HasMaxLength(60).IsRequired();
        builder.Property(x => x.EntidadId).HasColumnName("entidad_id");
        builder.Property(x => x.Motivo).HasColumnName("motivo").HasColumnType("text").IsRequired();
        builder.Property(x => x.SnapshotJson).HasColumnName("snapshot_json").HasColumnType("jsonb");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .HasConstraintName("fk_registro_auditoria_usuario")
            .OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class ClaveIdempotenciaConfiguration : IEntityTypeConfiguration<ClaveIdempotencia>
{
    public void Configure(EntityTypeBuilder<ClaveIdempotencia> builder)
    {
        builder.ToTable("clave_idempotencia");
        builder.HasKey(x => x.Id).HasName("pk_clave_idempotencia");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(x => x.Endpoint).HasColumnName("endpoint").HasMaxLength(120).IsRequired();
        builder.Property(x => x.ClaveUuid).HasColumnName("clave_uuid").HasColumnType("uuid").IsRequired();
        builder.Property(x => x.RequestHash).HasColumnName("request_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.StatusCode).HasColumnName("status_code").IsRequired();
        builder.Property(x => x.ResponseJson).HasColumnName("response_json").HasColumnType("jsonb").IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .HasConstraintName("fk_clave_idempotencia_usuario")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.UsuarioId, x.Endpoint, x.ClaveUuid })
            .HasDatabaseName("uq_clave_idempotencia")
            .IsUnique();
    }
}

internal sealed class EmailProveedorUsoConfiguration : IEntityTypeConfiguration<EmailProveedorUso>
{
    public void Configure(EntityTypeBuilder<EmailProveedorUso> builder)
    {
        builder.ToTable("email_proveedor_uso", t =>
        {
            t.HasCheckConstraint("ck_email_prov_contadores", "enviados_dia >= 0 AND enviados_mes >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_email_proveedor_uso");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.Proveedor).HasColumnName("proveedor").HasMaxLength(40).IsRequired();
        builder.Property(x => x.FechaDia).HasColumnName("fecha_dia").HasColumnType("date").IsRequired();
        builder.Property(x => x.EnviadosDia).HasColumnName("enviados_dia").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.MesAnio).HasColumnName("mes_anio").HasMaxLength(7).IsRequired();
        builder.Property(x => x.EnviadosMes).HasColumnName("enviados_mes").HasDefaultValue(0).IsRequired();
        builder.Property(x => x.CuotaAgotadaHasta).HasColumnName("cuota_agotada_hasta").HasColumnType("timestamptz");
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasIndex(x => x.Proveedor).HasDatabaseName("uq_email_proveedor_uso").IsUnique();
    }
}

internal sealed class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutbox>
{
    public void Configure(EntityTypeBuilder<EmailOutbox> builder)
    {
        builder.ToTable("email_outbox", t =>
        {
            t.HasCheckConstraint("ck_email_outbox_prioridad", "prioridad IN ('P1', 'P2')");
            t.HasCheckConstraint("ck_email_outbox_estado", "estado IN ('PENDIENTE', 'ENVIADO', 'FALLIDO', 'EXPIRADO')");
            t.HasCheckConstraint("ck_email_outbox_intentos", "intentos >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_email_outbox");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        builder.Property(x => x.EmailProveedorUsoId).HasColumnName("email_proveedor_uso_id");
        builder.Property(x => x.DestinatarioEmail).HasColumnName("destinatario_email").HasMaxLength(160);
        builder.Property(x => x.Asunto).HasColumnName("asunto").HasMaxLength(200).IsRequired();
        builder.Property(x => x.CuerpoTexto).HasColumnName("cuerpo_texto").HasColumnType("text");
        builder.Property(x => x.Prioridad).HasColumnName("prioridad").HasMaxLength(4).IsRequired();
        builder.Property(x => x.Estado).HasColumnName("estado").HasMaxLength(16).IsRequired();
        builder.Property(x => x.Intentos).HasColumnName("intentos").HasDefaultValue((short)0).IsRequired();
        builder.Property(x => x.ProximoIntentoEn).HasColumnName("proximo_intento_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz");
        builder.Property(x => x.EnviadoEn).HasColumnName("enviado_en").HasColumnType("timestamptz");
        builder.Property(x => x.UltimoError).HasColumnName("ultimo_error").HasColumnType("text");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .HasConstraintName("fk_email_outbox_usuario")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ProveedorUso)
            .WithMany(p => p.Correos)
            .HasForeignKey(x => x.EmailProveedorUsoId)
            .HasConstraintName("fk_email_outbox_proveedor")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.Prioridad, x.ProximoIntentoEn, x.CreadoEn })
            .HasDatabaseName("ix_email_outbox_pendientes")
            .HasFilter("estado = 'PENDIENTE'");
    }
}

internal sealed class AvisoInAppConfiguration : IEntityTypeConfiguration<AvisoInApp>
{
    public void Configure(EntityTypeBuilder<AvisoInApp> builder)
    {
        builder.ToTable("aviso_in_app");
        builder.HasKey(x => x.Id).HasName("pk_aviso_in_app");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id");
        builder.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(30).IsRequired();
        builder.Property(x => x.Titulo).HasColumnName("titulo").HasMaxLength(140).IsRequired();
        builder.Property(x => x.Mensaje).HasColumnName("mensaje").HasColumnType("text").IsRequired();
        builder.Property(x => x.EsGlobal).HasColumnName("es_global").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.Activo).HasColumnName("activo").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.IniciaEn).HasColumnName("inicia_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne<Usuario>()
            .WithMany()
            .HasForeignKey(x => x.UsuarioId)
            .HasConstraintName("fk_aviso_in_app_usuario")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
