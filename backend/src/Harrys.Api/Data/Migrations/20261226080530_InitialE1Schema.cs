using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Harrys.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialE1Schema : Migration
    {
        private static readonly string[] IdempotencyColumns = ["usuario_id", "endpoint", "clave_uuid"];
        private static readonly string[] EmailOutboxPendientesColumns = ["prioridad", "proximo_intento_en", "creado_en"];
        private static readonly string[] MovInvProductoFechaColumns = ["producto_id", "creado_en"];
        private static readonly string[] OrdenClienteEstadoColumns = ["cliente_id", "estado_orden"];
        private static readonly string[] OrdenFechaEstadoColumns = ["fecha_entrega", "estado_orden"];
        private static readonly string[] ProductoInsumoColumns = ["producto_id", "insumo_id"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categoria",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    orden_visual = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_categoria", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "configuracion_sistema",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    datos_bancarios_json = table.Column<string>(type: "jsonb", nullable: false),
                    punto_fijo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    corte_minutos_default = table.Column<int>(type: "integer", nullable: false, defaultValue: 10),
                    limite_cancelacion_min = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                    gracia_cancelacion_min = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)5),
                    expiracion_ventana_min = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)15),
                    expiracion_horas = table.Column<decimal>(type: "numeric(3,1)", nullable: false, defaultValue: 1.0m),
                    depuracion_cuentas_horas = table.Column<int>(type: "integer", nullable: false, defaultValue: 24),
                    excepcion_viernes_activa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    max_unidades_por_producto_app = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)5),
                    max_ordenes_activas_cliente = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)2),
                    max_canjes_activos_cliente = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    max_dias_reprogramacion = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)5),
                    limite_strikes = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)3),
                    meta_rehabilitacion_strikes = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)3),
                    fiado_activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    limite_fiado_general_centavos = table.Column<long>(type: "bigint", nullable: false),
                    depuracion_correos_dias = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                    tasa_pesos_por_punto = table.Column<decimal>(type: "numeric(10,2)", nullable: false, defaultValue: 10.00m),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_configuracion_sistema", x => x.id);
                    table.CheckConstraint("ck_config_cancelacion", "limite_cancelacion_min >= 0");
                    table.CheckConstraint("ck_config_corte", "corte_minutos_default >= 0");
                    table.CheckConstraint("ck_config_depuracion_correos", "depuracion_correos_dias >= 1");
                    table.CheckConstraint("ck_config_depuracion_cuentas", "depuracion_cuentas_horas BETWEEN 24 AND 48");
                    table.CheckConstraint("ck_config_expiracion", "expiracion_horas BETWEEN 1.0 AND 2.0");
                    table.CheckConstraint("ck_config_expiracion_ventana", "expiracion_ventana_min BETWEEN 5 AND 120");
                    table.CheckConstraint("ck_config_gracia", "gracia_cancelacion_min >= 0");
                    table.CheckConstraint("ck_config_limite_fiado", "limite_fiado_general_centavos >= 0");
                    table.CheckConstraint("ck_config_limite_strikes", "limite_strikes >= 1");
                    table.CheckConstraint("ck_config_max_canjes", "max_canjes_activos_cliente >= 1");
                    table.CheckConstraint("ck_config_max_dias_reprog", "max_dias_reprogramacion >= 1");
                    table.CheckConstraint("ck_config_max_ordenes", "max_ordenes_activas_cliente >= 1");
                    table.CheckConstraint("ck_config_max_unidades_app", "max_unidades_por_producto_app >= 1");
                    table.CheckConstraint("ck_config_meta_rehab", "meta_rehabilitacion_strikes >= 1");
                    table.CheckConstraint("ck_config_singleton", "id = 1");
                    table.CheckConstraint("ck_config_tasa_puntos", "tasa_pesos_por_punto > 0");
                });

            migrationBuilder.CreateTable(
                name: "email_proveedor_uso",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    proveedor = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    fecha_dia = table.Column<DateOnly>(type: "date", nullable: false),
                    enviados_dia = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    mes_anio = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    enviados_mes = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    cuota_agotada_hasta = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_email_proveedor_uso", x => x.id);
                    table.CheckConstraint("ck_email_prov_contadores", "enviados_dia >= 0 AND enviados_mes >= 0");
                });

            migrationBuilder.CreateTable(
                name: "entrada_surtido",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    tipo = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    costo_total_centavos = table.Column<long>(type: "bigint", nullable: false),
                    proveedor_nota = table.Column<string>(type: "text", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entrada_surtido", x => x.id);
                    table.CheckConstraint("ck_entrada_surtido_costo", "costo_total_centavos >= 0");
                    table.CheckConstraint("ck_entrada_surtido_tipo", "tipo IN ('PAQUETE', 'MIX')");
                });

            migrationBuilder.CreateTable(
                name: "horario_dia",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    dia_semana = table.Column<short>(type: "smallint", nullable: false),
                    hora_apertura = table.Column<TimeOnly>(type: "time", nullable: false),
                    hora_cierre = table.Column<TimeOnly>(type: "time", nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_horario_dia", x => x.id);
                    table.CheckConstraint("ck_horario_dia_rango", "hora_cierre > hora_apertura");
                    table.CheckConstraint("ck_horario_dia_semana", "dia_semana BETWEEN 1 AND 5");
                });

            migrationBuilder.CreateTable(
                name: "insumo",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    unidad_medida = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    es_consumible_menor = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    costo_promedio_ponderado = table.Column<decimal>(type: "numeric(10,2)", nullable: false, defaultValue: 0.00m),
                    stock_fisico = table.Column<decimal>(type: "numeric(12,3)", nullable: false, defaultValue: 0m),
                    umbral_stock_bajo = table.Column<decimal>(type: "numeric(12,3)", nullable: false, defaultValue: 0m),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_insumo", x => x.id);
                    table.CheckConstraint("ck_insumo_stock", "stock_fisico >= 0 AND umbral_stock_bajo >= 0");
                });

            migrationBuilder.CreateTable(
                name: "usuario",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    rol = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario", x => x.id);
                    table.CheckConstraint("ck_usuario_rol", "rol IN ('CLIENTE', 'ADMIN')");
                });

            migrationBuilder.CreateTable(
                name: "producto",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    categoria_id = table.Column<long>(type: "bigint", nullable: false),
                    nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descripcion = table.Column<string>(type: "text", nullable: true),
                    imagen_url = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    precio_regular_centavos = table.Column<long>(type: "bigint", nullable: false),
                    costo_promedio_ponderado = table.Column<decimal>(type: "numeric(10,2)", nullable: false, defaultValue: 0.00m),
                    stock_fisico = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    stock_reservado = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    stock_remate = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    stock_remate_reservado = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    umbral_stock_bajo = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    es_del_dia = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    permite_pedidos_demanda = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    tope_pedidos_diario = table.Column<int>(type: "integer", nullable: true),
                    genera_puntos = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_producto", x => x.id);
                    table.CheckConstraint("ck_producto_precio", "precio_regular_centavos >= 0");
                    table.CheckConstraint("ck_producto_stock", "stock_fisico >= 0 AND stock_reservado >= 0 AND stock_reservado <= stock_fisico AND stock_remate >= 0 AND stock_remate_reservado >= 0 AND stock_remate_reservado <= stock_remate");
                    table.CheckConstraint("ck_producto_tope_demanda", "tope_pedidos_diario IS NULL OR tope_pedidos_diario > 0");
                    table.ForeignKey(
                        name: "fk_producto_categoria",
                        column: x => x.categoria_id,
                        principalTable: "categoria",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ventana_entrega",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    horario_dia_id = table.Column<long>(type: "bigint", nullable: false),
                    nombre = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    hora_inicio = table.Column<TimeOnly>(type: "time", nullable: false),
                    hora_fin = table.Column<TimeOnly>(type: "time", nullable: false),
                    corte_minutos = table.Column<int>(type: "integer", nullable: false),
                    cupo_maximo = table.Column<int>(type: "integer", nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ventana_entrega", x => x.id);
                    table.CheckConstraint("ck_ventana_corte", "corte_minutos >= 0");
                    table.CheckConstraint("ck_ventana_cupo", "cupo_maximo IS NULL OR cupo_maximo > 0");
                    table.CheckConstraint("ck_ventana_rango", "hora_fin > hora_inicio");
                    table.ForeignKey(
                        name: "fk_ventana_horario",
                        column: x => x.horario_dia_id,
                        principalTable: "horario_dia",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "aviso_in_app",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: true),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    titulo = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    mensaje = table.Column<string>(type: "text", nullable: false),
                    es_global = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    inicia_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_aviso_in_app", x => x.id);
                    table.ForeignKey(
                        name: "fk_aviso_in_app_usuario",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "clave_idempotencia",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    endpoint = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    clave_uuid = table.Column<Guid>(type: "uuid", nullable: false),
                    request_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    status_code = table.Column<short>(type: "smallint", nullable: false),
                    response_json = table.Column<string>(type: "jsonb", nullable: false),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_clave_idempotencia", x => x.id);
                    table.ForeignKey(
                        name: "fk_clave_idempotencia_usuario",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cliente",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    nombre_completo = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    identificador_escolar = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cliente", x => x.id);
                    table.ForeignKey(
                        name: "fk_cliente_usuario",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cuenta_acceso",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    username = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    email = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    telefono = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    password_hash = table.Column<string>(type: "text", nullable: false),
                    correo_verificado = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    verificacion_expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    debe_cambiar_password = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    aviso_privacidad_aceptado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuenta_acceso", x => x.id);
                    table.ForeignKey(
                        name: "fk_cuenta_acceso_usuario",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "email_outbox",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: true),
                    email_proveedor_uso_id = table.Column<long>(type: "bigint", nullable: true),
                    destinatario_email = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    asunto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cuerpo_texto = table.Column<string>(type: "text", nullable: true),
                    prioridad = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    estado = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    intentos = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    proximo_intento_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    enviado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    ultimo_error = table.Column<string>(type: "text", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_email_outbox", x => x.id);
                    table.CheckConstraint("ck_email_outbox_estado", "estado IN ('PENDIENTE', 'ENVIADO', 'FALLIDO', 'EXPIRADO')");
                    table.CheckConstraint("ck_email_outbox_intentos", "intentos >= 0");
                    table.CheckConstraint("ck_email_outbox_prioridad", "prioridad IN ('P1', 'P2')");
                    table.ForeignKey(
                        name: "fk_email_outbox_proveedor",
                        column: x => x.email_proveedor_uso_id,
                        principalTable: "email_proveedor_uso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_email_outbox_usuario",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "registro_auditoria",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: true),
                    actor_sistema = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    accion = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    entidad = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    entidad_id = table.Column<long>(type: "bigint", nullable: true),
                    motivo = table.Column<string>(type: "text", nullable: false),
                    snapshot_json = table.Column<string>(type: "jsonb", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registro_auditoria", x => x.id);
                    table.ForeignKey(
                        name: "fk_registro_auditoria_usuario",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "producto_insumo",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    insumo_id = table.Column<long>(type: "bigint", nullable: false),
                    cantidad_por_unidad = table.Column<decimal>(type: "numeric(10,3)", nullable: true),
                    rendimiento_estimado = table.Column<decimal>(type: "numeric(10,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_producto_insumo", x => x.id);
                    table.CheckConstraint("ck_producto_insumo_modo", "(cantidad_por_unidad IS NOT NULL AND cantidad_por_unidad > 0 AND rendimiento_estimado IS NULL) OR (rendimiento_estimado IS NOT NULL AND rendimiento_estimado > 0 AND cantidad_por_unidad IS NULL)");
                    table.ForeignKey(
                        name: "fk_producto_insumo_insumo",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_producto_insumo_producto",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "orden",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cliente_id = table.Column<long>(type: "bigint", nullable: true),
                    orden_origen_id = table.Column<long>(type: "bigint", nullable: true),
                    ventana_entrega_id = table.Column<long>(type: "bigint", nullable: true),
                    ventana_original_id = table.Column<long>(type: "bigint", nullable: true),
                    codigo_corto = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    modalidad = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado_orden = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    fecha_entrega = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_original = table.Column<DateOnly>(type: "date", nullable: true),
                    reprogramada = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    reasignada = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    revertida = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    gracia_hasta = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    total_centavos = table.Column<long>(type: "bigint", nullable: false),
                    motivo_cierre = table.Column<string>(type: "text", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orden", x => x.id);
                    table.CheckConstraint("ck_orden_estado", "estado_orden IN ('CONFIRMADA', 'ENTREGADA', 'CANCELADA_CLIENTE', 'CANCELADA_ADMIN', 'REEMPLAZADA', 'EXPIRADA', 'ANULADA')");
                    table.CheckConstraint("ck_orden_modalidad", "modalidad IN ('VENTA_DIRECTA', 'COMPRA', 'APARTADO', 'PEDIDO')");
                    table.CheckConstraint("ck_orden_total", "total_centavos >= 0");
                    table.ForeignKey(
                        name: "fk_orden_cliente",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_orden_origen",
                        column: x => x.orden_origen_id,
                        principalTable: "orden",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_orden_ventana_entrega",
                        column: x => x.ventana_entrega_id,
                        principalTable: "ventana_entrega",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_orden_ventana_original",
                        column: x => x.ventana_original_id,
                        principalTable: "ventana_entrega",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "solicitud_arco",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cliente_id = table.Column<long>(type: "bigint", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: true),
                    atendida_por_admin_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_solicitud_arco", x => x.id);
                    table.CheckConstraint("ck_solicitud_arco_estado", "estado IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')");
                    table.CheckConstraint("ck_solicitud_arco_tipo", "tipo IN ('ACCESO', 'RECTIFICACION', 'CANCELACION', 'OPOSICION')");
                    table.ForeignKey(
                        name: "fk_solicitud_arco_cliente",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "codigo_verificacion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cuenta_acceso_id = table.Column<long>(type: "bigint", nullable: false),
                    proposito = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    nuevo_email = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    codigo_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    intentos_fallidos = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    usado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_codigo_verificacion", x => x.id);
                    table.CheckConstraint("ck_codigo_verif_cambio_correo", "(proposito = 'CAMBIO_CORREO' AND nuevo_email IS NOT NULL) OR (proposito <> 'CAMBIO_CORREO' AND nuevo_email IS NULL)");
                    table.CheckConstraint("ck_codigo_verif_intentos", "intentos_fallidos >= 0");
                    table.CheckConstraint("ck_codigo_verif_proposito", "proposito IN ('REGISTRO_OTP', 'DISPOSITIVO_2FA', 'RECUPERAR_PASSWORD', 'ADMIN_BOOTSTRAP', 'CAMBIO_CORREO')");
                    table.ForeignKey(
                        name: "fk_codigo_verif_cuenta",
                        column: x => x.cuenta_acceso_id,
                        principalTable: "cuenta_acceso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "credencial_totp",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cuenta_acceso_id = table.Column<long>(type: "bigint", nullable: false),
                    totp_secreto_cifrado = table.Column<string>(type: "text", nullable: false),
                    totp_activo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    totp_ultimo_paso = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    activado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_credencial_totp", x => x.id);
                    table.ForeignKey(
                        name: "fk_credencial_totp_cuenta",
                        column: x => x.cuenta_acceso_id,
                        principalTable: "cuenta_acceso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "dispositivo_verificado",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cuenta_acceso_id = table.Column<long>(type: "bigint", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    nombre_descriptivo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    ultimo_uso_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()"),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    revocado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_dispositivo_verificado", x => x.id);
                    table.ForeignKey(
                        name: "fk_dispositivo_verif_cuenta",
                        column: x => x.cuenta_acceso_id,
                        principalTable: "cuenta_acceso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "evento_seguridad",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cuenta_acceso_id = table.Column<long>(type: "bigint", nullable: true),
                    identificador_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ip_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evento_seguridad", x => x.id);
                    table.ForeignKey(
                        name: "fk_evento_seguridad_cuenta",
                        column: x => x.cuenta_acceso_id,
                        principalTable: "cuenta_acceso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "sesion_2fa",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cuenta_acceso_id = table.Column<long>(type: "bigint", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    intentos_fallidos = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    consumido_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sesion_2fa", x => x.id);
                    table.CheckConstraint("ck_sesion_2fa_intentos", "intentos_fallidos >= 0");
                    table.ForeignKey(
                        name: "fk_sesion_2fa_cuenta",
                        column: x => x.cuenta_acceso_id,
                        principalTable: "cuenta_acceso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sesion_usuario",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cuenta_acceso_id = table.Column<long>(type: "bigint", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    revocado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sesion_usuario", x => x.id);
                    table.ForeignKey(
                        name: "fk_sesion_usuario_cuenta",
                        column: x => x.cuenta_acceso_id,
                        principalTable: "cuenta_acceso",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "orden_linea",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    orden_id = table.Column<long>(type: "bigint", nullable: false),
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    producto_entregado_id = table.Column<long>(type: "bigint", nullable: true),
                    remate_config_id = table.Column<long>(type: "bigint", nullable: true),
                    cantidad = table.Column<int>(type: "integer", nullable: false),
                    es_remate = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    bajo_demanda = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    promocion_aplicada = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    precio_unitario_congelado = table.Column<long>(type: "bigint", nullable: false),
                    cogs_unitario_congelado = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    genera_puntos_congelado = table.Column<bool>(type: "boolean", nullable: false),
                    tasa_puntos_congelada = table.Column<decimal>(type: "numeric(10,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_orden_linea", x => x.id);
                    table.CheckConstraint("ck_orden_linea_cantidad", "cantidad > 0");
                    table.CheckConstraint("ck_orden_linea_precio", "precio_unitario_congelado >= 0");
                    table.ForeignKey(
                        name: "fk_orden_linea_orden",
                        column: x => x.orden_id,
                        principalTable: "orden",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_orden_linea_producto",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_orden_linea_producto_entregado",
                        column: x => x.producto_entregado_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pago",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    orden_id = table.Column<long>(type: "bigint", nullable: false),
                    estado_pago = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    metodo_pago = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: true),
                    monto_centavos = table.Column<long>(type: "bigint", nullable: false),
                    pagado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    condonado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    motivo_condonacion = table.Column<string>(type: "text", nullable: true),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pago", x => x.id);
                    table.CheckConstraint("ck_pago_estado", "estado_pago IN ('PENDIENTE', 'PAGADO', 'FIADO', 'CONDONADO_INCOBRABLE', 'REVERTIDO')");
                    table.CheckConstraint("ck_pago_metodo", "metodo_pago IS NULL OR metodo_pago IN ('EFECTIVO', 'TARJETA_TERMINAL', 'TRANSFERENCIA')");
                    table.CheckConstraint("ck_pago_monto", "monto_centavos >= 0");
                    table.ForeignKey(
                        name: "fk_pago_orden",
                        column: x => x.orden_id,
                        principalTable: "orden",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "codigo_recuperacion_totp",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    credencial_totp_id = table.Column<long>(type: "bigint", nullable: false),
                    codigo_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    usado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_codigo_recuperacion_totp", x => x.id);
                    table.ForeignKey(
                        name: "fk_codigo_recup_totp_credencial",
                        column: x => x.credencial_totp_id,
                        principalTable: "credencial_totp",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "movimiento_inventario",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    producto_id = table.Column<long>(type: "bigint", nullable: true),
                    insumo_id = table.Column<long>(type: "bigint", nullable: true),
                    orden_linea_id = table.Column<long>(type: "bigint", nullable: true),
                    canje_id = table.Column<long>(type: "bigint", nullable: true),
                    entrada_surtido_id = table.Column<long>(type: "bigint", nullable: true),
                    tipo = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    sub_stock = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    cantidad_delta = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    costo_unitario = table.Column<decimal>(type: "numeric(10,2)", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: true),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false, defaultValueSql: "NOW()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_movimiento_inventario", x => x.id);
                    table.CheckConstraint("ck_mov_inv_producto_xor_insumo", "(producto_id IS NOT NULL AND insumo_id IS NULL) OR (producto_id IS NULL AND insumo_id IS NOT NULL)");
                    table.CheckConstraint("ck_mov_inv_sub_stock", "sub_stock IN ('REGULAR', 'REMATE', 'INSUMO')");
                    table.CheckConstraint("ck_mov_inv_tipo", "tipo IN ('ENTRADA_PAQUETE', 'ENTRADA_MIX', 'PREPARACION_DIA', 'RESERVA', 'LIBERACION', 'VENTA', 'CANJE', 'BAJA_MERMA', 'BAJA_AUTOCONSUMO', 'AJUSTE_FISICO', 'DEVOLUCION')");
                    table.ForeignKey(
                        name: "fk_mov_inv_entrada_surtido",
                        column: x => x.entrada_surtido_id,
                        principalTable: "entrada_surtido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mov_inv_insumo",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mov_inv_orden_linea_adp",
                        column: x => x.orden_linea_id,
                        principalTable: "orden_linea",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mov_inv_producto",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_aviso_in_app_usuario_id",
                table: "aviso_in_app",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "uq_categoria_nombre",
                table: "categoria",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_clave_idempotencia",
                table: "clave_idempotencia",
                columns: IdempotencyColumns,
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_cliente_usuario",
                table: "cliente",
                column: "usuario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_codigo_recuperacion_totp_credencial_totp_id",
                table: "codigo_recuperacion_totp",
                column: "credencial_totp_id");

            migrationBuilder.CreateIndex(
                name: "IX_codigo_verificacion_cuenta_acceso_id",
                table: "codigo_verificacion",
                column: "cuenta_acceso_id");

            migrationBuilder.CreateIndex(
                name: "uq_credencial_totp_cuenta",
                table: "credencial_totp",
                column: "cuenta_acceso_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_cuenta_acceso_email",
                table: "cuenta_acceso",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_cuenta_acceso_telefono",
                table: "cuenta_acceso",
                column: "telefono",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_cuenta_acceso_username",
                table: "cuenta_acceso",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_cuenta_acceso_usuario",
                table: "cuenta_acceso",
                column: "usuario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dispositivo_verificado_cuenta_acceso_id",
                table: "dispositivo_verificado",
                column: "cuenta_acceso_id");

            migrationBuilder.CreateIndex(
                name: "uq_dispositivo_verif_token",
                table: "dispositivo_verificado",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_email_proveedor_uso_id",
                table: "email_outbox",
                column: "email_proveedor_uso_id");

            migrationBuilder.CreateIndex(
                name: "ix_email_outbox_pendientes",
                table: "email_outbox",
                columns: EmailOutboxPendientesColumns,
                filter: "estado = 'PENDIENTE'");

            migrationBuilder.CreateIndex(
                name: "IX_email_outbox_usuario_id",
                table: "email_outbox",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "uq_email_proveedor_uso",
                table: "email_proveedor_uso",
                column: "proveedor",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_evento_seguridad_cuenta_acceso_id",
                table: "evento_seguridad",
                column: "cuenta_acceso_id");

            migrationBuilder.CreateIndex(
                name: "ix_evento_seguridad_fecha",
                table: "evento_seguridad",
                column: "creado_en");

            migrationBuilder.CreateIndex(
                name: "uq_horario_dia_semana",
                table: "horario_dia",
                column: "dia_semana",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "uq_insumo_nombre",
                table: "insumo",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mov_inv_producto_fecha",
                table: "movimiento_inventario",
                columns: MovInvProductoFechaColumns,
                filter: "producto_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_inventario_entrada_surtido_id",
                table: "movimiento_inventario",
                column: "entrada_surtido_id");

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_inventario_insumo_id",
                table: "movimiento_inventario",
                column: "insumo_id");

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_inventario_orden_linea_id",
                table: "movimiento_inventario",
                column: "orden_linea_id");

            migrationBuilder.CreateIndex(
                name: "ix_orden_cliente_estado",
                table: "orden",
                columns: OrdenClienteEstadoColumns);

            migrationBuilder.CreateIndex(
                name: "ix_orden_fecha_estado",
                table: "orden",
                columns: OrdenFechaEstadoColumns);

            migrationBuilder.CreateIndex(
                name: "IX_orden_ventana_entrega_id",
                table: "orden",
                column: "ventana_entrega_id");

            migrationBuilder.CreateIndex(
                name: "IX_orden_ventana_original_id",
                table: "orden",
                column: "ventana_original_id");

            migrationBuilder.CreateIndex(
                name: "uq_orden_codigo_corto",
                table: "orden",
                column: "codigo_corto",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_orden_origen",
                table: "orden",
                column: "orden_origen_id",
                unique: true,
                filter: "orden_origen_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_orden_linea_orden_id",
                table: "orden_linea",
                column: "orden_id");

            migrationBuilder.CreateIndex(
                name: "IX_orden_linea_producto_entregado_id",
                table: "orden_linea",
                column: "producto_entregado_id");

            migrationBuilder.CreateIndex(
                name: "IX_orden_linea_producto_id",
                table: "orden_linea",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "uq_pago_orden",
                table: "pago",
                column: "orden_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_producto_categoria_id",
                table: "producto",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "uq_producto_nombre",
                table: "producto",
                column: "nombre",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_producto_insumo_insumo_id",
                table: "producto_insumo",
                column: "insumo_id");

            migrationBuilder.CreateIndex(
                name: "uq_producto_insumo",
                table: "producto_insumo",
                columns: ProductoInsumoColumns,
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_registro_auditoria_usuario_id",
                table: "registro_auditoria",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_sesion_2fa_cuenta_acceso_id",
                table: "sesion_2fa",
                column: "cuenta_acceso_id");

            migrationBuilder.CreateIndex(
                name: "uq_sesion_2fa_token",
                table: "sesion_2fa",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_sesion_usuario_cuenta_acceso_id",
                table: "sesion_usuario",
                column: "cuenta_acceso_id");

            migrationBuilder.CreateIndex(
                name: "uq_sesion_usuario_token",
                table: "sesion_usuario",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_solicitud_arco_cliente_id",
                table: "solicitud_arco",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "ux_usuario_admin_unico",
                table: "usuario",
                column: "rol",
                unique: true,
                filter: "rol = 'ADMIN'");

            migrationBuilder.CreateIndex(
                name: "IX_ventana_entrega_horario_dia_id",
                table: "ventana_entrega",
                column: "horario_dia_id");

            migrationBuilder.Sql(
                """
                DO $$
                BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'harrys_app') THEN
                        REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC;
                        GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO harrys_app;
                        GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO harrys_app;
                        REVOKE UPDATE, DELETE ON TABLE registro_auditoria, movimiento_inventario FROM harrys_app;
                        IF to_regclass('public."__EFMigrationsHistory"') IS NOT NULL THEN
                            REVOKE INSERT, UPDATE, DELETE ON TABLE "__EFMigrationsHistory" FROM harrys_app;
                        END IF;
                    ELSE
                        RAISE WARNING 'Rol harrys_app no existe; se omite hardening de privilegios.';
                    END IF;
                END
                $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "aviso_in_app");

            migrationBuilder.DropTable(
                name: "clave_idempotencia");

            migrationBuilder.DropTable(
                name: "codigo_recuperacion_totp");

            migrationBuilder.DropTable(
                name: "codigo_verificacion");

            migrationBuilder.DropTable(
                name: "configuracion_sistema");

            migrationBuilder.DropTable(
                name: "dispositivo_verificado");

            migrationBuilder.DropTable(
                name: "email_outbox");

            migrationBuilder.DropTable(
                name: "evento_seguridad");

            migrationBuilder.DropTable(
                name: "movimiento_inventario");

            migrationBuilder.DropTable(
                name: "pago");

            migrationBuilder.DropTable(
                name: "producto_insumo");

            migrationBuilder.DropTable(
                name: "registro_auditoria");

            migrationBuilder.DropTable(
                name: "sesion_2fa");

            migrationBuilder.DropTable(
                name: "sesion_usuario");

            migrationBuilder.DropTable(
                name: "solicitud_arco");

            migrationBuilder.DropTable(
                name: "credencial_totp");

            migrationBuilder.DropTable(
                name: "email_proveedor_uso");

            migrationBuilder.DropTable(
                name: "entrada_surtido");

            migrationBuilder.DropTable(
                name: "orden_linea");

            migrationBuilder.DropTable(
                name: "insumo");

            migrationBuilder.DropTable(
                name: "cuenta_acceso");

            migrationBuilder.DropTable(
                name: "orden");

            migrationBuilder.DropTable(
                name: "producto");

            migrationBuilder.DropTable(
                name: "cliente");

            migrationBuilder.DropTable(
                name: "ventana_entrega");

            migrationBuilder.DropTable(
                name: "categoria");

            migrationBuilder.DropTable(
                name: "usuario");

            migrationBuilder.DropTable(
                name: "horario_dia");
        }
    }
}
