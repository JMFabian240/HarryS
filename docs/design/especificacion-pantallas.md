# Especificación de Pantallas y Estados — Harry´S (v2.13)

Guía funcional de vistas, rutas, estados obligatorios y ajustes `v2.13` para implementar el frontend en Vue 3 (`frontend/src/`) sin depender únicamente de los mockups estáticos.

- **Sistema visual normativo:** [DESIGN.md](../../DESIGN.md) y sidecar [.impeccable/design.json](../../.impeccable/design.json).
- **Artboards base (Modo claro Gipsy Danger):** [05-admin-gipsy-claro.html](./mockups/harrys-gipsy/05-admin-gipsy-claro.html) y [06-tienda-gipsy-claro.html](./mockups/harrys-gipsy/06-tienda-gipsy-claro.html).
- **Contrato de API:** [docs/api/openapi.yaml](../api/openapi.yaml) y [docs/api/contrato-api.md](../api/contrato-api.md).
- **Alcance y reglas de negocio:** [docs/alcance-harrys.md](../alcance-harrys.md) (`v2.13`).

---

## 1. Reglas Transversales de UI

1. **Responsive y PWA:** Todas las vistas operan desde `360px` sin desbordamiento horizontal; el panel administrativo (`/admin/*`) se carga en *chunk* diferido (*lazy-loaded*) separado de la tienda pública.
2. **Zona horaria y moneda:** Horarios, cortes, ventanas y vencimientos se evalúan en `America/Mexico_City`. Todo importe usa `Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })`.
3. **Estados obligatorios en toda vista con datos remotos:**
   - **Cargando:** Esqueleto o indicador sobre placa oscura sin saltos de layout (*CLS*).
   - **Vacío:** Mensaje claro con siguiente acción permitida (ej. *"Sin órdenes confirmadas para esta ventana"*).
   - **Error:** Mensaje legible del `ProblemDetails` + acción de reintento; nunca ocultar fallos ni usar `v-html`.
   - **Sin conexión (PWA):** Permitir **solo** consulta de catálogo en caché y comprobantes/códigos cortos activos, mostrando la franja `strip.offline` con la leyenda obligatoria *"Actualizado el [fecha y hora]"* y deshabilitando mutaciones (crear, cancelar, reasignar o canjear).
4. **Exclusiones estrictas (`alcance-harrys.md` §4):** No renderizar pasarelas de pago en línea, códigos QR o de barras, inicio con OAuth, suscripciones push, WhatsApp/SMS, facturación CFDI ni selector de múltiples administradores.

---

## 2. Superficie Tienda (Cliente — Desktop y PWA)

Navegación Desktop (`topbar`): **Catálogo · Remate · Recompensas · Mis órdenes** + acceso a **Mi cuenta** (avatar).  
Navegación PWA (`bnav`, 5 destinos): **Tienda · Remate · Canjes · Órdenes · Cuenta**.

