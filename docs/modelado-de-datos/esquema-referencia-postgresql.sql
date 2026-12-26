-- =============================================================================
-- Harry'S — Esquema SQL de Referencia (PostgreSQL 18)
-- Versión: 1.0 (alineada a harrys-er-v0.5.drawio, harrys-mr-v0.1.drawio y modelo-datos.md)
--
-- NOTA IMPORTANTE (Arquitectura):
--   La fuente única de verdad ejecutable en producción/desarrollo son las
--   migraciones de EF Core 10 (Npgsql). Este script es un artefacto de
--   referencia/consulta y validación temprana del esquema (40 tablas, 50 FKs,
--   restricciones CHECK, índices únicos parciales y endurecimiento de roles).
-- =============================================================================

BEGIN;

-- =============================================================================
-- 1. MÓDULO BASE: AUTH (11 tablas)
-- =============================================================================

CREATE TABLE usuario (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    rol             VARCHAR(16) NOT NULL,
    activo          BOOLEAN NOT NULL DEFAULT TRUE,
    creado_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actualizado_en  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_usuario PRIMARY KEY (id),
    CONSTRAINT ck_usuario_rol CHECK (rol IN ('CLIENTE', 'ADMIN'))
);

-- Garantiza estrictamente un único administrador en el sistema (RN-01 / PS)
CREATE UNIQUE INDEX ux_usuario_admin_unico
    ON usuario (rol)
    WHERE rol = 'ADMIN';

CREATE TABLE cuenta_acceso (
    id                              BIGINT GENERATED ALWAYS AS IDENTITY,
    usuario_id                      BIGINT NOT NULL,
    username                        VARCHAR(40) NOT NULL,
    email                           VARCHAR(160) NOT NULL,
    telefono                        VARCHAR(20) NOT NULL,
    password_hash                   TEXT NOT NULL,
    correo_verificado               BOOLEAN NOT NULL DEFAULT FALSE,
    verificacion_expira_en          TIMESTAMPTZ NULL,
    debe_cambiar_password           BOOLEAN NOT NULL DEFAULT FALSE,
    aviso_privacidad_aceptado_en    TIMESTAMPTZ NOT NULL,
    creado_en                       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actualizado_en                  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_cuenta_acceso PRIMARY KEY (id),
    CONSTRAINT fk_cuenta_acceso_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuario (id) ON DELETE CASCADE,
    CONSTRAINT uq_cuenta_acceso_usuario UNIQUE (usuario_id),
    CONSTRAINT uq_cuenta_acceso_username UNIQUE (username),
    CONSTRAINT uq_cuenta_acceso_email UNIQUE (email),
    CONSTRAINT uq_cuenta_acceso_telefono UNIQUE (telefono)
);

CREATE TABLE cliente (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    usuario_id              BIGINT NOT NULL,
    nombre_completo         VARCHAR(140) NOT NULL,
    identificador_escolar   VARCHAR(40) NULL,
    creado_en               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actualizado_en          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_cliente PRIMARY KEY (id),
    CONSTRAINT fk_cliente_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuario (id) ON DELETE RESTRICT,
    CONSTRAINT uq_cliente_usuario UNIQUE (usuario_id)
);

CREATE TABLE credencial_totp (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    cuenta_acceso_id        BIGINT NOT NULL,
    totp_secreto_cifrado    TEXT NOT NULL,
    totp_activo             BOOLEAN NOT NULL DEFAULT FALSE,
    totp_ultimo_paso        BIGINT NOT NULL DEFAULT 0,
    activado_en             TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actualizado_en          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_credencial_totp PRIMARY KEY (id),
    CONSTRAINT fk_credencial_totp_cuenta FOREIGN KEY (cuenta_acceso_id)
        REFERENCES cuenta_acceso (id) ON DELETE CASCADE,
    CONSTRAINT uq_credencial_totp_cuenta UNIQUE (cuenta_acceso_id)
);

CREATE TABLE codigo_recuperacion_totp (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    credencial_totp_id  BIGINT NOT NULL,
    codigo_hash         VARCHAR(128) NOT NULL,
    usado_en            TIMESTAMPTZ NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_codigo_recuperacion_totp PRIMARY KEY (id),
    CONSTRAINT fk_codigo_recup_totp_credencial FOREIGN KEY (credencial_totp_id)
        REFERENCES credencial_totp (id) ON DELETE CASCADE
);

CREATE TABLE codigo_verificacion (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    cuenta_acceso_id    BIGINT NOT NULL,
    proposito           VARCHAR(30) NOT NULL,
    nuevo_email         VARCHAR(160) NULL,
    codigo_hash         VARCHAR(128) NOT NULL,
    intentos_fallidos   SMALLINT NOT NULL DEFAULT 0,
    expira_en           TIMESTAMPTZ NOT NULL,
    usado_en            TIMESTAMPTZ NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_codigo_verificacion PRIMARY KEY (id),
    CONSTRAINT fk_codigo_verif_cuenta FOREIGN KEY (cuenta_acceso_id)
        REFERENCES cuenta_acceso (id) ON DELETE CASCADE,
    CONSTRAINT ck_codigo_verif_proposito CHECK (
        proposito IN ('REGISTRO_OTP', 'DISPOSITIVO_2FA', 'RECUPERAR_PASSWORD', 'ADMIN_BOOTSTRAP', 'CAMBIO_CORREO')
    ),
    CONSTRAINT ck_codigo_verif_cambio_correo CHECK (
        (proposito = 'CAMBIO_CORREO' AND nuevo_email IS NOT NULL)
        OR (proposito <> 'CAMBIO_CORREO' AND nuevo_email IS NULL)
    ),
    CONSTRAINT ck_codigo_verif_intentos CHECK (intentos_fallidos >= 0)
);

