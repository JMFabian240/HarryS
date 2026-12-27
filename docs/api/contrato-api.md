# Contrato de API — Harry´S

| Campo | Detalle |
| :--- | :--- |
| **Paradigma** | REST (HTTP/JSON) — mismo origen detrás de Nginx (`/api/v1/`) |
| **Especificación formal** | [`openapi.yaml`](./openapi.yaml) (OpenAPI `3.1.0` modularizado en `paths/` y `components/`) |
| **Versión del contrato** | `v1.0.0` |
| **Estado** | Revisado (*contract-first*) |
| **Artefactos base** | [Alcance v2.13](../alcance-harrys.md) · [Requisitos Funcionales](../requisitos/requisitos-funcionales.md) · [Requisitos No Funcionales](../requisitos/requisitos-no-funcionales.md) · [Arquitectura v3.7](../arquitectura-harrys.md) · [Política de Seguridad v1.2](../politica-seguridad-harrys.md) · [Modelo de Datos](../modelado-de-datos/modelo-datos.md) |

> **Exclusiones estrictas (Sección 4 del alcance):** este contrato no define ni admite pasarelas de pago en línea, códigos QR ni de barras, OAuth, notificaciones *push* nativas, WhatsApp/SMS, CFDI, correos masivos, operación en sábados/domingos, abonos parciales de fiado, comprobantes por correo para órdenes o canjes ni ruta HTTP para reiniciar el TOTP del `ADMIN`.

---

## 1. Ejemplos Orientados al Consumidor

### Ejemplo 1: Registro universitario con OTP y verificación (`RF-02`, `RF-03`, `PS-13`)
```http
POST /api/v1/auth/registro HTTP/1.1
Content-Type: application/json
X-CSRF-TOKEN: <token-csrf>
X-Request-ID: req-reg-001
```
```json
{
  "username": "ana.garcia",
  "nombre": "Ana García",
  "email": "ana.garcia@uni.edu.mx",
  "telefono": "5512345678",
  "password": "MiPasswordSegura123",
  "acepta_privacidad": true
}
```
Respuesta esperada (`202 Accepted` — idéntica ante registro nuevo, correo existente o teléfono duplicado):
```json
{
  "message": "Si los datos son válidos, te enviamos un código de verificación."
}
```
Posteriormente, el estudiante valida el OTP (`200 OK`, sin abrir sesión ni marcar dispositivo):
```http
POST /api/v1/auth/verificar-otp HTTP/1.1
Content-Type: application/json
X-CSRF-TOKEN: <token-csrf>
```
```json
{
  "email": "ana.garcia@uni.edu.mx",
  "codigo": "482910"
}
```
```json
{
  "correo_verificado": true,
  "message": "Cuenta verificada. Ya puedes iniciar sesión."
}
```

### Ejemplo 2: Inicio de sesión desde dispositivo nuevo + 2FA (`RF-09`, `RF-11`, `PS-42`, `PS-44`)
```http
POST /api/v1/auth/login HTTP/1.1
Content-Type: application/json
X-CSRF-TOKEN: <token-csrf>
```
```json
{
  "identificador": "ana.garcia",
  "password": "MiPasswordSegura123"
}
```
Respuesta (`200 OK`, emite cookie temporal `__Host-harrys_2fa`):
```json
{
  "requiere_segundo_factor": true,
  "metodo": "TOTP",
  "requiere_cambio_password": false,
  "enrolar_totp": false,
  "usuario": null
}
```
Segundo paso (`POST /api/v1/auth/segundo-factor` → `200 OK`, emite `__Host-harrys_session` y `__Host-harrys_device`):
```json
{
  "codigo": "193847",
  "recordar_dispositivo": true
}
```
```json
{
  "usuario": {
    "id": 42,
    "username": "ana.garcia",
    "nombre": "Ana García",
    "rol": "CLIENTE",
    "correo_verificado": true,
    "totp_activo": true
  },
  "requiere_cambio_password": false,
  "dispositivo_recordado": true
}
```

