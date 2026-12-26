# Modelo de Datos y Diccionario de Datos — Harry'S

| Campo | Detalle |
| :--- | :--- |
| **Versión** | `1.0` (alineada a ER `v0.5` y MR `v0.1`) |
| **Motor objetivo** | PostgreSQL `18.7` (`Npgsql.EntityFrameworkCore.PostgreSQL 10.0.4` + `Dapper` solo lectura en `Reports`) |
| **Diagrama ER vigente** | [harrys-er-v0.6.drawio](./er/harrys-er-v0.6.drawio) (`40` entidades, `51` relaciones binarias) |
| **Diagrama MR vigente** | [harrys-mr-v0.1.drawio](./mr/harrys-mr-v0.1.drawio) (`40` tablas, `51` relaciones FK en notación *Crow's Foot*) |
| **DDL SQL de referencia** | [esquema-referencia-postgresql.sql](./esquema-referencia-postgresql.sql) *(consulta/validación; la fuente ejecutable serán las migraciones EF Core 10)* |
| **Fuentes de verdad** | [Alcance v2.13](../alcance-harrys.md), [Arquitectura v3.7](../arquitectura-harrys.md), [Política de Seguridad v1.2](../politica-seguridad-harrys.md), [Stack Tecnológico v1.7](../stack-tecnologico-harrys.md), [RF](../requisitos/requisitos-funcionales.md), [RNF](../requisitos/requisitos-no-funcionales.md) |

---

## 1. Convenciones Globales del Esquema (PostgreSQL 18)

* **Nomenclatura:** `snake_case` en minúsculas para tablas, columnas, índices (`ix_`, `ux_`), restricciones (`pk_`, `fk_`, `ck_`).
* **Claves primarias:** `id BIGINT GENERATED ALWAYS AS IDENTITY` en las 40 tablas.
* **Aritmética monetaria y de costos:**
  * Precios, totales, límites de fiado y cargos se almacenan como enteros exactos en **centavos (`BIGINT`, sufijo `_centavos`)** para evitar errores de punto flotante (`RNF-14`, `PS-17`).
  * Costos promedio ponderados, `cogs_unitario_congelado`, tasas de puntos y sobrantes acumulados usan **`NUMERIC(10,2)`**.
  * Cantidades de insumos fraccionables usan **`NUMERIC(12,3)`**; unidades enteras de productos comerciales usan **`INTEGER`** o **`SMALLINT`**.
* **Fechas y zona horaria:** Todas las marcas de tiempo usan **`TIMESTAMPTZ` en UTC**; la capa de aplicación las evalúa exclusivamente en **`America/Mexico_City`** (`RNF-16`). Fechas operativas sin hora usan **`DATE`** y franjas horarias **`TIME`**.
* **Integridad histórica (*Soft Delete*):** Todas las FKs operativas usan `ON DELETE RESTRICT` (`DeleteBehavior.Restrict`). Las únicas eliminaciones físicas permitidas son:
  1. Cuentas pendientes sin verificar vencidas tras `24–48 h` (`RN-01`).
  2. Credenciales, sesiones, dispositivos y códigos en baja ARCO (`PS-28`).
* **Frontera ADP (`NetArchTest.Rules`) y FKs escalares (`FK* [ADP]`):**
  * Las 5 referencias ascendentes desde libros mayores de módulos inferiores (`movimiento_fiado.pago_id`, `movimiento_inventario.orden_linea_id`, `movimiento_inventario.canje_id`, `movimiento_strikes.orden_id`, `movimiento_puntos.orden_id`) existen en PostgreSQL como columnas `BIGINT` (con restricción FK o índice), pero en **EF Core se modelan como IDs escalares sin propiedades de navegación** hacia módulos superiores.
  * `movimiento_fiado.cliente_id` es una desnormalización deliberada para que `Fiado` consulte adeudos sin leer tablas de `Orders`.

---

## 2. Concurrencia y Roles SQL

* **Jerarquía global de bloqueo (`SELECT ... FOR UPDATE`, `lock_timeout = '2s'`):**
  `cliente` → `ventana_entrega` → `orden` / `canje` → `producto` (`ORDER BY id ASC`) → `cupo_demanda_dia` (`RNF-11`).
* **Roles de base de datos (`ADR-08`):**
  * `harrys_owner`: usado únicamente por el contenedor efímero `migrator` para DDL/migraciones.
  * `harrys_app`: usado por `api` en tiempo de ejecución; sin permisos DDL (`CREATE`/`ALTER`/`DROP`) y con **`REVOKE UPDATE, DELETE`** explícito sobre `registro_auditoria` y `movimiento_inventario`.

---

## 3. Diccionario de Datos por Módulo (40 Tablas)

### 3.1 Módulo Base: `Auth` (11 tablas)

#### 1. `usuario`
Identidad base del sistema y rol cerrado.
* **Índice único parcial:** `ux_usuario_admin_unico` sobre `(rol) WHERE rol = 'ADMIN'` (garantiza 1 único administrador).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador interno del usuario. |
| `rol` | `VARCHAR(16)` | NO | `CHECK (rol IN ('CLIENTE','ADMIN'))` | Rol cerrado de acceso. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Estado lógico; `FALSE` tras baja ARCO. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Fecha de alta UTC. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 2. `cuenta_acceso`
Credenciales de autenticación, contacto único y estado de verificación (`1 : 0..1` con `usuario`). Se elimina físicamente en baja ARCO (`PS-28`) y en depuración `24–48 h`.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de cuenta. |
| `usuario_id` | `BIGINT` | NO | `FK -> usuario(id)`, `UQ` | Usuario propietario (`ON DELETE CASCADE` solo para purga de pendientes/ARCO). |
| `username` | `VARCHAR(40)` | NO | `UQ` | Nombre de usuario único. |
| `email` | `VARCHAR(160)` | NO | `UQ` | Correo electrónico validado (DNS/MX + OTP). |
| `telefono` | `VARCHAR(20)` | NO | `UQ` | Teléfono único de contacto. |
| `password_hash` | `TEXT` | NO | — | Hash **Argon2id**. |
| `correo_verificado` | `BOOLEAN` | NO | `DEFAULT FALSE` | `TRUE` tras verificar OTP de registro. |
| `verificacion_expira_en` | `TIMESTAMPTZ` | SÍ | — | Ventana `24–48 h` para depuración automática. |
| `debe_cambiar_password` | `BOOLEAN` | NO | `DEFAULT FALSE` | Obliga cambio tras restablecimiento presencial. |
| `aviso_privacidad_aceptado_en` | `TIMESTAMPTZ` | NO | — | Consentimiento LFPDPPP. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última modificación UTC. |

#### 3. `cliente`
Perfil operativo universitario (`1 : 0..1` con `usuario`). Se anonimiza sin PII en baja ARCO conservando historial contable.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador operativo del cliente. |
| `usuario_id` | `BIGINT` | NO | `FK -> usuario(id)`, `UQ` | Usuario base asociado. |
| `nombre_completo` | `VARCHAR(140)` | NO | — | Nombre visible en mostrador; `baja-<id>` tras ARCO. |
| `identificador_escolar` | `VARCHAR(40)` | SÍ | — | Matrícula/referencia opcional; `NULL` tras ARCO. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última modificación UTC. |

#### 4. `credencial_totp`
Secreto TOTP cifrado (`1 : 0..1` con `cuenta_acceso`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de credencial TOTP. |
| `cuenta_acceso_id` | `BIGINT` | NO | `FK -> cuenta_acceso(id)`, `UQ` | Cuenta propietaria. |
| `totp_secreto_cifrado` | `TEXT` | NO | — | Secreto cifrado con ASP.NET Core Data Protection. |
| `totp_activo` | `BOOLEAN` | NO | `DEFAULT FALSE` | Indica si ya fue confirmado y activado. |
| `totp_ultimo_paso` | `BIGINT` | NO | `DEFAULT 0` | Último intervalo TOTP aceptado (anti-reuso `PS-38`). |
| `activado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Fecha de activación UTC. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 5. `codigo_recuperacion_totp`
Códigos de recuperación de un solo uso ligados a `credencial_totp` (`1 : 0..N`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del código. |
| `credencial_totp_id` | `BIGINT` | NO | `FK -> credencial_totp(id)` | Credencial TOTP respaldada. |
| `codigo_hash` | `VARCHAR(128)` | NO | — | Hash del código de respaldo. |
| `usado_en` | `TIMESTAMPTZ` | SÍ | — | Marca de consumo atómico (`WHERE usado_en IS NULL`). |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Emisión UTC. |

#### 6. `codigo_verificacion`
Códigos OTP de registro, verificación de dispositivo, recuperación de contraseña, cambio de correo y arranque `ADMIN` (`1 : 0..N` con `cuenta_acceso`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del código. |
| `cuenta_acceso_id` | `BIGINT` | NO | `FK -> cuenta_acceso(id)` | Cuenta destinataria. |
| `proposito` | `VARCHAR(30)` | NO | `CHECK` | `REGISTRO_OTP`, `DISPOSITIVO_2FA`, `RECUPERAR_PASSWORD`, `ADMIN_BOOTSTRAP`, `CAMBIO_CORREO`. |
| `nuevo_email` | `VARCHAR(160)` | SÍ | `CHECK` | Correo destino pendiente de confirmar (obligatorio si y solo si `proposito = 'CAMBIO_CORREO'`, `RF-21`/`RF-22`). |
| `codigo_hash` | `VARCHAR(128)` | NO | — | Hash del código temporal. |
| `intentos_fallidos` | `SMALLINT` | NO | `DEFAULT 0` | Contador de intentos (máx. 5). |
| `expira_en` | `TIMESTAMPTZ` | NO | — | Caducidad UTC. |
| `usado_en` | `TIMESTAMPTZ` | SÍ | — | Marca de consumo único. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Emisión UTC. |

#### 7. `sesion_usuario`
Sesiones persistidas en PostgreSQL (`ITicketStore`, `1 : 0..N` con `cuenta_acceso`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de sesión. |
| `cuenta_acceso_id` | `BIGINT` | NO | `FK -> cuenta_acceso(id)` | Cuenta autenticada. |
| `token_hash` | `VARCHAR(128)` | NO | `UQ` | Hash del identificador de sesión. |
| `expira_en` | `TIMESTAMPTZ` | NO | — | Expiración de sesión. |
| `revocado_en` | `TIMESTAMPTZ` | SÍ | — | Marca de cierre o revocación inmediata. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Inicio UTC. |

#### 8. `sesion_2fa`
Sesión parcial de segundo factor (`PS-44`, cookie `__Host-harrys_2fa`, expira en 10 min).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de sesión parcial. |
| `cuenta_acceso_id` | `BIGINT` | NO | `FK -> cuenta_acceso(id)` | Cuenta en desafío 2FA. |
| `token_hash` | `VARCHAR(128)` | NO | `UQ` | Hash del token parcial. |
| `intentos_fallidos` | `SMALLINT` | NO | `DEFAULT 0` | Fallos acumulados antes de invalidar. |
| `expira_en` | `TIMESTAMPTZ` | NO | — | Vigencia de 10 minutos. |
| `consumido_en` | `TIMESTAMPTZ` | SÍ | — | Marca de un solo uso al completar 2FA. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Creación UTC. |

#### 9. `dispositivo_verificado`
Dispositivos confiables tras superar 2FA (`__Host-harrys_device`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del dispositivo. |
| `cuenta_acceso_id` | `BIGINT` | NO | `FK -> cuenta_acceso(id)` | Cuenta propietaria. |
| `token_hash` | `VARCHAR(128)` | NO | `UQ` | Hash del token de dispositivo. |
| `nombre_descriptivo` | `VARCHAR(120)` | NO | — | Etiqueta legible del navegador/equipo. |
| `ultimo_uso_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Último acceso verificado. |
| `expira_en` | `TIMESTAMPTZ` | NO | — | Expiración del dispositivo. |
| `revocado_en` | `TIMESTAMPTZ` | SÍ | — | Revocación manual o por cambio de credenciales. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

#### 10. `evento_seguridad`
Bitácora de eventos de seguridad para límites, bloqueos y avisos (`PS-07`, `PS-34`, `PS-47`). Depuración a 30 días; conserva historial sin PII (`0..1` con `cuenta_acceso`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del evento. |
| `cuenta_acceso_id` | `BIGINT` | SÍ | `FK -> cuenta_acceso(id)` (`ON DELETE SET NULL`) | Cuenta asociada (nula en anónimos o tras baja ARCO). |
| `identificador_hash` | `VARCHAR(128)` | NO | — | Hash del identificador consultado. |
| `tipo` | `VARCHAR(40)` | NO | — | Tipo de evento (`LOGIN_FAIL`, `2FA_FAIL`, `TOTP_RESET`, etc.). |
| `ip_hash` | `VARCHAR(128)` | NO | — | Hash de la IP real (`X-Forwarded-For` controlado). |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Marca temporal UTC. |

#### 11. `solicitud_arco`
Solicitudes de derechos ARCO por `cliente` (`1 : 0..N`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de solicitud. |
| `cliente_id` | `BIGINT` | NO | `FK -> cliente(id)` | Cliente solicitante. |
| `tipo` | `VARCHAR(20)` | NO | `CHECK` | `ACCESO`, `RECTIFICACION`, `CANCELACION`, `OPOSICION`. |
| `estado` | `VARCHAR(20)` | NO | `CHECK` | `PENDIENTE`, `APROBADA`, `RECHAZADA`. |
| `motivo` | `TEXT` | SÍ | — | Detalle o motivo de resolución. |
| `atendida_por_admin_en` | `TIMESTAMPTZ` | SÍ | — | Fecha de resolución administrativa. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

---

### 3.2 Módulos Base: `Auditoria`, `Configuracion`, `Notifications` e Idempotencia (6 tablas)

#### 12. `registro_auditoria` (`Auditoria`)
Bitácora inmutable de solo inserción (`REVOKE UPDATE, DELETE` para `harrys_app`). Nunca almacena PII ni códigos TOTP (`PS-26`, `PS-46`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de bitácora. |
| `usuario_id` | `BIGINT` | SÍ | `FK -> usuario(id)` | Actor humano (nulo si fue CLI/sistema). |
| `actor_sistema` | `VARCHAR(80)` | SÍ | — | Usuario SO o worker en comandos CLI/tareas. |
| `accion` | `VARCHAR(60)` | NO | — | Acción ejecutada. |
| `entidad` | `VARCHAR(60)` | NO | — | Tabla/agregado afectado. |
| `entidad_id` | `BIGINT` | SÍ | — | ID interno del registro afectado. |
| `motivo` | `TEXT` | NO | — | Justificación obligatoria. |
| `snapshot_json` | `JSONB` | SÍ | — | Estado antes/después sin PII. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Marca temporal UTC. |

#### 13. `clave_idempotencia` (`Orders` / Transversal)
Garantiza idempotencia de 24 h por `(usuario_id, endpoint, clave_uuid)`.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador interno. |
| `usuario_id` | `BIGINT` | NO | `FK -> usuario(id)` | Usuario que envió la petición. |
| `endpoint` | `VARCHAR(120)` | NO | `UQ(usuario_id, endpoint, clave_uuid)` | Ruta normalizada del endpoint. |
| `clave_uuid` | `UUID` | NO | `UQ` compuesta | Valor de cabecera `Idempotency-Key`. |
| `request_hash` | `VARCHAR(128)` | NO | — | Hash del cuerpo para devolver `422` si difiere (`RNF-12`). |
| `status_code` | `SMALLINT` | NO | — | Código HTTP cacheado. |
| `response_json` | `JSONB` | NO | — | Respuesta original serializada. |
| `expira_en` | `TIMESTAMPTZ` | NO | — | Vigencia `24 h`. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

#### 14. `email_outbox` (`Notifications`)
Cola transaccional de correos (`OutboxWorker`). Se purga cuerpo P1 al enviar/expirar/fallar (`PS-49`) y destinatario a los 30 días o baja ARCO (`RF-111`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del envío. |
| `usuario_id` | `BIGINT` | SÍ | `FK -> usuario(id)` | Destinatario interno (opcional). |
| `email_proveedor_uso_id` | `BIGINT` | SÍ | `FK -> email_proveedor_uso(id)` | Proveedor SMTP que despachó el correo. |
| `destinatario_email` | `VARCHAR(160)` | SÍ | — | Correo destino (se nulifica al depurar). |
| `asunto` | `VARCHAR(200)` | NO | — | Asunto del mensaje. |
| `cuerpo_texto` | `TEXT` | SÍ | — | Cuerpo del mensaje (se nulifica en purga P1/ARCO). |
| `prioridad` | `VARCHAR(4)` | NO | `CHECK (prioridad IN ('P1','P2'))` | Prioridad operativa (`P1` crítica sobre `P2`). |
| `estado` | `VARCHAR(16)` | NO | `CHECK` | `PENDIENTE`, `ENVIADO`, `FALLIDO`, `EXPIRADO`. |
| `intentos` | `SMALLINT` | NO | `DEFAULT 0` | Reintentos consumidos (máx. 5). |
| `proximo_intento_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Siguiente intento programado. |
| `expira_en` | `TIMESTAMPTZ` | SÍ | — | Vigencia máxima para OTP/recuperación. |
| `enviado_en` | `TIMESTAMPTZ` | SÍ | — | Confirmación SMTP UTC. |
| `ultimo_error` | `TEXT` | SÍ | — | Detalle técnico sin destinatario (`PS-26`). |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Encolado UTC. |

#### 15. `email_proveedor_uso` (`Notifications`)
Contadores diario y mensual por proveedor SMTP para rotación en cascada (`ADR-11`, `RF-108`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del proveedor. |
| `proveedor` | `VARCHAR(40)` | NO | `UQ` | Nombre del proveedor (`BREVO`, `MAILJET`, etc.). |
| `fecha_dia` | `DATE` | NO | — | Fecha de corte diario. |
| `enviados_dia` | `INTEGER` | NO | `DEFAULT 0` | Correos enviados en el día. |
| `mes_anio` | `VARCHAR(7)` | NO | — | Periodo `YYYY-MM`. |
| `enviados_mes` | `INTEGER` | NO | `DEFAULT 0` | Correos enviados en el mes. |
| `cuota_agotada_hasta` | `TIMESTAMPTZ` | SÍ | — | Ventana de enfriamiento al agotar cuota. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 16. `aviso_in_app` (`Notifications`)
Banners globales y avisos personales dentro de la PWA.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del aviso. |
| `usuario_id` | `BIGINT` | SÍ | `FK -> usuario(id)` | Nulo si `es_global = TRUE`. |
| `tipo` | `VARCHAR(30)` | NO | — | Categoría operativa del aviso. |
| `titulo` | `VARCHAR(140)` | NO | — | Encabezado visible. |
| `mensaje` | `TEXT` | NO | — | Cuerpo del aviso. |
| `es_global` | `BOOLEAN` | NO | `DEFAULT FALSE` | Visibilidad pública/global. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Control de visibilidad. |
| `inicia_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Inicio de publicación. |
| `expira_en` | `TIMESTAMPTZ` | SÍ | — | Fin de publicación. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

#### 17. `configuracion_sistema` (`Configuracion`)
Registro único de parámetros globales editables por `ADMIN`.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Fila única de configuración (`id = 1`). |
| `datos_bancarios_json` | `JSONB` | NO | — | Banco, CLABE, titular para transferencias presenciales. |
| `punto_fijo` | `VARCHAR(200)` | NO | — | Ubicación física de entrega. |
| `corte_minutos_default` | `INTEGER` | NO | `DEFAULT 10` | Minutos previos por defecto para corte de ventana. |
| `limite_cancelacion_min` | `INTEGER` | NO | `DEFAULT 30` | Límite general de cancelación previa. |
| `gracia_cancelacion_min` | `SMALLINT` | NO | `DEFAULT 5`, `CHECK (gracia_cancelacion_min >= 0)` | Periodo de gracia tras confirmar orden (`RN-15`). |
| `expiracion_ventana_min` | `SMALLINT` | NO | `DEFAULT 15`, `CHECK (expiracion_ventana_min BETWEEN 5 AND 120)` | Margen en minutos tras `ventana.hora_fin` para ventanas intermedias (`RN-16`). |
| `expiracion_horas` | `NUMERIC(3,1)` | NO | `DEFAULT 1.0`, `CHECK (expiracion_horas BETWEEN 1.0 AND 2.0)` | Margen post-cierre para la última ventana activa del día (`RN-16`). |
| `depuracion_cuentas_horas` | `INTEGER` | NO | `DEFAULT 24`, `CHECK (depuracion_cuentas_horas BETWEEN 24 AND 48)` | Plazo de purga de cuentas sin verificar. |
| `excepcion_viernes_activa` | `BOOLEAN` | NO | `DEFAULT TRUE` | Habilita pedidos del viernes para siguiente día hábil. |
| `max_unidades_por_producto_app` | `SMALLINT` | NO | `DEFAULT 5`, `CHECK (max_unidades_por_producto_app >= 1)` | Tope de unidades por producto en app/canjes (`RN-07`, `RN-22`). |
| `max_ordenes_activas_cliente` | `SMALLINT` | NO | `DEFAULT 2`, `CHECK (max_ordenes_activas_cliente >= 1)` | Máximo de órdenes activas simultáneas por cliente (`RN-08`). |
| `max_canjes_activos_cliente` | `SMALLINT` | NO | `DEFAULT 1`, `CHECK (max_canjes_activos_cliente >= 1)` | Máximo de canjes activos simultáneos por cliente (`RN-08`, `RN-22`). |
| `max_dias_reprogramacion` | `SMALLINT` | NO | `DEFAULT 5`, `CHECK (max_dias_reprogramacion >= 1)` | Máximo de días hábiles de desplazamiento al reprogramar (`RN-06`). |
| `limite_strikes` | `SMALLINT` | NO | `DEFAULT 3` | Tope de *strikes* antes de bloqueo. |
| `meta_rehabilitacion_strikes` | `SMALLINT` | NO | `DEFAULT 3`, `CHECK (meta_rehabilitacion_strikes >= 1)` | Meta de operaciones liquidadas para rehabilitar *strikes* (`RN-18`). |
| `fiado_activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Bandera global de fiado. |
| `limite_fiado_general_centavos` | `BIGINT` | NO | — | Límite general en centavos MXN. |
| `depuracion_correos_dias` | `INTEGER` | NO | `DEFAULT 30` | Retención máxima de destinatario/cuerpo en `email_outbox`. |
| `tasa_pesos_por_punto` | `NUMERIC(10,2)` | NO | `DEFAULT 10.00` | Pesos MXN necesarios para acreditar `1` punto. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última modificación UTC. |

---

### 3.3 Dominios 3, 4 y 5: `Strikes`, `Fiado` y `Loyalty` (8 tablas)

#### 18. `contador_strikes` (`Strikes`)
Estado materializado por `cliente` (`1 : 0..1`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del contador. |
| `cliente_id` | `BIGINT` | NO | `FK -> cliente(id)`, `UQ` | Cliente propietario. |
| `strikes_compras` | `SMALLINT` | NO | `DEFAULT 0` | *Strikes* activos en compras. |
| `strikes_apartados_pedidos` | `SMALLINT` | NO | `DEFAULT 0` | *Strikes* activos en apartados/pedidos. |
| `bloqueo_compras` | `BOOLEAN` | NO | `DEFAULT FALSE` | Bloqueo activo para compras. |
| `bloqueo_apartados_pedidos` | `BOOLEAN` | NO | `DEFAULT FALSE` | Bloqueo activo para apartados/pedidos. |
| `progreso_rehab_compras` | `SMALLINT` | NO | `DEFAULT 0` | Ventas presenciales liquidando rehabilitación (`0..meta_rehabilitacion_strikes`). |
| `progreso_rehab_apartados` | `SMALLINT` | NO | `DEFAULT 0` | Compras/ventas presenciales liquidando rehabilitación (`0..meta_rehabilitacion_strikes`). |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 19. `movimiento_strikes` (`Strikes`)
Libro mayor auditable de *strikes*. `orden_id` es `FK* [ADP]` escalar sin navegación EF Core.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del movimiento. |
| `contador_strikes_id` | `BIGINT` | NO | `FK -> contador_strikes(id)` | Contador afectado. |
| `orden_id` | `BIGINT` | SÍ | `FK* [ADP] -> orden(id)` | Orden origen (si aplica). |
| `tipo` | `VARCHAR(28)` | NO | `CHECK` | `SUMA_EXPIRACION`, `REVERSION_RESCATE`, `PROGRESO_REHAB`, `DESBLOQUEO_REHAB`, `AJUSTE_ADMIN`, `REINICIO_SEMESTRAL`. |
| `modalidad_afectada` | `VARCHAR(24)` | NO | `CHECK` | `COMPRAS`, `APARTADOS_PEDIDOS`, `AMBAS`. |
| `delta` | `SMALLINT` | NO | — | Variación aplicada (`+1`, `-1`, etc.). |
| `motivo` | `TEXT` | SÍ | — | Razón o referencia de auditoría. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Registro UTC. |

#### 20. `excepcion_limite_fiado` (`Fiado`)
Excepción individual del límite de fiado en MXN (`1 : 0..1` con `cliente`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de excepción. |
| `cliente_id` | `BIGINT` | NO | `FK -> cliente(id)`, `UQ` | Cliente con límite personalizado. |
| `limite_fiado_centavos` | `BIGINT` | NO | `CHECK (limite_fiado_centavos >= 0)` | Tope individual vigente en centavos MXN. |
| `motivo` | `TEXT` | NO | — | Motivo capturado por `ADMIN`. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última modificación UTC. |

#### 21. `movimiento_fiado` (`Fiado`)
Libro mayor de cuentas por cobrar. `cliente_id` permite consultar saldo sin leer `Orders`; `pago_id` es `FK* [ADP]`.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del movimiento. |
| `cliente_id` | `BIGINT` | NO | `FK -> cliente(id)` | Cliente deudor (desnormalización ADP). |
| `pago_id` | `BIGINT` | NO | `FK* [ADP] -> pago(id)` | Pago de orden asociado. |
| `tipo` | `VARCHAR(24)` | NO | `CHECK` | `CARGO`, `LIQUIDACION`, `REVERSA`, `CONDONACION`. |
| `monto_centavos` | `BIGINT` | NO | — | Importe con signo o magnitud según tipo. |
| `motivo` | `TEXT` | SÍ | — | Justificación de condonación/reversa. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Registro UTC. |

#### 22. `saldo_puntos` (`Loyalty`)
Saldo materializado de puntos y pesos sobrantes por `cliente` (`1 : 0..1`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del saldo. |
| `cliente_id` | `BIGINT` | NO | `FK -> cliente(id)`, `UQ` | Cliente propietario. |
| `puntos_actuales` | `INTEGER` | NO | `DEFAULT 0` | Puede ser `< 0` **solo** por anulación/reversa (`RN-21`). |
| `pesos_sobrantes_acum` | `NUMERIC(10,2)` | NO | `DEFAULT 0.00` | Remanente acumulado hacia el siguiente punto. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 23. `movimiento_puntos` (`Loyalty`)
Libro mayor inmutable de puntos y sobrantes (`orden_id` es `FK* [ADP]`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del movimiento. |
| `saldo_puntos_id` | `BIGINT` | NO | `FK -> saldo_puntos(id)` | Saldo actualizado. |
| `orden_id` | `BIGINT` | SÍ | `FK* [ADP] -> orden(id)` | Orden origen (si aplica). |
| `canje_id` | `BIGINT` | SÍ | `FK -> canje(id)` | Canje origen (si aplica). |
| `tipo` | `VARCHAR(28)` | NO | `CHECK` | `ABONO_COMPRA`, `CANJE`, `DEVOLUCION_CANJE`, `AJUSTE_SUSTITUCION`, `REVERSA_ANULACION`. |
| `puntos_delta` | `INTEGER` | NO | — | Variación en puntos. |
| `sobrante_delta` | `NUMERIC(10,2)` | NO | `DEFAULT 0.00` | Variación en pesos sobrantes. |
| `motivo` | `TEXT` | SÍ | — | Motivo administrativo (si aplica). |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Registro UTC. |

#### 24. `recompensa` (`Loyalty`)
Catálogo de recompensas canjeables vinculadas a un producto comercial.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de recompensa. |
| `producto_id` | `BIGINT` | NO | `FK -> producto(id)` | Producto físico entregado sobre stock regular. |
| `nombre` | `VARCHAR(120)` | NO | — | Nombre visible en catálogo de recompensas. |
| `costo_puntos` | `INTEGER` | NO | `CHECK (costo_puntos > 0)` | Costo en puntos del canje. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Disponibilidad (*soft delete*). |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

#### 25. `canje` (`Loyalty`)
Canje de recompensa sin consumir cupo de ventana ni reprogramación operativa (`RN-22`).
* **Límite configurable (`RN-08`/`RN-22`):** validado atómicamente con `COUNT(*)` contra `configuracion_sistema.max_canjes_activos_cliente` (`1` por defecto) bajo bloqueo `SELECT ... FROM cliente ... FOR UPDATE` (sin índice único fijo `ux_canje_activo_cliente`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del canje. |
| `cliente_id` | `BIGINT` | NO | `FK -> cliente(id)` | Cliente solicitante. |
| `recompensa_id` | `BIGINT` | NO | `FK -> recompensa(id)` | Recompensa solicitada originalmente. |
| `recompensa_entregada_id` | `BIGINT` | SÍ | `FK -> recompensa(id)` | Recompensa entregada si hubo sustitución. |
| `ventana_entrega_id` | `BIGINT` | NO | `FK -> ventana_entrega(id)` | Ventana vigente de entrega. |
| `ventana_original_id` | `BIGINT` | SÍ | `FK -> ventana_entrega(id)` | Ventana previa si fue reprogramado. |
| `codigo_corto` | `VARCHAR(6)` | NO | `UQ` | Código corto de 6 caracteres. |
| `estado_canje` | `VARCHAR(24)` | NO | `CHECK` | `CONFIRMADO`, `ENTREGADO`, `CANCELADO_CLIENTE`, `CANCELADO_ADMIN`, `EXPIRADO`, `REVERTIDO`. |
| `fecha_entrega` | `DATE` | NO | — | Fecha programada vigente. |
| `fecha_original` | `DATE` | SÍ | — | Fecha original antes de reprogramación. |
| `reprogramado` | `BOOLEAN` | NO | `DEFAULT FALSE` | Marca de reprogramación sin penalización. |
| `cantidad` | `INTEGER` | NO | `DEFAULT 1`, `CHECK >= 1` | Cantidad de unidades canjeadas de la recompensa (`RF-96`, `RN-22`). |
| `puntos_descontados` | `INTEGER` | NO | — | Puntos netos descontados al cliente. |
| `cogs_unitario_congelado` | `NUMERIC(10,2)` | NO | — | Costo promedio congelado del producto entregado. |
| `entregado_en` | `TIMESTAMPTZ` | SÍ | `CHECK` | Fecha/hora UTC de entrega efectiva (obligatoria si y solo si `estado_canje = 'ENTREGADO'`, atribución COGS `RN-26`/`RF-108`). |
| `motivo_cierre` | `TEXT` | SÍ | — | Motivo de cancelación o reversa. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

---

### 3.4 Dominio 2: `Schedule` (4 tablas)

#### 26. `horario_dia`
Configuración independiente por día hábil (L–V).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del día. |
| `dia_semana` | `SMALLINT` | NO | `UQ`, `CHECK (dia_semana BETWEEN 1 AND 5)` | `1` = Lunes ... `5` = Viernes (sábado/domingo bloqueados). |
| `hora_apertura` | `TIME` | NO | — | Hora de apertura del día. |
| `hora_cierre` | `TIME` | NO | — | Hora de cierre del día. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Habilitación operativa del día. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 27. `ventana_entrega`
Franjas de entrega dentro de cada `horario_dia`.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de ventana. |
| `horario_dia_id` | `BIGINT` | NO | `FK -> horario_dia(id)` | Día hábil al que pertenece. |
| `nombre` | `VARCHAR(60)` | NO | — | Etiqueta visible (ej. *Receso 1*). |
| `hora_inicio` | `TIME` | NO | — | Inicio de la ventana. |
| `hora_fin` | `TIME` | NO | — | Fin de la ventana. |
| `corte_minutos` | `INTEGER` | NO | `CHECK (corte_minutos >= 0)` | Minutos previos de cierre de recepción. |
| `cupo_maximo` | `INTEGER` | SÍ | `CHECK (cupo_maximo IS NULL OR cupo_maximo > 0)` | Tope configurable de órdenes (`NULL` = sin límite). |
| `activa` | `BOOLEAN` | NO | `DEFAULT TRUE` | Disponibilidad de la ventana. |

#### 28. `dia_inhabil`
Calendario de suspensión de servicio escolar/puentes.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del registro. |
| `fecha` | `DATE` | NO | `UQ` | Fecha inhábil. |
| `motivo` | `TEXT` | NO | — | Motivo mostrado en avisos *in-app* y correos. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Registro UTC. |

#### 29. `pausa_emergencia`
Pausas operativas activadas en el día en curso; suspenden la expiración automática mientras estén activas.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de pausa. |
| `fecha` | `DATE` | NO | — | Fecha operativa afectada. |
| `activa` | `BOOLEAN` | NO | `DEFAULT TRUE` | Indica si la pausa sigue vigente. |
| `motivo` | `TEXT` | NO | — | Explicación operativa. |
| `iniciada_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Inicio UTC. |
| `finalizada_en` | `TIMESTAMPTZ` | SÍ | — | Reanudación UTC. |

---

### 3.5 Dominio 6: `Orders` (3 tablas)

#### 30. `orden`
Órdenes anticipadas (`COMPRA`, `APARTADO`, `PEDIDO`) y `VENTA_DIRECTA` presencial (con o sin `cliente_id`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de orden. |
| `cliente_id` | `BIGINT` | SÍ | `FK -> cliente(id)` | Nulo en venta directa al público general. |
| `orden_origen_id` | `BIGINT` | SÍ | `FK -> orden(id)`, `UQ` parcial | Orden origen cuando nace de un salto `> 1` ventana (`COMPRA -> APARTADO`, `RN-15`). |
| `ventana_entrega_id` | `BIGINT` | SÍ | `FK -> ventana_entrega(id)` | Nulo en venta directa presencial. |
| `ventana_original_id` | `BIGINT` | SÍ | `FK -> ventana_entrega(id)` | Ventana previa si fue reprogramada. |
| `codigo_corto` | `VARCHAR(6)` | NO | `UQ` | Código único de 6 caracteres. |
| `modalidad` | `VARCHAR(20)` | NO | `CHECK` | `VENTA_DIRECTA`, `COMPRA`, `APARTADO`, `PEDIDO`. |
| `estado_orden` | `VARCHAR(24)` | NO | `CHECK` | `CONFIRMADA`, `ENTREGADA`, `CANCELADA_CLIENTE`, `CANCELADA_ADMIN`, `REEMPLAZADA`, `EXPIRADA`, `ANULADA`. |
| `fecha_entrega` | `DATE` | NO | — | Fecha operativa vigente. |
| `fecha_original` | `DATE` | SÍ | — | Fecha original antes de reprogramación. |
| `reprogramada` | `BOOLEAN` | NO | `DEFAULT FALSE` | Permite cancelación sin penalización por contingencia (`RN-06`). |
| `reasignada` | `BOOLEAN` | NO | `DEFAULT FALSE` | Marca de reprogramación operativa por cliente a la siguiente ventana (máx. 1, `RN-15`). |
| `revertida` | `BOOLEAN` | NO | `DEFAULT FALSE` | Marca si fue revertida en el mismo día (`RN-15`). |
| `gracia_hasta` | `TIMESTAMPTZ` | SÍ | — | Ventana de gracia configurable (`gracia_cancelacion_min`, 5 min por defecto) acotada al inicio/entrega. |
| `total_centavos` | `BIGINT` | NO | `CHECK (total_centavos >= 0)` | Total congelado en centavos MXN. |
| `motivo_cierre` | `TEXT` | SÍ | — | Motivo de cancelación, anulación o reversa. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última modificación UTC. |

#### 31. `orden_linea`
Detalle congelado por línea (`1 : 1..N` con `orden`). Separa Regular y Remate del mismo producto.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de línea. |
| `orden_id` | `BIGINT` | NO | `FK -> orden(id)` | Orden propietaria. |
| `producto_id` | `BIGINT` | NO | `FK -> producto(id)` | Producto solicitado originalmente. |
| `producto_entregado_id` | `BIGINT` | SÍ | `FK -> producto(id)` | Producto sustituido al entregar (si aplica). |
| `remate_config_id` | `BIGINT` | SÍ | `FK -> remate_config(id)` | Configuración de remate aplicada (si `es_remate = TRUE`). |
| `cantidad` | `INTEGER` | NO | `CHECK (cantidad > 0)` | Unidades de la línea. |
| `es_remate` | `BOOLEAN` | NO | `DEFAULT FALSE` | Diferencia sub-stock Regular vs. Remate. |
| `bajo_demanda` | `BOOLEAN` | NO | `DEFAULT FALSE` | Indica consumo de `cupo_demanda_dia`. |
| `promocion_aplicada` | `VARCHAR(40)` | SÍ | — | Ej. `2x1`, `2x2500`. |
| `precio_unitario_congelado` | `BIGINT` | NO | — | Precio congelado en centavos MXN. |
| `cogs_unitario_congelado` | `NUMERIC(10,2)` | NO | — | Costo promedio ponderado congelado. |
| `genera_puntos_congelado` | `BOOLEAN` | NO | — | Elegibilidad congelada al confirmar. |
| `tasa_puntos_congelada` | `NUMERIC(10,2)` | NO | — | Tasa vigente congelada al confirmar. |

#### 32. `pago`
Registro financiero único por orden (`1 : 1`, sin abonos parciales por `RN-20`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del pago. |
| `orden_id` | `BIGINT` | NO | `FK -> orden(id)`, `UQ` | Relación `1:1` con `orden`. |
| `estado_pago` | `VARCHAR(24)` | NO | `CHECK` | `PENDIENTE`, `PAGADO`, `FIADO`, `CONDONADO_INCOBRABLE`, `REVERTIDO`. |
| `metodo_pago` | `VARCHAR(24)` | SÍ | `CHECK` | `EFECTIVO`, `TARJETA_TERMINAL`, `TRANSFERENCIA`. |
| `monto_centavos` | `BIGINT` | NO | `CHECK (monto_centavos >= 0)` | Monto total de la orden. |
| `pagado_en` | `TIMESTAMPTZ` | SÍ | — | Fecha contable exacta para ingresos y COGS (`RN-26`). |
| `condonado_en` | `TIMESTAMPTZ` | SÍ | — | Fecha de paso a incobrable. |
| `motivo_condonacion` | `TEXT` | SÍ | — | Justificación de condonación. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

---

### 3.6 Dominio 1: `Inventory` (8 tablas)

#### 33. `categoria`
Agrupación del catálogo comercial.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de categoría. |
| `nombre` | `VARCHAR(80)` | NO | `UQ` | Nombre visible. |
| `orden_visual` | `INTEGER` | NO | `DEFAULT 0` | Orden de despliegue en tienda. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Visibilidad (*soft delete*). |

#### 34. `producto`
Catálogo comercial y existencias regulares/remate. `es_del_dia` opera como lógica interna administrativa (sin insignia pública en UI).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de producto. |
| `categoria_id` | `BIGINT` | NO | `FK -> categoria(id)` | Categoría asignada. |
| `nombre` | `VARCHAR(120)` | NO | `UQ` | Nombre comercial único. |
| `descripcion` | `TEXT` | SÍ | — | Descripción corta en tienda. |
| `imagen_url` | `VARCHAR(255)` | SÍ | — | Ruta `/media/productos/<uuid>.webp`. |
| `precio_regular_centavos` | `BIGINT` | NO | `CHECK (precio_regular_centavos >= 0)` | Precio unitario vigente en centavos MXN. |
| `costo_promedio_ponderado` | `NUMERIC(10,2)` | NO | `DEFAULT 0.00` | Costo promedio ponderado actual. |
| `stock_fisico` | `INTEGER` | NO | `DEFAULT 0`, `CHECK (stock_fisico >= 0)` | Existencia regular física total. |
| `stock_reservado` | `INTEGER` | NO | `DEFAULT 0`, `CHECK (stock_reservado >= 0)` | Unidades comprometidas (`stock_libre = stock_fisico - stock_reservado`). |
| `stock_remate` | `INTEGER` | NO | `DEFAULT 0`, `CHECK (stock_remate >= 0)` | Existencia física en sub-stock de remate. |
| `stock_remate_reservado` | `INTEGER` | NO | `DEFAULT 0`, `CHECK (stock_remate_reservado >= 0)` | Unidades comprometidas en remate. |
| `umbral_stock_bajo` | `INTEGER` | NO | `DEFAULT 0` | Disparador de alerta visual. |
| `es_del_dia` | `BOOLEAN` | NO | `DEFAULT FALSE` | Lógica interna de productos preparados (sobrantes permanecen en `stock_fisico` hasta baja manual). |
| `permite_pedidos_demanda` | `BOOLEAN` | NO | `DEFAULT FALSE` | Habilita pedidos futuros contra `cupo_demanda_dia`. |
| `tope_pedidos_diario` | `INTEGER` | SÍ | `CHECK (tope_pedidos_diario IS NULL OR tope_pedidos_diario > 0)` | Tope diario de producción/capacidad configurable. |
| `genera_puntos` | `BOOLEAN` | NO | `DEFAULT TRUE` | Elegibilidad para acumular puntos. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Baja lógica (*soft delete*). |

#### 35. `remate_config`
Configuraciones de remate por producto.
* **Índice único parcial:** `ux_remate_activo_producto` sobre `(producto_id) WHERE activa = TRUE` (máximo 1 configuración activa por producto según `RN-13`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de remate. |
| `producto_id` | `BIGINT` | NO | `FK -> producto(id)` | Producto en remate. |
| `precio_remate_centavos` | `BIGINT` | NO | `CHECK (precio_remate_centavos >= 0)` | Precio unitario de remate. |
| `promo_tipo` | `VARCHAR(24)` | SÍ | `CHECK` | `NX1` (ej. $2 \times 1$) o `N_POR_PRECIO` (ej. 2 por $\$25$). |
| `promo_cantidad` | `INTEGER` | SÍ | — | Cantidad `N` de la promoción. |
| `promo_precio_centavos` | `BIGINT` | SÍ | — | Precio total del paquete `N_POR_PRECIO`. |
| `activa` | `BOOLEAN` | NO | `DEFAULT TRUE` | Estado de vigencia. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Alta UTC. |

#### 36. `cupo_demanda_dia`
Unidades comprometidas por producto y fecha para pedidos bajo demanda (`UQ(producto_id, fecha)`). Al registrar preparación del día, las reservas se asignan evaluando **`stock_libre` total** (sobrante arrastrado + unidades recién preparadas).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del cupo diario. |
| `producto_id` | `BIGINT` | NO | `FK -> producto(id)`, `UQ(producto_id, fecha)` | Producto bajo demanda. |
| `fecha` | `DATE` | NO | `UQ` compuesta | Fecha de entrega comprometida. |
| `unidades_comprometidas` | `INTEGER` | NO | `DEFAULT 0`, `CHECK (unidades_comprometidas >= 0)` | Unidades ya pedidas para esa fecha. |
| `actualizado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Última actualización UTC. |

#### 37. `insumo`
Insumos vinculados a productos preparados o consumibles menores no vinculados (`RN-11`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del insumo. |
| `nombre` | `VARCHAR(120)` | NO | `UQ` | Nombre del insumo. |
| `unidad_medida` | `VARCHAR(24)` | NO | — | Ej. `pza`, `paquete`, `g`, `ml`. |
| `es_consumible_menor` | `BOOLEAN` | NO | `DEFAULT FALSE` | `TRUE` = solo control/alertas sin COGS. |
| `costo_promedio_ponderado` | `NUMERIC(10,2)` | NO | `DEFAULT 0.00` | Costo promedio para sugerir costo de preparación. |
| `stock_fisico` | `NUMERIC(12,3)` | NO | `DEFAULT 0`, `CHECK (stock_fisico >= 0)` | Existencia actual. |
| `umbral_stock_bajo` | `NUMERIC(12,3)` | NO | `DEFAULT 0` | Disparador de alerta visual. |
| `activo` | `BOOLEAN` | NO | `DEFAULT TRUE` | Baja lógica (*soft delete*). |

#### 38. `producto_insumo`
Vínculo opcional entre un producto preparado y sus insumos (`UQ(producto_id, insumo_id)`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del vínculo. |
| `producto_id` | `BIGINT` | NO | `FK -> producto(id)`, `UQ(producto_id, insumo_id)` | Producto preparado. |
| `insumo_id` | `BIGINT` | NO | `FK -> insumo(id)`, `UQ` compuesta | Insumo vinculado. |
| `cantidad_por_unidad` | `NUMERIC(10,3)` | SÍ | — | Consumo exacto por unidad (si aplica). |
| `rendimiento_estimado` | `NUMERIC(10,2)` | SÍ | — | Unidades estimadas por unidad de insumo (si aplica). |

#### 39. `entrada_surtido`
Agrupación de compras por paquete o *mix* con reparto proporcional de costos (`RN-10`).

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador de entrada. |
| `tipo` | `VARCHAR(16)` | NO | `CHECK (tipo IN ('PAQUETE','MIX'))` | Modalidad de surtido. |
| `costo_total_centavos` | `BIGINT` | NO | `CHECK (costo_total_centavos >= 0)` | Costo total de la compra. |
| `proveedor_nota` | `TEXT` | SÍ | — | Nota operativa opcional. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Registro UTC. |

#### 40. `movimiento_inventario`
Libro mayor inmutable de movimientos (`REVOKE UPDATE, DELETE` para `harrys_app`).
* **Regla XOR:** `(producto_id IS NOT NULL AND insumo_id IS NULL) OR (producto_id IS NULL AND insumo_id IS NOT NULL)` (nunca ambos a la vez).
* `orden_linea_id` y `canje_id` son `FK* [ADP]` escalares sin navegación EF Core.

| Columna | Tipo PostgreSQL | Nulo | Clave / Restricción | Descripción |
| :--- | :--- | :---: | :--- | :--- |
| `id` | `BIGINT` | NO | `PK` | Identificador del movimiento. |
| `producto_id` | `BIGINT` | SÍ | `FK -> producto(id)` | Producto afectado (mutuamente excluyente con `insumo_id`). |
| `insumo_id` | `BIGINT` | SÍ | `FK -> insumo(id)` | Insumo afectado. |
| `orden_linea_id` | `BIGINT` | SÍ | `FK* [ADP] -> orden_linea(id)` | Línea de orden/venta directa origen. |
| `canje_id` | `BIGINT` | SÍ | `FK* [ADP] -> canje(id)` | Canje origen. |
| `entrada_surtido_id` | `BIGINT` | SÍ | `FK -> entrada_surtido(id)` | Entrada paquete/*mix* origen. |
| `tipo` | `VARCHAR(24)` | NO | `CHECK` | `ENTRADA_PAQUETE`, `ENTRADA_MIX`, `PREPARACION_DIA`, `RESERVA`, `LIBERACION`, `VENTA`, `CANJE`, `BAJA_MERMA`, `BAJA_AUTOCONSUMO`, `AJUSTE_FISICO`, `DEVOLUCION`. |
| `sub_stock` | `VARCHAR(16)` | NO | `CHECK (sub_stock IN ('REGULAR','REMATE','INSUMO'))` | Sub-stock afectado. |
| `cantidad_delta` | `NUMERIC(12,3)` | NO | — | Variación positiva o negativa. |
| `costo_unitario` | `NUMERIC(10,2)` | NO | — | Costo unitario aplicado en el momento. |
| `motivo` | `TEXT` | SÍ | — | Motivo obligatorio en bajas/ajustes/anulaciones. |
| `creado_en` | `TIMESTAMPTZ` | NO | `DEFAULT NOW()` | Registro UTC. |

---

## 4. Resumen de Baja ARCO (`PS-28`) por Tabla

| Acción sobre datos | Tablas afectadas |
| :--- | :--- |
| **Eliminación física inmediata** | `cuenta_acceso`, `credencial_totp`, `codigo_recuperacion_totp`, `sesion_2fa`, `sesion_usuario`, `dispositivo_verificado`, `codigo_verificacion` |
| **Anonimización sin PII (conserva integridad contable)** | `usuario` (`activo = FALSE`), `cliente` (`nombre_completo = 'baja-<id>'`, `identificador_escolar = NULL`) |
| **Desvinculación / purga de contenido** | `evento_seguridad` (`cuenta_acceso_id = NULL`), `email_outbox` (`destinatario_email = NULL`, `cuerpo_texto = NULL`) |
| **Sin modificación (solo IDs internos)** | `registro_auditoria`, `orden`, `pago`, `movimiento_fiado`, `movimiento_puntos`, `movimiento_strikes`, `movimiento_inventario` |
