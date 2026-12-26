using Harrys.Api.Modules.Auth.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Harrys.Api.Data.Configurations;

internal sealed class UsuarioConfiguration : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> builder)
    {
        builder.ToTable("usuario", t =>
        {
            t.HasCheckConstraint("ck_usuario_rol", "rol IN ('CLIENTE', 'ADMIN')");
        });

        builder.HasKey(x => x.Id).HasName("pk_usuario");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.Rol).HasColumnName("rol").HasMaxLength(16).IsRequired();
        builder.Property(x => x.Activo).HasColumnName("activo").HasDefaultValue(true).IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasIndex(x => x.Rol)
            .HasDatabaseName("ux_usuario_admin_unico")
            .IsUnique()
            .HasFilter("rol = 'ADMIN'");
    }
}

internal sealed class CuentaAccesoConfiguration : IEntityTypeConfiguration<CuentaAcceso>
{
    public void Configure(EntityTypeBuilder<CuentaAcceso> builder)
    {
        builder.ToTable("cuenta_acceso");
        builder.HasKey(x => x.Id).HasName("pk_cuenta_acceso");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(x => x.Username).HasColumnName("username").HasMaxLength(40).IsRequired();
        builder.Property(x => x.Email).HasColumnName("email").HasMaxLength(160).IsRequired();
        builder.Property(x => x.Telefono).HasColumnName("telefono").HasMaxLength(20).IsRequired();
        builder.Property(x => x.PasswordHash).HasColumnName("password_hash").HasColumnType("text").IsRequired();
        builder.Property(x => x.CorreoVerificado).HasColumnName("correo_verificado").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.VerificacionExpiraEn).HasColumnName("verificacion_expira_en").HasColumnType("timestamptz");
        builder.Property(x => x.DebeCambiarPassword).HasColumnName("debe_cambiar_password").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.AvisoPrivacidadAceptadoEn).HasColumnName("aviso_privacidad_aceptado_en").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.Usuario)
            .WithOne(u => u.CuentaAcceso)
            .HasForeignKey<CuentaAcceso>(x => x.UsuarioId)
            .HasConstraintName("fk_cuenta_acceso_usuario")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.UsuarioId).HasDatabaseName("uq_cuenta_acceso_usuario").IsUnique();
        builder.HasIndex(x => x.Username).HasDatabaseName("uq_cuenta_acceso_username").IsUnique();
        builder.HasIndex(x => x.Email).HasDatabaseName("uq_cuenta_acceso_email").IsUnique();
        builder.HasIndex(x => x.Telefono).HasDatabaseName("uq_cuenta_acceso_telefono").IsUnique();
    }
}

internal sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        builder.ToTable("cliente");
        builder.HasKey(x => x.Id).HasName("pk_cliente");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.UsuarioId).HasColumnName("usuario_id").IsRequired();
        builder.Property(x => x.NombreCompleto).HasColumnName("nombre_completo").HasMaxLength(140).IsRequired();
        builder.Property(x => x.IdentificadorEscolar).HasColumnName("identificador_escolar").HasMaxLength(40);
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.Usuario)
            .WithOne(u => u.Cliente)
            .HasForeignKey<Cliente>(x => x.UsuarioId)
            .HasConstraintName("fk_cliente_usuario")
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.UsuarioId).HasDatabaseName("uq_cliente_usuario").IsUnique();
    }
}

internal sealed class CredencialTotpConfiguration : IEntityTypeConfiguration<CredencialTotp>
{
    public void Configure(EntityTypeBuilder<CredencialTotp> builder)
    {
        builder.ToTable("credencial_totp");
        builder.HasKey(x => x.Id).HasName("pk_credencial_totp");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaAccesoId).HasColumnName("cuenta_acceso_id").IsRequired();
        builder.Property(x => x.TotpSecretoCifrado).HasColumnName("totp_secreto_cifrado").HasColumnType("text").IsRequired();
        builder.Property(x => x.TotpActivo).HasColumnName("totp_activo").HasDefaultValue(false).IsRequired();
        builder.Property(x => x.TotpUltimoPaso).HasColumnName("totp_ultimo_paso").HasDefaultValue(0L).IsRequired();
        builder.Property(x => x.ActivadoEn).HasColumnName("activado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ActualizadoEn).HasColumnName("actualizado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CuentaAcceso)
            .WithOne(c => c.CredencialTotp)
            .HasForeignKey<CredencialTotp>(x => x.CuentaAccesoId)
            .HasConstraintName("fk_credencial_totp_cuenta")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.CuentaAccesoId).HasDatabaseName("uq_credencial_totp_cuenta").IsUnique();
    }
}