### Ejemplo 3: Confirmar orden con `Idempotency-Key` y conflicto de stock (`RF-63`, `CA-01`)
```http
POST /api/v1/orders HTTP/1.1
Content-Type: application/json
Cookie: __Host-harrys_session=<valor>
X-CSRF-TOKEN: <token-csrf>
Idempotency-Key: 9b1deb4d-3b7d-4bad-9bdd-2b0d7b3dcb6d
```
```json
{
  "ventana_id": 3,
  "fecha_entrega": "2026-12-22",
  "items": [
    { "producto_id": 14, "cantidad": 2, "es_remate": false }
  ]
}
```
Respuesta éxito (`201 Created`, sin comprobante por correo `RN-23`):
```json
{
  "orden_id": 108,
  "codigo_corto": "K7M4XP",
  "modalidad": "COMPRA",
  "estado": "CONFIRMADA",
  "total_centavos": 5000,
  "gracia_hasta": "2026-12-22T09:05:00-06:00"
}
```
Respuesta ante stock agotado (`409 Conflict`):
```json
{
  "code": "STOCK_INSUFICIENTE",
  "message": "No hay suficiente stock libre para completar la orden.",
  "details": { "producto_id": 14, "disponible": 1, "solicitado": 2 }
}
```

### Ejemplo 4: Cobro presencial / venta directa con `Idempotency-Key` (`RF-68`, `RF-74`)
```http
POST /api/v1/admin/ventas-directas HTTP/1.1
Content-Type: application/json
Cookie: __Host-harrys_session=<valor-admin>
X-CSRF-TOKEN: <token-csrf>
Idempotency-Key: 4f8a2b10-5c77-4e0e-8911-2c6f1a09d312
```
```json
{
  "cliente_id": null,
  "items": [
    { "producto_id": 7, "cantidad": 1, "es_remate": false }
  ],
  "tipo": "CONTADO",
  "metodo_pago": "EFECTIVO"
}
```
Respuesta (`201 Created`):
```json
{
  "orden_id": 109,
  "codigo_corto": "H3R9WN",
  "fecha": "2026-12-22T10:15:00-06:00",
  "fecha_entrega": "2026-12-22",
  "ventana_id": null,
  "modalidad": "VENTA_DIRECTA",
  "estado": "ENTREGADA",
  "estado_pago": "PAGADO",
  "total_centavos": 1800,
  "puntos_acreditados": 0,
  "reprogramada": false,
  "gracia_hasta": null,
  "lineas": [
    {
      "producto_id": 7,
      "nombre_producto": "Galletas de avena",
      "cantidad": 1,
      "es_remate": false,
      "precio_unitario_congelado_centavos": 1800
    }
  ]
}
```

### Ejemplo 5: Canje de recompensa (`RF-96`, `RN-22`)
```http
POST /api/v1/canjes HTTP/1.1
Content-Type: application/json
Cookie: __Host-harrys_session=<valor>
X-CSRF-TOKEN: <token-csrf>
```
```json
{
  "recompensa_id": 2,
  "cantidad": 1,
  "ventana_id": 3,
  "fecha_entrega": "2026-12-22"
}
```
Respuesta (`201 Created`, sin comprobante por correo `RN-23`):
```json
{
  "canje_id": 19,
  "codigo_corto": "P5T8QZ",
  "estado_canje": "CONFIRMADO",
  "puntos_descontados": 10
}
```

---

## 2. Resumen de Puntos Finales por Módulo

La especificación completa vive modularizada en [`docs/api/openapi.yaml`](./openapi.yaml) + `docs/api/paths/*.yaml` (rutas canónicas sin barra final; ASP.NET Core normaliza barra final opcional).