CREATE TABLE sesion_usuario (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    cuenta_acceso_id    BIGINT NOT NULL,
    token_hash          VARCHAR(128) NOT NULL,
    expira_en           TIMESTAMPTZ NOT NULL,
    revocado_en         TIMESTAMPTZ NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_sesion_usuario PRIMARY KEY (id),
    CONSTRAINT fk_sesion_usuario_cuenta FOREIGN KEY (cuenta_acceso_id)
        REFERENCES cuenta_acceso (id) ON DELETE CASCADE,
    CONSTRAINT uq_sesion_usuario_token UNIQUE (token_hash)
);

CREATE TABLE sesion_2fa (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    cuenta_acceso_id    BIGINT NOT NULL,
    token_hash          VARCHAR(128) NOT NULL,
    intentos_fallidos   SMALLINT NOT NULL DEFAULT 0,
    expira_en           TIMESTAMPTZ NOT NULL,
    consumido_en        TIMESTAMPTZ NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_sesion_2fa PRIMARY KEY (id),
    CONSTRAINT fk_sesion_2fa_cuenta FOREIGN KEY (cuenta_acceso_id)
        REFERENCES cuenta_acceso (id) ON DELETE CASCADE,
    CONSTRAINT uq_sesion_2fa_token UNIQUE (token_hash),
    CONSTRAINT ck_sesion_2fa_intentos CHECK (intentos_fallidos >= 0)
);

CREATE TABLE dispositivo_verificado (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    cuenta_acceso_id    BIGINT NOT NULL,
    token_hash          VARCHAR(128) NOT NULL,
    nombre_descriptivo  VARCHAR(120) NOT NULL,
    ultimo_uso_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expira_en           TIMESTAMPTZ NOT NULL,
    revocado_en         TIMESTAMPTZ NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_dispositivo_verificado PRIMARY KEY (id),
    CONSTRAINT fk_dispositivo_verif_cuenta FOREIGN KEY (cuenta_acceso_id)
        REFERENCES cuenta_acceso (id) ON DELETE CASCADE,
    CONSTRAINT uq_dispositivo_verif_token UNIQUE (token_hash)
);

CREATE TABLE evento_seguridad (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    cuenta_acceso_id    BIGINT NULL,
    identificador_hash  VARCHAR(128) NOT NULL,
    tipo                VARCHAR(40) NOT NULL,
    ip_hash             VARCHAR(128) NOT NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_evento_seguridad PRIMARY KEY (id),
    CONSTRAINT fk_evento_seguridad_cuenta FOREIGN KEY (cuenta_acceso_id)
        REFERENCES cuenta_acceso (id) ON DELETE SET NULL
);

CREATE TABLE solicitud_arco (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id              BIGINT NOT NULL,
    tipo                    VARCHAR(20) NOT NULL,
    estado                  VARCHAR(20) NOT NULL,
    motivo                  TEXT NULL,
    atendida_por_admin_en   TIMESTAMPTZ NULL,
    creado_en               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_solicitud_arco PRIMARY KEY (id),
    CONSTRAINT fk_solicitud_arco_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT ck_solicitud_arco_tipo CHECK (
        tipo IN ('ACCESO', 'RECTIFICACION', 'CANCELACION', 'OPOSICION')
    ),
    CONSTRAINT ck_solicitud_arco_estado CHECK (
        estado IN ('PENDIENTE', 'APROBADA', 'RECHAZADA')
    )
);

-- =============================================================================
-- 2. MÓDULOS BASE: CONFIGURACION, AUDITORIA, NOTIFICATIONS E IDEMPOTENCIA (6 tablas)
-- =============================================================================

CREATE TABLE configuracion_sistema (
    id                              BIGINT GENERATED ALWAYS AS IDENTITY,
    datos_bancarios_json            JSONB NOT NULL,
    punto_fijo                      VARCHAR(200) NOT NULL,
    corte_minutos_default           INTEGER NOT NULL DEFAULT 10,
    limite_cancelacion_min          INTEGER NOT NULL DEFAULT 30,
    gracia_cancelacion_min          SMALLINT NOT NULL DEFAULT 5,
    expiracion_ventana_min          SMALLINT NOT NULL DEFAULT 15,
    expiracion_horas                NUMERIC(3,1) NOT NULL DEFAULT 1.0,
    depuracion_cuentas_horas        INTEGER NOT NULL DEFAULT 24,
    excepcion_viernes_activa        BOOLEAN NOT NULL DEFAULT TRUE,
    max_unidades_por_producto_app   SMALLINT NOT NULL DEFAULT 5,
    max_ordenes_activas_cliente     SMALLINT NOT NULL DEFAULT 2,
    max_canjes_activos_cliente      SMALLINT NOT NULL DEFAULT 1,
    max_dias_reprogramacion         SMALLINT NOT NULL DEFAULT 5,
    limite_strikes                  SMALLINT NOT NULL DEFAULT 3,
    meta_rehabilitacion_strikes     SMALLINT NOT NULL DEFAULT 3,
    fiado_activo                    BOOLEAN NOT NULL DEFAULT TRUE,
    limite_fiado_general_centavos   BIGINT NOT NULL,
    depuracion_correos_dias         INTEGER NOT NULL DEFAULT 30,
    tasa_pesos_por_punto            NUMERIC(10,2) NOT NULL DEFAULT 10.00,
    actualizado_en                  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_configuracion_sistema PRIMARY KEY (id),
    CONSTRAINT ck_config_singleton CHECK (id = 1),
    CONSTRAINT ck_config_corte CHECK (corte_minutos_default >= 0),
    CONSTRAINT ck_config_cancelacion CHECK (limite_cancelacion_min >= 0),
    CONSTRAINT ck_config_gracia CHECK (gracia_cancelacion_min >= 0),
    CONSTRAINT ck_config_expiracion_ventana CHECK (expiracion_ventana_min BETWEEN 5 AND 120),
    CONSTRAINT ck_config_expiracion CHECK (expiracion_horas BETWEEN 1.0 AND 2.0),
    CONSTRAINT ck_config_depuracion_cuentas CHECK (depuracion_cuentas_horas BETWEEN 24 AND 48),
    CONSTRAINT ck_config_max_unidades_app CHECK (max_unidades_por_producto_app >= 1),
    CONSTRAINT ck_config_max_ordenes CHECK (max_ordenes_activas_cliente >= 1),
    CONSTRAINT ck_config_max_canjes CHECK (max_canjes_activos_cliente >= 1),
    CONSTRAINT ck_config_max_dias_reprog CHECK (max_dias_reprogramacion >= 1),
    CONSTRAINT ck_config_limite_strikes CHECK (limite_strikes >= 1),
    CONSTRAINT ck_config_meta_rehab CHECK (meta_rehabilitacion_strikes >= 1),
    CONSTRAINT ck_config_limite_fiado CHECK (limite_fiado_general_centavos >= 0),
    CONSTRAINT ck_config_depuracion_correos CHECK (depuracion_correos_dias >= 1),
    CONSTRAINT ck_config_tasa_puntos CHECK (tasa_pesos_por_punto > 0)
);