| Vista / Ruta | Base visual | Entrega | Endpoints principales | Acciones y reglas clave (`v2.13`) |
| :--- | :--- | :--- | :--- | :--- |
| **Acceso / Registro / OTP / 2FA**<br>`/login`, `/registro`, `/verificar-2fa` | Misma gramática `.plate.hud` sobre hueso | E1 | `paths/auth.yaml` | Registro con OTP por correo, recuperación de contraseña, verificación TOTP en dispositivo nuevo y códigos de recuperación (`PS-01..PS-16`). |
| **Catálogo y Carrito**<br>`/` | `T1`, `M1` (`06`) | E1 (lectura) / E2 (ordenar) | `paths/catalogo.yaml`, `paths/orders.yaml` | Abanico interactivo (lateral centra, central agrega `1` pieza hasta tope `5` por producto, `RN-07`), filtros por categoría, búsqueda, avisos operativos y selector de ventana del día (sin límite de cupo cuando `cupo_maximo` es `null`). Bloquea orden si hay pausa de emergencia o límite `max_ordenes_activas_cliente` alcanzado (`RN-08`). |
| **Remate**<br>`/remate` | Derivada de `T1`/`M1` con chips `amber` | E1 / E2 | `paths/catalogo.yaml` | Productos con lote en remate y precio promocional visible junto al stock disponible (`RN-12`). |
| **Mis Órdenes y Comprobante**<br>`/ordenes`, `/ordenes/:id` | `T2`, `M2` (`06`) | E2 | `paths/orders.yaml` | Código corto a gran escala, ventana asignada, **cuenta regresiva de expiración** (`ventana.hora_fin + expiracion_ventana_min` en ventanas intermedias; `hora_cierre + expiracion_horas` en última ventana, `RN-16`), nota de que puede recogerse de forma anticipada, **botón Cancelar** y **modal Reasignar** (`v2.13`). |
| **Recompensas y Canjes**<br>`/recompensas` | `M3` (`06`) | E3 | `paths/canjes.yaml` | Saldo de puntos en `ptsbar`, listado de recompensas (atenuadas las que superan el saldo), límite editable `max_canjes_activos_cliente` (`RN-22`), comprobante de canje con misma regla de expiración (`RN-16`, sin strike). **Sin botón de reasignación** (canjes excluidos). |
| **Mi Cuenta y ARCO**<br>`/cuenta` | `T3` (`06`) | E1 / E2 / E3 | `paths/auth.yaml` | Perfil, cambio de correo con OTP (`CAMBIO_CORREO`), dispositivos verificados, historial de órdenes/puntos, contador de strikes y bloqueos (`RN-17`), y envío de solicitud ARCO (`PS-45`). |
| **Modo Sin Conexión**<br>Banner global + vista `/offline` | `M4` (`06`) | E2 | Caché Workbox | Catálogo en solo lectura y códigos cortos activos con *"Actualizado el [fecha y hora]"*. |

### Deltas `v2.13` sobre el mockup `06-tienda-gipsy-claro.html`
- **Modal de Reasignación de Orden (`T2`/`M2`):** Disponible solo para el **cliente** en órdenes `CONFIRMADA` no expiradas y con `reasignada = false` (`POST /api/v1/orders/{ordenId}/reasignar`):
  - **Siguiente ventana inmediata:** Reasigna en sitio (`reasignada = true`, `0` strikes).
  - **Salto de `> 1` ventana:** Muestra aviso explícito de que la orden actual cerrará como **`REEMPLAZADA`** (sin strike ni liberación de stock) y se generará un nuevo **`APARTADO`** vinculado (`orden_origen_id`); deshabilita la opción si `APARTADOS_PEDIDOS` está bloqueado por strikes.
- **Sin cupo por ventana por defecto:** Ocultar medidores de *"lugares restantes en ventana"* cuando `cupo_maximo === null`.
- **Expiración por ventana:** Mostrar la hora límite exacta de expiración calculada por el servidor en `America/Mexico_City`.

---

## 3. Superficie Panel Administrativo (Admin Único — Desktop y PWA)

Navegación Desktop (`topbar`): **Operación · Órdenes · Venta directa · Inventario · Remate · Finanzas · Cuentas · Más** (Horarios, Configuración, Avisos, Recompensas, Fiados).  
Navegación PWA (`bnav`, 5 destinos): **Operación · Cobro · Venta · Finanzas · Más**.