| Módulo | Archivo en `paths/` | Endpoints principales | Cobertura `RF` |
| :--- | :--- | :--- | :--- |
| **Health** | `paths/health.yaml` | `GET /api/v1/health` | `RNF-10`, `RNF-43` |
| **Auth** | `paths/auth.yaml` | CSRF, aviso de privacidad, registro OTP, reenvío/corrección/cancelación, login, 2FA, logout, TOTP, dispositivos, recuperación/cambio de clave y correo, perfil, solicitud ARCO | `RF-01`–`RF-24`, `RF-77` |
| **Catálogo** | `paths/catalogo.yaml` | `GET /api/v1/catalogo`, `/estado-tienda`, `/datos-bancarios` | `RF-30`, `RF-31`, `RF-40`, `RF-41` |
| **Orders** | `paths/orders.yaml` | `POST /api/v1/orders`, `GET /activas`, `GET /historial`, `POST /{ordenId}/cancelar` | `RF-62`–`RF-66` |
| **Canjes** | `paths/canjes.yaml` | Resumen de puntos, movimientos, recompensas, canje activo, `POST /api/v1/canjes`, `POST /{canjeId}/cancelar` | `RF-91`, `RF-92`, `RF-96`–`RF-98` |
| **Avisos** | `paths/avisos.yaml` | `GET /api/v1/avisos`, `PATCH /api/v1/avisos/{avisoId}/leer` | `RF-103`, `RF-104` |
| **Admin - Inventario** | `paths/admin-inventario.yaml` | Categorías, productos, imagen WebP (`PUT .../imagen`), insumos, vínculos `ProductoInsumo`, entradas paquete/`MIX`, preparaciones del día, remate (`PUT`/`DELETE`), ajustes, bajas, alertas y movimientos | `RF-42`–`RF-61` |
| **Admin - Horarios** | `paths/admin-horarios.yaml` | Consulta y actualización semanal L–V (`excepcion_viernes_activa`), días inhábiles, activar y finalizar pausa de emergencia | `RF-32`–`RF-37`, `RF-106` |
| **Admin - Orders** | `paths/admin-orders.yaml` | Buscar (órdenes + canjes), editar pre-cobro, cancelar, cobrar (`Idempotency-Key`), revertir mismo día, rescatar expirada | `RF-67`, `RF-71`–`RF-76`, `RF-84` |
| **Admin - Ventas Directas** | `paths/admin-ventas-directas.yaml` | `POST /api/v1/admin/ventas-directas` (`Idempotency-Key`), `POST /{ordenId}/anular` | `RF-68`, `RF-70` |
| **Admin - Fiados** | `paths/admin-fiados.yaml` | Listado paginado, liquidar íntegro, revertir liquidación mismo día, condonar (`CONDONADO_INCOBRABLE`) | `RF-78`, `RF-80`–`RF-82` |
| **Admin - Cuentas y ARCO** | `paths/admin-cuentas.yaml` | Listado, corregir/eliminar pendientes, restablecer clave (`200`), reiniciar TOTP de `CLIENTE` (`204`), límite fiado, ajuste/reinicio semestral de strikes, listar/resolver ARCO | `RF-25`–`RF-27`, `RF-29`, `RF-79`, `RF-87`, `RF-88` |
| **Admin - Recompensas** | `paths/admin-recompensas.yaml` | CRUD recompensas; entregar, sustituir (`RN-24`), cancelar y revertir canjes | `RF-93`–`RF-95`, `RF-99`–`RF-102` |
| **Admin - Reportes** | `paths/admin-reportes.yaml` | Resumen diario, reporte semanal/mensual, ranking de rotación, bitácora paginada (`sort_by` allowlist `PS-18`) | `RF-112`–`RF-114`, `RF-116` |
| **Admin - Configuración** | `paths/admin-configuracion.yaml` | `GET` / `PATCH /api/v1/admin/configuracion` | `RF-39` |
| **Admin - Avisos y Outbox** | `paths/admin-avisos.yaml` | Emitir aviso manual, monitorear `email_outbox` y cuotas SMTP sin cuerpos depurados | `RF-105`, `RF-109` |

### Trazabilidad de `RF` sin endpoint HTTP dedicado