-- Bitácora inmutable de solo inserción (ver REVOKE UPDATE, DELETE al final)
CREATE TABLE registro_auditoria (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    usuario_id      BIGINT NULL,
    actor_sistema   VARCHAR(80) NULL,
    accion          VARCHAR(60) NOT NULL,
    entidad         VARCHAR(60) NOT NULL,
    entidad_id      BIGINT NULL,
    motivo          TEXT NOT NULL,
    snapshot_json   JSONB NULL,
    creado_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_registro_auditoria PRIMARY KEY (id),
    CONSTRAINT fk_registro_auditoria_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuario (id) ON DELETE RESTRICT
);

CREATE TABLE clave_idempotencia (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    usuario_id      BIGINT NOT NULL,
    endpoint        VARCHAR(120) NOT NULL,
    clave_uuid      UUID NOT NULL,
    request_hash    VARCHAR(128) NOT NULL,
    status_code     SMALLINT NOT NULL,
    response_json   JSONB NOT NULL,
    expira_en       TIMESTAMPTZ NOT NULL,
    creado_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_clave_idempotencia PRIMARY KEY (id),
    CONSTRAINT fk_clave_idempotencia_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuario (id) ON DELETE RESTRICT,
    CONSTRAINT uq_clave_idempotencia UNIQUE (usuario_id, endpoint, clave_uuid)
);

CREATE TABLE email_proveedor_uso (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    proveedor           VARCHAR(40) NOT NULL,
    fecha_dia           DATE NOT NULL,
    enviados_dia        INTEGER NOT NULL DEFAULT 0,
    mes_anio            VARCHAR(7) NOT NULL,
    enviados_mes        INTEGER NOT NULL DEFAULT 0,
    cuota_agotada_hasta TIMESTAMPTZ NULL,
    actualizado_en      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_email_proveedor_uso PRIMARY KEY (id),
    CONSTRAINT uq_email_proveedor_uso UNIQUE (proveedor),
    CONSTRAINT ck_email_prov_contadores CHECK (enviados_dia >= 0 AND enviados_mes >= 0)
);

CREATE TABLE email_outbox (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    usuario_id              BIGINT NULL,
    email_proveedor_uso_id  BIGINT NULL,
    destinatario_email      VARCHAR(160) NULL,
    asunto                  VARCHAR(200) NOT NULL,
    cuerpo_texto            TEXT NULL,
    prioridad               VARCHAR(4) NOT NULL,
    estado                  VARCHAR(16) NOT NULL,
    intentos                SMALLINT NOT NULL DEFAULT 0,
    proximo_intento_en      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expira_en               TIMESTAMPTZ NULL,
    enviado_en              TIMESTAMPTZ NULL,
    ultimo_error            TEXT NULL,
    creado_en               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_email_outbox PRIMARY KEY (id),
    CONSTRAINT fk_email_outbox_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuario (id) ON DELETE RESTRICT,
    CONSTRAINT fk_email_outbox_proveedor FOREIGN KEY (email_proveedor_uso_id)
        REFERENCES email_proveedor_uso (id) ON DELETE RESTRICT,
    CONSTRAINT ck_email_outbox_prioridad CHECK (prioridad IN ('P1', 'P2')),
    CONSTRAINT ck_email_outbox_estado CHECK (estado IN ('PENDIENTE', 'ENVIADO', 'FALLIDO', 'EXPIRADO')),
    CONSTRAINT ck_email_outbox_intentos CHECK (intentos >= 0)
);

CREATE TABLE aviso_in_app (
    id          BIGINT GENERATED ALWAYS AS IDENTITY,
    usuario_id  BIGINT NULL,
    tipo        VARCHAR(30) NOT NULL,
    titulo      VARCHAR(140) NOT NULL,
    mensaje     TEXT NOT NULL,
    es_global   BOOLEAN NOT NULL DEFAULT FALSE,
    activo      BOOLEAN NOT NULL DEFAULT TRUE,
    inicia_en   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    expira_en   TIMESTAMPTZ NULL,
    creado_en   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_aviso_in_app PRIMARY KEY (id),
    CONSTRAINT fk_aviso_in_app_usuario FOREIGN KEY (usuario_id)
        REFERENCES usuario (id) ON DELETE RESTRICT
);