internal sealed class CodigoRecuperacionTotpConfiguration : IEntityTypeConfiguration<CodigoRecuperacionTotp>
{
    public void Configure(EntityTypeBuilder<CodigoRecuperacionTotp> builder)
    {
        builder.ToTable("codigo_recuperacion_totp");
        builder.HasKey(x => x.Id).HasName("pk_codigo_recuperacion_totp");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CredencialTotpId).HasColumnName("credencial_totp_id").IsRequired();
        builder.Property(x => x.CodigoHash).HasColumnName("codigo_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.UsadoEn).HasColumnName("usado_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CredencialTotp)
            .WithMany(c => c.CodigosRecuperacion)
            .HasForeignKey(x => x.CredencialTotpId)
            .HasConstraintName("fk_codigo_recup_totp_credencial")
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class CodigoVerificacionConfiguration : IEntityTypeConfiguration<CodigoVerificacion>
{
    public void Configure(EntityTypeBuilder<CodigoVerificacion> builder)
    {
        builder.ToTable("codigo_verificacion", t =>
        {
            t.HasCheckConstraint(
                "ck_codigo_verif_proposito",
                "proposito IN ('REGISTRO_OTP', 'DISPOSITIVO_2FA', 'RECUPERAR_PASSWORD', 'ADMIN_BOOTSTRAP', 'CAMBIO_CORREO')");
            t.HasCheckConstraint(
                "ck_codigo_verif_cambio_correo",
                "(proposito = 'CAMBIO_CORREO' AND nuevo_email IS NOT NULL) OR (proposito <> 'CAMBIO_CORREO' AND nuevo_email IS NULL)");
            t.HasCheckConstraint("ck_codigo_verif_intentos", "intentos_fallidos >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_codigo_verificacion");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaAccesoId).HasColumnName("cuenta_acceso_id").IsRequired();
        builder.Property(x => x.Proposito).HasColumnName("proposito").HasMaxLength(30).IsRequired();
        builder.Property(x => x.NuevoEmail).HasColumnName("nuevo_email").HasMaxLength(160);
        builder.Property(x => x.CodigoHash).HasColumnName("codigo_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.IntentosFallidos).HasColumnName("intentos_fallidos").HasDefaultValue((short)0).IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.UsadoEn).HasColumnName("usado_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CuentaAcceso)
            .WithMany(c => c.CodigosVerificacion)
            .HasForeignKey(x => x.CuentaAccesoId)
            .HasConstraintName("fk_codigo_verif_cuenta")
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class SesionUsuarioConfiguration : IEntityTypeConfiguration<SesionUsuario>
{
    public void Configure(EntityTypeBuilder<SesionUsuario> builder)
    {
        builder.ToTable("sesion_usuario");
        builder.HasKey(x => x.Id).HasName("pk_sesion_usuario");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaAccesoId).HasColumnName("cuenta_acceso_id").IsRequired();
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.RevocadoEn).HasColumnName("revocado_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CuentaAcceso)
            .WithMany(c => c.Sesiones)
            .HasForeignKey(x => x.CuentaAccesoId)
            .HasConstraintName("fk_sesion_usuario_cuenta")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TokenHash).HasDatabaseName("uq_sesion_usuario_token").IsUnique();
    }
}

internal sealed class Sesion2FaConfiguration : IEntityTypeConfiguration<Sesion2Fa>
{
    public void Configure(EntityTypeBuilder<Sesion2Fa> builder)
    {
        builder.ToTable("sesion_2fa", t =>
        {
            t.HasCheckConstraint("ck_sesion_2fa_intentos", "intentos_fallidos >= 0");
        });

        builder.HasKey(x => x.Id).HasName("pk_sesion_2fa");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaAccesoId).HasColumnName("cuenta_acceso_id").IsRequired();
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.IntentosFallidos).HasColumnName("intentos_fallidos").HasDefaultValue((short)0).IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.ConsumidoEn).HasColumnName("consumido_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CuentaAcceso)
            .WithMany(c => c.Sesiones2Fa)
            .HasForeignKey(x => x.CuentaAccesoId)
            .HasConstraintName("fk_sesion_2fa_cuenta")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TokenHash).HasDatabaseName("uq_sesion_2fa_token").IsUnique();
    }
}