| `RF` | Mecanismo real |
| :--- | :--- |
| `RF-07`, `RF-38`, `RF-83`, `RF-108`, `RF-110`, `RF-111` | Tareas en segundo plano (`BackgroundService` / `OutboxWorker`) evaluadas en `America/Mexico_City`. |
| `RF-28` | Comando CLI exclusivo de servidor (`docker compose exec api ... admin-reset-totp`); prohibido por HTTP (`PS-46`). |
| `RF-69` | Descarte local del borrador de venta directa en la PWA sin invocar la API. |
| `RF-85`, `RF-86`, `RF-89`, `RF-90`, `RF-106`, `RF-107`, `RF-115`, `RF-117`, `RF-118` | Reglas de dominio ejecutadas dentro de las transacciones SQL de los endpoints correspondientes (bloqueo/rehabilitación de strikes, abono/reversa de puntos, reprogramación síncrona, encolado `email_outbox`, inserción inmutable en `registro_auditoria` y `evento_seguridad` con alertas privadas `ADMIN`). |

---

## 3. Autenticación y Autorización

- **Mecanismo (mismo origen, sin CORS):**
  - Cookie de sesión `__Host-harrys_session` (`HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, sin `Domain`, `PS-01`).
  - Cookie parcial 2FA `__Host-harrys_2fa` (`HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`, un solo uso, TTL `10 min`, `PS-44`).
  - Cookie de dispositivo verificado `__Host-harrys_device` (`HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, `PS-42`).
  - Token antiforgery `X-CSRF-TOKEN` (obtenido de `GET /api/v1/auth/csrf`) + validación estricta de `Origin` del propio dominio en todo `POST`, `PUT`, `PATCH` y `DELETE` (`PS-15`).
- **Obtención, rotación y TTL:**
  - `POST /api/v1/auth/login` y `POST /api/v1/auth/cambiar-password` rotan el identificador de sesión (`PS-02`).
  - TTL de sesión (`PS-03`): `CLIENTE` (`7 d` inactividad / `30 d` absolutos), `ADMIN` (`30 min` inactividad / `12 h` absolutos).
  - Máximo de sesiones activas (`PS-04`): `5` para `CLIENTE`, `2` para `ADMIN` (al exceder, se revoca la más antigua).
  - Dispositivo verificado (`PS-42`): `180 d` (`CLIENTE`) / `30 d` (`ADMIN`), renovado hasta un máximo absoluto de `365 d`.
  - Arranque del `ADMIN` sin TOTP (`PS-39`): exige `codigo_arranque` de un solo uso emitido en servidor por CLI `admin-bootstrap` (`12` chars, `15 min`); la sesión restringida solo permite configurar/activar TOTP (`403 TOTP_REQUERIDO` en el resto).
  - Cambio obligatorio de contraseña (`PS-14`, `RF-26`): el login responde **`200`** con `requiere_cambio_password: true` (nunca `403` en login); el resto de rutas protegidas (salvo `cambiar-password` y `logout`) devuelven `403 CAMBIO_PASSWORD_REQUERIDO`.
  - **Precedencia de arranque (`PS-39` > `PS-14`):** cuando el `ADMIN` inicial sembrado entra por primera vez con `totp_activo = false` y `debe_cambiar_password = true`, la sesión restringida de `PS-39` tiene prioridad y permite completar `totp/configurar` y `totp/activar` (y `logout`); una vez activado TOTP y emitida la sesión completa, aplica `PS-14` exigiendo `cambiar-password` antes de operar el resto del panel (evitando *deadlock*).
- **Autorización y anti-IDOR:**
  - `FallbackPolicy` autenticada por defecto y política `AdminOnly` en `/api/v1/admin/*` (`RNF-29`).
  - Aislamiento estricto por usuario propietario en consultas/mutaciones de `CLIENTE` (devuelve `404` anti-IDOR ante recursos ajenos).
  - Proyección explícita de DTOs (`PS-16`): el servidor ignora o rechaza `usuario_id`, `rol`, precios, totales o puntos enviados por el cliente y revalida `es_remate` contra la configuración vigente.
  - Acciones sensibles `POST /api/v1/admin/cuentas/{cuentaId}/restablecer-password` y `reiniciar-totp` exigen identidad presencial, motivo y TOTP vigente del `ADMIN` (solo para cuentas `CLIENTE`, nunca se persiste el código TOTP, `PS-46`).