-- =============================================================================
-- 3. DOMINIO 2: SCHEDULE (4 tablas)
-- =============================================================================

CREATE TABLE horario_dia (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    dia_semana      SMALLINT NOT NULL,
    hora_apertura   TIME NOT NULL,
    hora_cierre     TIME NOT NULL,
    activo          BOOLEAN NOT NULL DEFAULT TRUE,
    actualizado_en  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_horario_dia PRIMARY KEY (id),
    CONSTRAINT uq_horario_dia_semana UNIQUE (dia_semana),
    CONSTRAINT ck_horario_dia_semana CHECK (dia_semana BETWEEN 1 AND 5),
    CONSTRAINT ck_horario_dia_rango CHECK (hora_cierre > hora_apertura)
);

CREATE TABLE ventana_entrega (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    horario_dia_id  BIGINT NOT NULL,
    nombre          VARCHAR(60) NOT NULL,
    hora_inicio     TIME NOT NULL,
    hora_fin        TIME NOT NULL,
    corte_minutos   INTEGER NOT NULL,
    cupo_maximo     INTEGER NULL,
    activa          BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT pk_ventana_entrega PRIMARY KEY (id),
    CONSTRAINT fk_ventana_horario FOREIGN KEY (horario_dia_id)
        REFERENCES horario_dia (id) ON DELETE RESTRICT,
    CONSTRAINT ck_ventana_rango CHECK (hora_fin > hora_inicio),
    CONSTRAINT ck_ventana_corte CHECK (corte_minutos >= 0),
    CONSTRAINT ck_ventana_cupo CHECK (cupo_maximo IS NULL OR cupo_maximo > 0)
);

CREATE TABLE dia_inhabil (
    id          BIGINT GENERATED ALWAYS AS IDENTITY,
    fecha       DATE NOT NULL,
    motivo      TEXT NOT NULL,
    creado_en   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_dia_inhabil PRIMARY KEY (id),
    CONSTRAINT uq_dia_inhabil_fecha UNIQUE (fecha)
);

CREATE TABLE pausa_emergencia (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    fecha           DATE NOT NULL,
    activa          BOOLEAN NOT NULL DEFAULT TRUE,
    motivo          TEXT NOT NULL,
    iniciada_en     TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    finalizada_en   TIMESTAMPTZ NULL,
    CONSTRAINT pk_pausa_emergencia PRIMARY KEY (id)
);

-- =============================================================================
-- 4. DOMINIO 1: INVENTORY — CATÁLOGO E INSUMOS (7 tablas previas a movimientos)
-- =============================================================================

CREATE TABLE categoria (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    nombre          VARCHAR(80) NOT NULL,
    orden_visual    INTEGER NOT NULL DEFAULT 0,
    activo          BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT pk_categoria PRIMARY KEY (id),
    CONSTRAINT uq_categoria_nombre UNIQUE (nombre)
);

CREATE TABLE producto (
    id                          BIGINT GENERATED ALWAYS AS IDENTITY,
    categoria_id                BIGINT NOT NULL,
    nombre                      VARCHAR(120) NOT NULL,
    descripcion                 TEXT NULL,
    imagen_url                  VARCHAR(255) NULL,
    precio_regular_centavos     BIGINT NOT NULL,
    costo_promedio_ponderado    NUMERIC(10,2) NOT NULL DEFAULT 0.00,
    stock_fisico                INTEGER NOT NULL DEFAULT 0,
    stock_reservado             INTEGER NOT NULL DEFAULT 0,
    stock_remate                INTEGER NOT NULL DEFAULT 0,
    stock_remate_reservado      INTEGER NOT NULL DEFAULT 0,
    umbral_stock_bajo           INTEGER NOT NULL DEFAULT 0,
    es_del_dia                  BOOLEAN NOT NULL DEFAULT FALSE,
    permite_pedidos_demanda     BOOLEAN NOT NULL DEFAULT FALSE,
    tope_pedidos_diario         INTEGER NULL,
    genera_puntos               BOOLEAN NOT NULL DEFAULT TRUE,
    activo                      BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT pk_producto PRIMARY KEY (id),
    CONSTRAINT fk_producto_categoria FOREIGN KEY (categoria_id)
        REFERENCES categoria (id) ON DELETE RESTRICT,
    CONSTRAINT uq_producto_nombre UNIQUE (nombre),
    CONSTRAINT ck_producto_precio CHECK (precio_regular_centavos >= 0),
    CONSTRAINT ck_producto_stock CHECK (
        stock_fisico >= 0
        AND stock_reservado >= 0
        AND stock_reservado <= stock_fisico
        AND stock_remate >= 0
        AND stock_remate_reservado >= 0
        AND stock_remate_reservado <= stock_remate
    ),
    CONSTRAINT ck_producto_tope_demanda CHECK (
        tope_pedidos_diario IS NULL OR tope_pedidos_diario > 0
    )
);