internal sealed class DispositivoVerificadoConfiguration : IEntityTypeConfiguration<DispositivoVerificado>
{
    public void Configure(EntityTypeBuilder<DispositivoVerificado> builder)
    {
        builder.ToTable("dispositivo_verificado");
        builder.HasKey(x => x.Id).HasName("pk_dispositivo_verificado");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaAccesoId).HasColumnName("cuenta_acceso_id").IsRequired();
        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.NombreDescriptivo).HasColumnName("nombre_descriptivo").HasMaxLength(120).IsRequired();
        builder.Property(x => x.UltimoUsoEn).HasColumnName("ultimo_uso_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();
        builder.Property(x => x.ExpiraEn).HasColumnName("expira_en").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.RevocadoEn).HasColumnName("revocado_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CuentaAcceso)
            .WithMany(c => c.DispositivosVerificados)
            .HasForeignKey(x => x.CuentaAccesoId)
            .HasConstraintName("fk_dispositivo_verif_cuenta")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.TokenHash).HasDatabaseName("uq_dispositivo_verif_token").IsUnique();
    }
}

internal sealed class EventoSeguridadConfiguration : IEntityTypeConfiguration<EventoSeguridad>
{
    public void Configure(EntityTypeBuilder<EventoSeguridad> builder)
    {
        builder.ToTable("evento_seguridad");
        builder.HasKey(x => x.Id).HasName("pk_evento_seguridad");

        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.CuentaAccesoId).HasColumnName("cuenta_acceso_id");
        builder.Property(x => x.IdentificadorHash).HasColumnName("identificador_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(40).IsRequired();
        builder.Property(x => x.IpHash).HasColumnName("ip_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.CuentaAcceso)
            .WithMany()
            .HasForeignKey(x => x.CuentaAccesoId)
            .HasConstraintName("fk_evento_seguridad_cuenta")
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(x => x.CreadoEn).HasDatabaseName("ix_evento_seguridad_fecha");
    }
}

internal sealed class SolicitudArcoConfiguration : IEntityTypeConfiguration<SolicitudArco>
{
    public void Configure(EntityTypeBuilder<SolicitudArco> builder)
    {
        builder.ToTable("solicitud_arco", t =>
        {
            t.HasCheckConstraint(
                "ck_solicitud_arco_tipo",
                "tipo IN ('ACCESO', 'RECTIFICACION', 'CANCELACION', 'OPOSICION')");
            t.HasCheckConstraint(
                "ck_solicitud_arco_estado",
                "estado IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
        });

        builder.HasKey(x => x.Id).HasName("pk_solicitud_arco");
        builder.Property(x => x.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        builder.Property(x => x.ClienteId).HasColumnName("cliente_id").IsRequired();
        builder.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Estado).HasColumnName("estado").HasMaxLength(20).IsRequired();
        builder.Property(x => x.Motivo).HasColumnName("motivo").HasColumnType("text");
        builder.Property(x => x.AtendidaPorAdminEn).HasColumnName("atendida_por_admin_en").HasColumnType("timestamptz");
        builder.Property(x => x.CreadoEn).HasColumnName("creado_en").HasColumnType("timestamptz").HasDefaultValueSql("NOW()").IsRequired();

        builder.HasOne(x => x.Cliente)
            .WithMany(c => c.SolicitudesArco)
            .HasForeignKey(x => x.ClienteId)
            .HasConstraintName("fk_solicitud_arco_cliente")
            .OnDelete(DeleteBehavior.Restrict);
    }
}