- **Contrato observable anti-enumeración (`PS-13`):**
  - `POST /api/v1/auth/registro`: conserva `400 DOMINIO_CORREO_INVALIDO` y `409 USUARIO_NO_DISPONIBLE`; en datos nuevos, correo existente (aviso al titular) o teléfono duplicado (supresión silenciosa) devuelve `202` genérico con tiempo equivalente.
  - `POST /api/v1/auth/verificar-otp`: `200` solo al activar con código válido (sin abrir sesión); fallos `1..5` (inexistente, ya verificada, inválido o expirado) devuelven `400` genérico indistinguible; tras el 5.º fallo devuelven `429` + `Retry-After`.
  - `reenviar-otp`, `corregir-correo` y `recuperar-password`: `200` genérico y tiempo equivalente, respetando límites públicos (`429` + `Retry-After`) con contadores reales o sombra.

---

## 4. Convenciones Transversales

- **Idempotencia:** `PUT` es idempotente por diseño (`imagen`, `insumos`, `remate`, `horarios/semana`). Las operaciones críticas `POST /api/v1/orders`, `POST /api/v1/admin/ventas-directas`, `POST /api/v1/admin/orders/{ordenId}/cobrar` y `POST /api/v1/admin/orders/entregar-lote` aceptan la cabecera `Idempotency-Key` (UUID v4, única por usuario y endpoint, vigencia `24 h`); reutilizarla con un cuerpo distinto devuelve `422`.
- **Semántica `PATCH`:** JSON Merge Patch (RFC 7396); los campos omitidos no se modifican, y `null` explícito limpia campos anulables (ej. `limite_fiado_centavos: null` restaura el límite general).
- **Operaciones asíncronas:** `POST /api/v1/auth/registro` devuelve `202 Accepted` encolando el OTP en `email_outbox` dentro de la misma transacción SQL (`RN-27`); el despacho SMTP ocurre en `OutboxWorker` (`15–30 s`, prioridad `P1 > P2`, reserva `SMTP__P1_RESERVE`, *lease* anti-duplicado).
- **Paginación, filtrado y ordenamiento:** `page` (defecto `1`, mín. `1`) y `page_size` (defecto `20`, mín. `1`, máx. `100`), devolviendo `{ items, total, page, page_size }`. Los filtros y ordenamientos Dapper (`reportes/auditoria`) validan estrictamente listas blancas (`PS-18`).
- **Caché y modo offline PWA:** todas las respuestas autenticadas emiten `Cache-Control: private, no-store` (`PS-23`). El catálogo público, órdenes activas y canje activo incluyen `actualizado_en` para que la PWA muestre *"Actualizado el [fecha y hora]"* en modo solo lectura offline (`RF-41`, `RF-64`, `RF-97`).
- **Trazabilidad:** la API propaga o genera `X-Request-ID` en respuestas y lo registra en logs estructurados Serilog JSON sin PII ni secretos (`PS-26`).
- **Formatos y moneda:** fechas en **ISO 8601** con desplazamiento de `America/Mexico_City` (persistencia UTC). Todo importe monetario usa enteros `int64` en centavos con sufijo `_centavos` (`PS-17`), nunca punto flotante.
- **Desacoplamiento de persistencia:** los esquemas OpenAPI modelan DTOs de negocio (`components/schemas/*.yaml`) reutilizados mediante `$ref`; no exponen tablas físicas, hashes de contraseñas/tokens, secretos TOTP ni cuerpos `P1` ya depurados.

---

## 5. Límites de Velocidad y Cuotas

Todos los límites de aplicación se aplican mediante ASP.NET Core `RateLimiter` (`PS-33`), priorizando claves por cuenta/identificador (o contadores sombra) para no bloquear al NAT compartido del campus. Nginx añade protección perimetral previa (`PS-35`).