CREATE TABLE remate_config (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    producto_id             BIGINT NOT NULL,
    precio_remate_centavos  BIGINT NOT NULL,
    promo_tipo              VARCHAR(24) NULL,
    promo_cantidad          INTEGER NULL,
    promo_precio_centavos   BIGINT NULL,
    activa                  BOOLEAN NOT NULL DEFAULT TRUE,
    creado_en               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_remate_config PRIMARY KEY (id),
    CONSTRAINT fk_remate_config_producto FOREIGN KEY (producto_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT ck_remate_precio CHECK (precio_remate_centavos >= 0),
    CONSTRAINT ck_remate_promo_tipo CHECK (
        promo_tipo IS NULL OR promo_tipo IN ('NX1', 'N_POR_PRECIO')
    ),
    CONSTRAINT ck_remate_promo_coherencia CHECK (
        (promo_tipo IS NULL AND promo_cantidad IS NULL AND promo_precio_centavos IS NULL)
        OR (promo_tipo = 'NX1' AND promo_cantidad >= 2 AND promo_precio_centavos IS NULL)
        OR (promo_tipo = 'N_POR_PRECIO' AND promo_cantidad >= 2 AND promo_precio_centavos >= 0)
    )
);

-- Máximo 1 configuración de remate activa por producto (RN-13)
CREATE UNIQUE INDEX ux_remate_activo_producto
    ON remate_config (producto_id)
    WHERE activa = TRUE;

CREATE TABLE cupo_demanda_dia (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    producto_id             BIGINT NOT NULL,
    fecha                   DATE NOT NULL,
    unidades_comprometidas  INTEGER NOT NULL DEFAULT 0,
    actualizado_en          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_cupo_demanda_dia PRIMARY KEY (id),
    CONSTRAINT fk_cupo_demanda_producto FOREIGN KEY (producto_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT uq_cupo_demanda_producto_fecha UNIQUE (producto_id, fecha),
    CONSTRAINT ck_cupo_demanda_uds CHECK (unidades_comprometidas >= 0)
);

CREATE TABLE insumo (
    id                          BIGINT GENERATED ALWAYS AS IDENTITY,
    nombre                      VARCHAR(120) NOT NULL,
    unidad_medida               VARCHAR(24) NOT NULL,
    es_consumible_menor         BOOLEAN NOT NULL DEFAULT FALSE,
    costo_promedio_ponderado    NUMERIC(10,2) NOT NULL DEFAULT 0.00,
    stock_fisico                NUMERIC(12,3) NOT NULL DEFAULT 0,
    umbral_stock_bajo           NUMERIC(12,3) NOT NULL DEFAULT 0,
    activo                      BOOLEAN NOT NULL DEFAULT TRUE,
    CONSTRAINT pk_insumo PRIMARY KEY (id),
    CONSTRAINT uq_insumo_nombre UNIQUE (nombre),
    CONSTRAINT ck_insumo_stock CHECK (stock_fisico >= 0 AND umbral_stock_bajo >= 0)
);

CREATE TABLE producto_insumo (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    producto_id             BIGINT NOT NULL,
    insumo_id               BIGINT NOT NULL,
    cantidad_por_unidad     NUMERIC(10,3) NULL,
    rendimiento_estimado    NUMERIC(10,2) NULL,
    CONSTRAINT pk_producto_insumo PRIMARY KEY (id),
    CONSTRAINT fk_producto_insumo_producto FOREIGN KEY (producto_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT fk_producto_insumo_insumo FOREIGN KEY (insumo_id)
        REFERENCES insumo (id) ON DELETE RESTRICT,
    CONSTRAINT uq_producto_insumo UNIQUE (producto_id, insumo_id),
    CONSTRAINT ck_producto_insumo_modo CHECK (
        (cantidad_por_unidad IS NOT NULL AND cantidad_por_unidad > 0 AND rendimiento_estimado IS NULL)
        OR (rendimiento_estimado IS NOT NULL AND rendimiento_estimado > 0 AND cantidad_por_unidad IS NULL)
    )
);

CREATE TABLE entrada_surtido (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    tipo                    VARCHAR(16) NOT NULL,
    costo_total_centavos    BIGINT NOT NULL,
    proveedor_nota          TEXT NULL,
    creado_en               TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_entrada_surtido PRIMARY KEY (id),
    CONSTRAINT ck_entrada_surtido_tipo CHECK (tipo IN ('PAQUETE', 'MIX')),
    CONSTRAINT ck_entrada_surtido_costo CHECK (costo_total_centavos >= 0)
);

-- =============================================================================
-- 5. DOMINIO 6: ORDERS + RECOMPENSA / CANJE (5 tablas)
-- =============================================================================

CREATE TABLE recompensa (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    producto_id     BIGINT NOT NULL,
    nombre          VARCHAR(120) NOT NULL,
    costo_puntos    INTEGER NOT NULL,
    activo          BOOLEAN NOT NULL DEFAULT TRUE,
    creado_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_recompensa PRIMARY KEY (id),
    CONSTRAINT fk_recompensa_producto FOREIGN KEY (producto_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT ck_recompensa_costo CHECK (costo_puntos > 0)
);

CREATE TABLE orden (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id          BIGINT NULL,
    orden_origen_id     BIGINT NULL,
    ventana_entrega_id  BIGINT NULL,
    ventana_original_id BIGINT NULL,
    codigo_corto        VARCHAR(6) NOT NULL,
    modalidad           VARCHAR(20) NOT NULL,
    estado_orden        VARCHAR(24) NOT NULL,
    fecha_entrega       DATE NOT NULL,
    fecha_original      DATE NULL,
    reprogramada        BOOLEAN NOT NULL DEFAULT FALSE,
    reasignada          BOOLEAN NOT NULL DEFAULT FALSE,
    revertida           BOOLEAN NOT NULL DEFAULT FALSE,
    gracia_hasta        TIMESTAMPTZ NULL,
    total_centavos      BIGINT NOT NULL,
    motivo_cierre       TEXT NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actualizado_en      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_orden PRIMARY KEY (id),
    CONSTRAINT fk_orden_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orden_origen FOREIGN KEY (orden_origen_id)
        REFERENCES orden (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orden_ventana_entrega FOREIGN KEY (ventana_entrega_id)
        REFERENCES ventana_entrega (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orden_ventana_original FOREIGN KEY (ventana_original_id)
        REFERENCES ventana_entrega (id) ON DELETE RESTRICT,
    CONSTRAINT uq_orden_codigo_corto UNIQUE (codigo_corto),
    CONSTRAINT ck_orden_modalidad CHECK (
        modalidad IN ('VENTA_DIRECTA', 'COMPRA', 'APARTADO', 'PEDIDO')
    ),
    CONSTRAINT ck_orden_estado CHECK (
        estado_orden IN ('CONFIRMADA', 'ENTREGADA', 'CANCELADA_CLIENTE', 'CANCELADA_ADMIN', 'REEMPLAZADA', 'EXPIRADA', 'ANULADA')
    ),
    CONSTRAINT ck_orden_total CHECK (total_centavos >= 0)
);

-- Máximo 1 derivación (salto a APARTADO) por orden origen (RN-15)
CREATE UNIQUE INDEX ux_orden_origen
    ON orden (orden_origen_id)
    WHERE orden_origen_id IS NOT NULL;

CREATE TABLE orden_linea (
    id                          BIGINT GENERATED ALWAYS AS IDENTITY,
    orden_id                    BIGINT NOT NULL,
    producto_id                 BIGINT NOT NULL,
    producto_entregado_id       BIGINT NULL,
    remate_config_id            BIGINT NULL,
    cantidad                    INTEGER NOT NULL,
    es_remate                   BOOLEAN NOT NULL DEFAULT FALSE,
    bajo_demanda                BOOLEAN NOT NULL DEFAULT FALSE,
    promocion_aplicada          VARCHAR(40) NULL,
    precio_unitario_congelado   BIGINT NOT NULL,
    cogs_unitario_congelado     NUMERIC(10,2) NOT NULL,
    genera_puntos_congelado     BOOLEAN NOT NULL,
    tasa_puntos_congelada       NUMERIC(10,2) NOT NULL,
    CONSTRAINT pk_orden_linea PRIMARY KEY (id),
    CONSTRAINT fk_orden_linea_orden FOREIGN KEY (orden_id)
        REFERENCES orden (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orden_linea_producto FOREIGN KEY (producto_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orden_linea_producto_entregado FOREIGN KEY (producto_entregado_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT fk_orden_linea_remate FOREIGN KEY (remate_config_id)
        REFERENCES remate_config (id) ON DELETE RESTRICT,
    CONSTRAINT ck_orden_linea_cantidad CHECK (cantidad > 0),
    CONSTRAINT ck_orden_linea_precio CHECK (precio_unitario_congelado >= 0)
);

CREATE TABLE pago (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    orden_id            BIGINT NOT NULL,
    estado_pago         VARCHAR(24) NOT NULL,
    metodo_pago         VARCHAR(24) NULL,
    monto_centavos      BIGINT NOT NULL,
    pagado_en           TIMESTAMPTZ NULL,
    condonado_en        TIMESTAMPTZ NULL,
    motivo_condonacion  TEXT NULL,
    actualizado_en      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_pago PRIMARY KEY (id),
    CONSTRAINT fk_pago_orden FOREIGN KEY (orden_id)
        REFERENCES orden (id) ON DELETE RESTRICT,
    CONSTRAINT uq_pago_orden UNIQUE (orden_id),
    CONSTRAINT ck_pago_estado CHECK (
        estado_pago IN ('PENDIENTE', 'PAGADO', 'FIADO', 'CONDONADO_INCOBRABLE', 'REVERTIDO')
    ),
    CONSTRAINT ck_pago_metodo CHECK (
        metodo_pago IS NULL OR metodo_pago IN ('EFECTIVO', 'TARJETA_TERMINAL', 'TRANSFERENCIA')
    ),
    CONSTRAINT ck_pago_monto CHECK (monto_centavos >= 0)
);

CREATE TABLE canje (
    id                          BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id                  BIGINT NOT NULL,
    recompensa_id               BIGINT NOT NULL,
    recompensa_entregada_id     BIGINT NULL,
    ventana_entrega_id          BIGINT NOT NULL,
    ventana_original_id         BIGINT NULL,
    codigo_corto                VARCHAR(6) NOT NULL,
    estado_canje                VARCHAR(24) NOT NULL,
    fecha_entrega               DATE NOT NULL,
    fecha_original              DATE NULL,
    reprogramado                BOOLEAN NOT NULL DEFAULT FALSE,
    cantidad                    INTEGER NOT NULL DEFAULT 1,
    puntos_descontados          INTEGER NOT NULL,
    cogs_unitario_congelado     NUMERIC(10,2) NOT NULL,
    entregado_en                TIMESTAMPTZ NULL,
    motivo_cierre               TEXT NULL,
    creado_en                   TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_canje PRIMARY KEY (id),
    CONSTRAINT fk_canje_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT fk_canje_recompensa FOREIGN KEY (recompensa_id)
        REFERENCES recompensa (id) ON DELETE RESTRICT,
    CONSTRAINT fk_canje_recompensa_entregada FOREIGN KEY (recompensa_entregada_id)
        REFERENCES recompensa (id) ON DELETE RESTRICT,
    CONSTRAINT fk_canje_ventana_entrega FOREIGN KEY (ventana_entrega_id)
        REFERENCES ventana_entrega (id) ON DELETE RESTRICT,
    CONSTRAINT fk_canje_ventana_original FOREIGN KEY (ventana_original_id)
        REFERENCES ventana_entrega (id) ON DELETE RESTRICT,
    CONSTRAINT uq_canje_codigo_corto UNIQUE (codigo_corto),
    CONSTRAINT ck_canje_estado CHECK (
        estado_canje IN ('CONFIRMADO', 'ENTREGADO', 'CANCELADO_CLIENTE', 'CANCELADO_ADMIN', 'EXPIRADO', 'REVERTIDO')
    ),
    CONSTRAINT ck_canje_cantidad CHECK (cantidad >= 1),
    CONSTRAINT ck_canje_puntos CHECK (puntos_descontados > 0),
    CONSTRAINT ck_canje_entregado_en CHECK (
        (estado_canje = 'ENTREGADO' AND entregado_en IS NOT NULL)
        OR (estado_canje <> 'ENTREGADO' AND entregado_en IS NULL)
    )
);

-- Nota RN-08 / RN-22: el límite de canjes activos por cliente (max_canjes_activos_cliente,
-- 1 por defecto y editable en configuracion_sistema) se valida atómicamente con COUNT(*)
-- bajo bloqueo SELECT ... FROM cliente ... FOR UPDATE, sin índice único fijo de 1.

-- =============================================================================
-- 6. DOMINIOS 3, 4 Y 5 + LIBROS MAYORES CON REFERENCIAS ADP (7 tablas)
-- =============================================================================

CREATE TABLE saldo_puntos (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id              BIGINT NOT NULL,
    puntos_actuales         INTEGER NOT NULL DEFAULT 0,
    pesos_sobrantes_acum    NUMERIC(10,2) NOT NULL DEFAULT 0.00,
    actualizado_en          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_saldo_puntos PRIMARY KEY (id),
    CONSTRAINT fk_saldo_puntos_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT uq_saldo_puntos_cliente UNIQUE (cliente_id),
    CONSTRAINT ck_saldo_sobrantes CHECK (pesos_sobrantes_acum >= 0)
);

-- orden_id es FK* [ADP]: ID escalar en EF Core sin propiedad de navegación hacia Orders
CREATE TABLE movimiento_puntos (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    saldo_puntos_id BIGINT NOT NULL,
    orden_id        BIGINT NULL,
    canje_id        BIGINT NULL,
    tipo            VARCHAR(28) NOT NULL,
    puntos_delta    INTEGER NOT NULL,
    sobrante_delta  NUMERIC(10,2) NOT NULL DEFAULT 0.00,
    motivo          TEXT NULL,
    creado_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_movimiento_puntos PRIMARY KEY (id),
    CONSTRAINT fk_mov_puntos_saldo FOREIGN KEY (saldo_puntos_id)
        REFERENCES saldo_puntos (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_puntos_orden_adp FOREIGN KEY (orden_id)
        REFERENCES orden (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_puntos_canje FOREIGN KEY (canje_id)
        REFERENCES canje (id) ON DELETE RESTRICT,
    CONSTRAINT ck_mov_puntos_tipo CHECK (
        tipo IN ('ABONO_COMPRA', 'CANJE', 'DEVOLUCION_CANJE', 'AJUSTE_SUSTITUCION', 'REVERSA_ANULACION')
    )
);

CREATE TABLE contador_strikes (
    id                          BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id                  BIGINT NOT NULL,
    strikes_compras             SMALLINT NOT NULL DEFAULT 0,
    strikes_apartados_pedidos   SMALLINT NOT NULL DEFAULT 0,
    bloqueo_compras             BOOLEAN NOT NULL DEFAULT FALSE,
    bloqueo_apartados_pedidos   BOOLEAN NOT NULL DEFAULT FALSE,
    progreso_rehab_compras      SMALLINT NOT NULL DEFAULT 0,
    progreso_rehab_apartados    SMALLINT NOT NULL DEFAULT 0,
    actualizado_en              TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_contador_strikes PRIMARY KEY (id),
    CONSTRAINT fk_contador_strikes_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT uq_contador_strikes_cliente UNIQUE (cliente_id),
    CONSTRAINT ck_contador_strikes_vals CHECK (
        strikes_compras >= 0
        AND strikes_apartados_pedidos >= 0
        AND progreso_rehab_compras >= 0
        AND progreso_rehab_apartados >= 0
    )
);

-- orden_id es FK* [ADP]: ID escalar en EF Core sin propiedad de navegación hacia Orders
CREATE TABLE movimiento_strikes (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    contador_strikes_id BIGINT NOT NULL,
    orden_id            BIGINT NULL,
    tipo                VARCHAR(28) NOT NULL,
    modalidad_afectada  VARCHAR(24) NOT NULL,
    delta               SMALLINT NOT NULL,
    motivo              TEXT NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_movimiento_strikes PRIMARY KEY (id),
    CONSTRAINT fk_mov_strikes_contador FOREIGN KEY (contador_strikes_id)
        REFERENCES contador_strikes (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_strikes_orden_adp FOREIGN KEY (orden_id)
        REFERENCES orden (id) ON DELETE RESTRICT,
    CONSTRAINT ck_mov_strikes_tipo CHECK (
        tipo IN ('SUMA_EXPIRACION', 'REVERSION_RESCATE', 'PROGRESO_REHAB', 'DESBLOQUEO_REHAB', 'AJUSTE_ADMIN', 'REINICIO_SEMESTRAL')
    ),
    CONSTRAINT ck_mov_strikes_modalidad CHECK (
        modalidad_afectada IN ('COMPRAS', 'APARTADOS_PEDIDOS', 'AMBAS')
    )
);

CREATE TABLE excepcion_limite_fiado (
    id                      BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id              BIGINT NOT NULL,
    limite_fiado_centavos   BIGINT NOT NULL,
    motivo                  TEXT NOT NULL,
    actualizado_en          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_excepcion_limite_fiado PRIMARY KEY (id),
    CONSTRAINT fk_excepcion_fiado_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT uq_excepcion_fiado_cliente UNIQUE (cliente_id),
    CONSTRAINT ck_excepcion_fiado_monto CHECK (limite_fiado_centavos >= 0)
);

-- cliente_id: desnormalización deliberada ADP; pago_id: FK* [ADP] escalar sin navegación EF Core
CREATE TABLE movimiento_fiado (
    id              BIGINT GENERATED ALWAYS AS IDENTITY,
    cliente_id      BIGINT NOT NULL,
    pago_id         BIGINT NOT NULL,
    tipo            VARCHAR(24) NOT NULL,
    monto_centavos  BIGINT NOT NULL,
    motivo          TEXT NULL,
    creado_en       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_movimiento_fiado PRIMARY KEY (id),
    CONSTRAINT fk_mov_fiado_cliente FOREIGN KEY (cliente_id)
        REFERENCES cliente (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_fiado_pago_adp FOREIGN KEY (pago_id)
        REFERENCES pago (id) ON DELETE RESTRICT,
    CONSTRAINT ck_mov_fiado_tipo CHECK (
        tipo IN ('CARGO', 'LIQUIDACION', 'REVERSA', 'CONDONACION')
    )
);

-- Libro mayor inmutable (ver REVOKE UPDATE, DELETE al final)
-- orden_linea_id y canje_id son FK* [ADP] escalares sin navegación EF Core
CREATE TABLE movimiento_inventario (
    id                  BIGINT GENERATED ALWAYS AS IDENTITY,
    producto_id         BIGINT NULL,
    insumo_id           BIGINT NULL,
    orden_linea_id      BIGINT NULL,
    canje_id            BIGINT NULL,
    entrada_surtido_id  BIGINT NULL,
    tipo                VARCHAR(24) NOT NULL,
    sub_stock           VARCHAR(16) NOT NULL,
    cantidad_delta      NUMERIC(12,3) NOT NULL,
    costo_unitario      NUMERIC(10,2) NOT NULL,
    motivo              TEXT NULL,
    creado_en           TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_movimiento_inventario PRIMARY KEY (id),
    CONSTRAINT fk_mov_inv_producto FOREIGN KEY (producto_id)
        REFERENCES producto (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_inv_insumo FOREIGN KEY (insumo_id)
        REFERENCES insumo (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_inv_orden_linea_adp FOREIGN KEY (orden_linea_id)
        REFERENCES orden_linea (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_inv_canje_adp FOREIGN KEY (canje_id)
        REFERENCES canje (id) ON DELETE RESTRICT,
    CONSTRAINT fk_mov_inv_entrada_surtido FOREIGN KEY (entrada_surtido_id)
        REFERENCES entrada_surtido (id) ON DELETE RESTRICT,
    -- Regla XOR: afecta a un producto o a un insumo, nunca a ambos ni a ninguno
    CONSTRAINT ck_mov_inv_producto_xor_insumo CHECK (
        (producto_id IS NOT NULL AND insumo_id IS NULL)
        OR (producto_id IS NULL AND insumo_id IS NOT NULL)
    ),
    CONSTRAINT ck_mov_inv_tipo CHECK (
        tipo IN (
            'ENTRADA_PAQUETE', 'ENTRADA_MIX', 'PREPARACION_DIA',
            'RESERVA', 'LIBERACION', 'VENTA', 'CANJE',
            'BAJA_MERMA', 'BAJA_AUTOCONSUMO', 'AJUSTE_FISICO', 'DEVOLUCION'
        )
    ),
    CONSTRAINT ck_mov_inv_sub_stock CHECK (
        sub_stock IN ('REGULAR', 'REMATE', 'INSUMO')
    )
);

-- =============================================================================
-- 7. ÍNDICES OPERATIVOS COMPLEMENTARIOS
-- =============================================================================

CREATE INDEX ix_email_outbox_pendientes
    ON email_outbox (prioridad, proximo_intento_en, creado_en)
    WHERE estado = 'PENDIENTE';

CREATE INDEX ix_orden_fecha_estado
    ON orden (fecha_entrega, estado_orden);

CREATE INDEX ix_orden_cliente_estado
    ON orden (cliente_id, estado_orden);

CREATE INDEX ix_canje_fecha_estado
    ON canje (fecha_entrega, estado_canje);

CREATE INDEX ix_mov_fiado_cliente
    ON movimiento_fiado (cliente_id, creado_en);

CREATE INDEX ix_mov_inv_producto_fecha
    ON movimiento_inventario (producto_id, creado_en)
    WHERE producto_id IS NOT NULL;

CREATE INDEX ix_evento_seguridad_fecha
    ON evento_seguridad (creado_en);

-- =============================================================================
-- 8. ENDURECIMIENTO DE ROLES E INMUTABILIDAD (ADR-08 / RNF-15)
--    Nota: Ejecutar cuando los roles `harrys_owner` y `harrys_app` existan.
-- =============================================================================
-- REVOKE ALL ON ALL TABLES IN SCHEMA public FROM PUBLIC;
-- GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO harrys_app;
-- REVOKE UPDATE, DELETE ON TABLE registro_auditoria, movimiento_inventario FROM harrys_app;

COMMIT;