| Vista / Ruta | Base visual | Entrega | Endpoints principales | Acciones y reglas clave (`v2.13`) |
| :--- | :--- | :--- | :--- | :--- |
| **Operación del Día**<br>`/admin/operacion` | `A1`, `AM1` (`05`) | E1 / E2 | `paths/admin-orders.yaml`, `paths/admin-horarios.yaml` | KPIs del día, tabla de entregas por ventana (destacando ventana actual), **entrega anticipada** permitida para cualquier `CONFIRMADA`, botón **Pausa de emergencia** (`danger-outline`), botón **Entregar lote** (`v2.13`) y panel lateral de ventanas. |
| **Detalle / Cobro y Entrega**<br>`/admin/ordenes`, modal `AM2` | `AM2` (`05`) | E2 | `paths/admin-orders.yaml` | Búsqueda por código corto, selección de método (`EFECTIVO`, `TRANSFERENCIA`, `FIADO`), confirmación idempotente (`Idempotency-Key`), cancelación admin, reversa del mismo día (`CA-09`) y rescate same-day (`EXPIRADA -> ENTREGADA`, revierte strike). |
| **Venta Directa**<br>`/admin/venta-directa` | `A2`, `AM3` (`05`) | E1 | `paths/admin-ventas-directas.yaml` | Grilla táctil de productos con stock en vivo, carrito lateral sobre `void-console`, cliente opcional (para puntos o fiado), selector de método de pago y barra de cobro con franja `.hazard`. |
| **Inventario y Stock**<br>`/admin/inventario` | `A3` (`05`) | E1 | `paths/admin-inventario.yaml` | Pestañas de Productos / Insumos / Movimientos, registro de entradas de surtido (costo promedio ponderado), ajustes con motivo y alertas de stock bajo. |
| **Remate**<br>`/admin/remate` | Derivada de `A3` | E1 | `paths/admin-inventario.yaml` | Alta, edición y cierre de lotes en remate (`RN-12`). |
| **Horarios y Contingencia**<br>`/admin/horarios` | Derivada de `A1` | E1 / E2 | `paths/admin-horarios.yaml` | Horarios L–V, ventanas de entrega (`cupo_maximo` opcional), días inhábiles y pausa de emergencia. |
| **Configuración del Sistema**<br>`/admin/configuracion` | Derivada de `A3` | E1 | `paths/admin-configuracion.yaml` | Edición de `expiracion_ventana_min` (`5..120`, default `15`), `expiracion_horas` (`1.0..2.0`), `max_ordenes_activas_cliente` (`2`), `max_canjes_activos_cliente` (`1`), parámetros de strikes/fiado y **botón Restablecer valores de fábrica** (`v2.13`). |
| **Finanzas y Reportes**<br>`/admin/finanzas` | `A4`, `AM4` (`05`) | E3 | `paths/admin-reportes.yaml` | Estado de resultados (ingresos, COGS, ganancia real), desglose por método de pago, ranking de productos y exportación. |
| **Cuentas, Fiados, Recompensas y Avisos**<br>`/admin/cuentas`, `/admin/fiados`, `/admin/recompensas`, `/admin/avisos` | Derivadas de `A1`/`A3` | E2 / E3 | `paths/admin-cuentas.yaml`, `paths/admin-fiados.yaml`, `paths/admin-recompensas.yaml`, `paths/admin-avisos.yaml` | Gestión de clientes, strikes, excepciones de fiado, abonos, catálogo de recompensas, entrega de canjes, avisos públicos y solicitudes ARCO. |

### Deltas `v2.13` sobre el mockup `05-admin-gipsy-claro.html`
- **Modal Entregar Lote por Ventana (`A1`/`AM1`):** Botón en cabecera de ventana que abre checklist con todas las órdenes `CONFIRMADA` de esa ventana, método de pago por defecto + *override* por fila (incluyendo `FIADO`), envío idempotente (`POST /api/v1/admin/orders/entregar-lote`) y resumen final `{ entregadas, omitidas, errores[] }`.
- **Restablecer Configuración (`/admin/configuracion`):** Botón con confirmación explícita (`POST /api/v1/admin/configuracion/restablecer`) indicando claramente que **solo** restaura `configuracion_sistema` (`id = 1`) y nunca modifica horarios L–V ni precios/COGS históricos.
- **Estado `REEMPLAZADA`:** Chip neutro/informativo en tablas de órdenes con referencia clicable a la nueva orden de apartado generada.

---

## 4. Orden de Implementación Sugerido en `frontend/src/`

1. **Base compartida:** Tokens semánticos `@theme` en `frontend/src/app/style.css` + primitivas reutilizables (`BaseButton`, `ArmorPlate`, `StatusTag`, `SearchInput`, `PowerMeter`, `AppShell`).
2. **Entrega 1 (Operar):** Auth/Login + Catálogo público (`T1`/`M1`) + Admin Inventario (`A3`), Venta Directa (`A2`/`AM3`), Horarios y Configuración.
3. **Entrega 2 (Ordenar):** Carrito + Órdenes/Comprobante (`T2`/`M2`) con modal Reasignar + Admin Operación (`A1`/`AM1`) con modal Entregar Lote + Workbox offline (`M4`).
4. **Entrega 3 (Fidelizar):** Recompensas/Canjes (`M3`), Mi Cuenta/ARCO (`T3`), Fiados y Finanzas (`A4`/`AM4`).