| Grupo | Endpoints | Límite principal (cuenta / identificador) | Tope por IP | Comportamiento al exceder |
| :--- | :--- | :--- | :--- | :--- |
| Inicio de sesión | `POST /api/v1/auth/login` | `5` fallos / `15 min` por `(IP, identificador)` sin cookie de dispositivo, o por cuenta con ella (`PS-07`) | `60 / min` | `429` + `Retry-After` (o `401` genérico con tiempo equivalente) |
| Segundo factor | `POST /api/v1/auth/segundo-factor` | `5` fallos por cuenta entre sesiones parciales (`PS-44`) | `60 / min` | `429` + `Retry-After` (invalida desafío) |
| Registro | `POST /api/v1/auth/registro` | `3 / h` por correo y `3 / h` por teléfono (reales o sombra) + techo `40 %` diario anónimo (`PS-34`) | `60 / h` | `429` + `Retry-After` |
| Verificación OTP | `POST /api/v1/auth/verificar-otp` | `5` fallos por código/desafío real o sombra (`PS-10`) | `60 / min` | `429` + `Retry-After` |
| Reenvío y corrección OTP | `reenviar-otp`, `corregir-correo` | `60 s` *cooldown* y `5` envíos/día compartidos (`PS-11`) + techo `40 %` (`PS-34`) | `60 / h` | `429` + `Retry-After` |
| Cancelación de registro | `DELETE /api/v1/auth/registro/cancelar` | `5` fallos / `15 min` por correo normalizado (`PS-33`, protege verificación Argon2id) | `60 / h` | `429` + `Retry-After` |
| Recuperación de clave | `recuperar-password`, `restablecer-password` | `3 / h` por correo normalizado (`PS-12`) | `30 / h` | `429` + `Retry-After` |
| Lectura pública | `GET /api/v1/catalogo*`, `/avisos` | Sin límite por cuenta (cacheable) | `300 / min` | `429` + `Retry-After` |
| Lectura del cliente | `GET` perfil, órdenes, puntos, canjes, dispositivos | `120 / min` por cuenta | — | `429` + `Retry-After` |
| Operaciones del cliente | `POST /api/v1/orders`, `POST /api/v1/orders/{ordenId}/reasignar`, `POST /api/v1/canjes`, cancelaciones | `1` petición simultánea (`PS-37`) y `20 / min` por cuenta | — | `429` + `Retry-After` |
| Cambios de cuenta | Clave, correo, TOTP, dispositivos, ARCO | `10 / h` por cuenta | — | `429` + `Retry-After` |
| Administración | `/api/v1/admin/*` | `600 / min` por cuenta | — | `429` + `Retry-After` |
| Subida de imágenes | `PUT .../productos/{productoId}/imagen` | `30 / min` por cuenta | Nginx `2 / s` (`PS-35`) | `429` + `Retry-After` |

**Visibilidad de consumo:** el administrador supervisa el uso diario/mensual de cada proveedor SMTP y los estados de `email_outbox` en `GET /api/v1/admin/avisos/outbox`, recibiendo aviso *in-app* al alcanzar el `80 %` de capacidad diaria de la cadena o el `40 %` anónimo (`PS-34`).

---

## 6. Catálogo de Errores

Sobre JSON uniforme para todo `4xx` / `5xx`:

```json
{
  "code": "CODIGO_ESTABLE",
  "message": "Explicación clara para la persona usuaria.",
  "details": {}
}
```

| Código estable | Estado HTTP | Explicación legible | Condición causante |
| :--- | :---: | :--- | :--- |
| `DOMINIO_CORREO_INVALIDO` | `400` | El dominio del correo no existe o no recibe correos. | Validación DNS/MX en registro, corrección o cambio de correo. |
| `VALIDACION_INVALIDA` | `400` | Datos de entrada inválidos o fuera de rango. | DTO inválido, política `PS-06`/`PS-14`, fin de semana o motivo vacío. |
| `OTP_INVALIDO` | `400` | No fue posible verificar el código. | Fallos `1..5` uniformes en `POST /api/v1/auth/verificar-otp` (`PS-13d`). |
| `CODIGO_2FA_INVALIDO` | `400` | Código de segundo factor inválido o expirado. | TOTP, respaldo o OTP de dispositivo inválido en `segundo-factor`. |
| `CREDENCIALES_INVALIDAS` | `401` | Identificador o contraseña incorrectos. | Fallo de autenticación uniforme (`PS-08`). |
| `SESION_REQUERIDA` | `401` | Debes iniciar sesión para continuar. | Cookie `__Host-harrys_session` o `__Host-harrys_2fa` ausente/expirada. |
| `CUENTA_NO_VERIFICADA` | `403` | Debes verificar tu correo antes de iniciar sesión. | Login con contraseña válida pero `correo_verificado = false` (`PS-08`). |
| `CAMBIO_PASSWORD_REQUERIDO` | `403` | Debes cambiar tu contraseña antes de continuar. | Endpoints distintos de `cambiar-password` y `logout` mientras `debe_cambiar_password = true`. |
| `TOTP_REQUERIDO` | `403` | Debes configurar y activar TOTP para operar. | `ADMIN` en sesión restringida de arranque (`PS-39`). |
| `ACCESO_DENEGADO` | `403` | No tienes permisos para ejecutar esta operación. | Rol insuficiente o validación CSRF/`Origin` fallida (`PS-15`). |
| `RECURSO_NO_ENCONTRADO` | `404` | El recurso no existe o no pertenece a tu cuenta. | ID inexistente o protección anti-IDOR. |
| `USUARIO_NO_DISPONIBLE` | `409` | El nombre de usuario ya está ocupado. | Colisión de `username` en `POST /api/v1/auth/registro` (`PS-13a`). |
| `TOTP_YA_ACTIVO` | `409` | La cuenta ya tiene TOTP activo. | `POST /api/v1/auth/totp/configurar` con TOTP habilitado (`PS-51`). |
| `STOCK_INSUFICIENTE` | `409` | No hay suficiente stock libre para completar la operación. | Orden, venta directa o canje sin existencias libres (`CA-01`). |
| `STOCK_INSUFICIENTE_RESCATE` | `409` | No hay stock libre suficiente para rescatar la orden expirada. | `POST /api/v1/admin/orders/{ordenId}/rescatar` (`RF-84`). |
| `CUPO_LLENO` | `409` | El cupo de la ventana o del día está completo. | Límite de ventana o `cupo_demanda_dia` agotado. |
| `FUERA_DE_CORTE` | `409` | La ventana seleccionada ya cerró recepción. | Confirmación después de la hora de corte o en pausa/inhábil. |
| `MODALIDAD_BLOQUEADA` | `409` | La modalidad solicitada está bloqueada por strikes. | Cliente bloqueado en `COMPRAS` o `APARTADOS_PEDIDOS` (`RN-17`). |
| `TOPE_UNIDADES` | `409` | Excediste el máximo de unidades permitido por producto en la app. | Suma Regular + Remate supera `max_unidades_por_producto_app` (`RN-07`). |
| `CANCELACION_FUERA_DE_PLAZO` | `409` | La orden ya no puede cancelarse sin strike. | Fuera de límite previo, gracia y sin reprogramación (`RF-66`). |
| `TOPE_FIADO_EXCEDIDO` | `409` | El adeudo supera el límite de fiado vigente del cliente. | Cobro o venta directa `FIADO` sobre el tope en centavos (`RN-20`). |
| `FIADO_NO_PERMITIDO` | `409` | El fiado no está habilitado para esta venta. | Público general o `fiado_general_activo = false` / límite `0`. |
| `FUERA_DE_VENTANA_MISMO_DIA` | `409` | Solo se permiten anulaciones o reversas el mismo día operativo. | Fecha distinta al día actual en `America/Mexico_City` (`RN-15`). |
| `CANJE_ACTIVO` | `409` | Ya alcanzaste el máximo de canjes activos simultáneos permitido. | Violación de `max_canjes_activos_cliente` (`1` por defecto, editable en `configuracion_sistema`, `RN-08`/`RN-22`). |
| `SALDO_INSUFICIENTE` | `409` | Tu saldo de puntos no alcanza para esta operación. | Creación de canje o sustitución a mayor costo (`RN-24`). |
| `BAJA_BLOQUEADA` | `409` | No es posible dar de baja la cuenta con operaciones o saldos pendientes. | Órdenes/canjes activos, adeudo fiado o saldo negativo de puntos (`RF-24`, `RF-29`). |
| `OCUPADO_REINTENTAR` | `409` | El sistema está procesando una solicitud concurrente; intenta de nuevo. | Expiración de `lock_timeout = 2 s` en PostgreSQL (`RNF-11`). |
| `IDEMPOTENCY_KEY_REUTILIZADA` | `422` | La clave `Idempotency-Key` ya se usó con un cuerpo diferente. | Reuso incompatible dentro de `24 h` (`S-12`). |
| `LIMITE_EXCEDIDO` | `429` | Demasiadas solicitudes; espera antes de reintentar. | Límite de tasa, bloqueo `PS-07`/`PS-10` o techo `PS-34` (+ `Retry-After`). |
| `SERVICIO_NO_DISPONIBLE` | `503` | Servicio temporalmente no disponible. | Falla de conectividad con PostgreSQL en `GET /api/v1/health`. |
| `ERROR_INTERNO` | `500` | Ocurrió un error inesperado al procesar la solicitud. | Excepción no controlada registrada en logs estructurados sin exponer detalles internos (`PS-26`). |

---

## 7. Política de Versionado y Evolución

- **Estrategia:** versionado explícito en la ruta URI (`/api/v1/...`).
- **Cambios compatibles (aditivos, sin cambiar `/v1/`):** agregar endpoints nuevos, parámetros de consulta opcionales, campos opcionales en respuestas o códigos de error nuevos documentados.
- **Cambios incompatibles (*breaking changes*, exigen `/api/v2/`):** eliminar/renombrar rutas o campos, volver obligatorio un campo antes opcional, cambiar el tipo/formato de un campo (ej. `_centavos`), alterar valores de `enum` existentes o modificar la semántica de códigos HTTP.
- **Obsolescencia y notificación:** ante una versión `/v2/`, `/v1/` permanece operativa durante una ventana mínima acordada de transición emitiendo cabeceras `Deprecation` y `Sunset` y publicando aviso en el centro de avisos de la PWA.

---

## 8. Expectativas de Nivel de Servicio (SLO Interno)

| Indicador | Objetivo | Alcance / Condición | Verificación / Fuente |
| :--- | :--- | :--- | :--- |
| Disponibilidad | `>= 99 %` | Horario hábil L–V (`America/Mexico_City`) | `GET /api/v1/health` (`RNF-10`) |
| Latencia catálogo (`p95`) | `< 250 ms` | `GET /api/v1/catalogo` contra PostgreSQL 18 | Prueba de carga (`RNF-01`) |
| Latencia venta directa (`p95`) | `< 300 ms` | `POST /api/v1/admin/ventas-directas` | Prueba de endpoint (`RNF-02`) |
| Sobreventas concurrentes | `0 %` | Confirmaciones simultáneas (`lock_timeout = 2 s`) | `Task.WhenAll` (`CA-01`, `RNF-11`) |
| Resiliencia ante fallo SMTP | `0` bloqueos | Ventas, cobros y entregas presenciales | `FakeEmailSender` (`RN-27`, `RNF-17`) |
| Recuperación (`RPO` / `RTO`) | `<= 24 h` / `<= 2 h` | Respaldos diarios cifrados con `age` | Prueba mensual `pg_restore` (`RNF-19`) |

---

## 9. Verificación *Contract-First* (Antes de Programar)

- [x] Los 5 artefactos previos existen y están vigentes (`alcance`, `RF`/`RNF`, `arquitectura`, `politica-seguridad`, `modelo-datos`/UML).
- [x] Especificación OpenAPI `3.1.0` modularizada en `docs/api/openapi.yaml`, `docs/api/paths/*.yaml` y `docs/api/components/**` con todas las `$ref` relativas verificadas.
- [x] Trazabilidad completa de `RF-01`–`RF-118` (endpoints HTTP y tabla explícita de RFs internos/CLI/PWA).
- [x] Todos los campos monetarios `*_centavos` tipados como `integer` (`int64`), sin punto flotante.
- [x] Ninguna tabla física interna, hash, secreto TOTP ni funcionalidad excluida (Sección 4) queda expuesta en rutas o esquemas.
- [x] Recorrido de consumidor completado con 5 ejemplos reales en la Sección 1, cubriendo anti-enumeración (`PS-13`), 2FA (`PS-44`), `Idempotency-Key`, `409` y códigos cortos (`RN-23`).
