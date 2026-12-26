# Plan de Pruebas — Harry´S (Web App + PWA)

> **Fuentes de verdad:** [Alcance v2.13](./alcance-harrys.md) · [Requisitos Funcionales](./requisitos/requisitos-funcionales.md) · [Requisitos No Funcionales](./requisitos/requisitos-no-funcionales.md) · [Arquitectura v3.7](./arquitectura-harrys.md) · [Política de Seguridad v1.2](./politica-seguridad-harrys.md) · [Stack Tecnológico v1.7](./stack-tecnologico-harrys.md) · [Contrato de API](./api/contrato-api.md) · [DDL PostgreSQL](./modelado-de-datos/esquema-referencia-postgresql.sql)

---

## 1. Propósito, Estrategia y Pirámide de Pruebas

Este documento define la estrategia y la matriz de verificación automatizada y manual de **Harry´S** para las tres entregas incrementales (**Entrega 1: Operar**, **Entrega 2: Ordenar**, **Entrega 3: Fidelizar**). Toda prueba se ejecuta sobre comportamiento observable a través de contratos públicos o servicios de dominio, evitando *mocks* de base de datos en reglas transaccionales críticas.

| Nivel | Herramienta / Entorno | Alcance en Harry´S | Frecuencia |
| :--- | :--- | :--- | :--- |
| **Estático y Arquitectura** | `dotnet format`, Roslyn (`<TreatWarningsAsErrors>`), `NetArchTest.Rules`, `vue-tsc --noEmit`, `ESLint` (`vue/no-v-html`), `Prettier` | Tipado estricto, estilo, nulabilidad, prevención XSS en plantillas y grafo acíclico ADP (`Reports -> Orders -> Dominio -> Base`, `RNF-40`, `RNF-41`). | Cada PR / antes de commit |
| **Unitarias de Dominio (Backend)** | `xUnit v3` (`Harrys.Tests`) + `FakeTimeProvider` | Fórmulas puras en `decimal`/centavos (`int64`): costo promedio ponderado (`RN-10`), promociones de remate (`RN-13`), sobrantes y puntos negativos (`RN-15`, `RN-21`), clasificación de ventanas (`RN-03`), máquinas de estado (`SM01`–`SM06`), generador Base32 sin `0/O/1/I` (`RN-23`) y validadores `FluentValidation`. | Cada PR / local |
| **Integración y Concurrencia (Backend)** | `WebApplicationFactory` + **PostgreSQL 18 real** (Docker) + `FakeTimeProvider` + `FakeEmailSender` / **Mailpit** | Endpoints `/api/v1/` completos, transacciones ACID, jerarquía `FOR UPDATE` (`Task.WhenAll`), `Idempotency-Key`, `OutboxWorker` (`SKIP LOCKED`), RBAC/anti-IDOR, permisos SQL (`harrys_app` vs `harrys_owner`), Dapper COGS (`RN-26`) y `CA-01`–`CA-09`. | Cada PR / CI |
| **Componentes y Stores (Frontend)** | `Vitest` + `@vue/test-utils` + `jsdom` | Carrito mixto Regular + Remate, tope por producto (`5` por defecto), aritmética entera en centavos (`Intl.NumberFormat('es-MX')`), avisos *in-app*, alertas preventivas (`RNF-39`) y estado offline. | Cada PR / CI |
| **Extremo a Extremo (E2E) y PWA** | `@playwright/test` + Mailpit + Nginx/Docker | Flujos críticos completos en viewports `360 px` y escritorio: registro OTP en Mailpit, orden anticipada, venta directa, anulación del mismo día, canje, modo offline Workbox y cabeceras CSP/caché (`Entrega 3`). | Cierre de Entrega 3 / release |
| **Seguridad e Infraestructura** | `dotnet list package --vulnerable`, `npm audit --audit-level=high`, `Trivy`, `nginx -t`, prueba mensual `pg_restore` | Vulnerabilidades de dependencias e imágenes Docker, endurecimiento de contenedores (`read_only`, `noexec`, `cap_drop`) y recuperación ante desastres (`RPO <= 24 h`, `RTO <= 2 h`, `RNF-19`, `RNF-34`). | CI y rutina mensual |

### Reglas de Aislamiento y Determinismo

* **Reloj determinista:** Prohibido usar `DateTime.UtcNow` o `Task.Delay` para probar reglas de horario, corte, gracia (`5 min`), expiración (`1–2 h`) o depuración (`24–48 h`). Todo se inyecta con `System.TimeProvider` evaluado en `America/Mexico_City` (`RNF-16`).
* **Fronteras externas encapsuladas:** Solo se sustituyen las 3 interfaces *Adapter* definidas en arquitectura (`IEmailSender`, `IDnsMxValidator`, `TimeProvider`, `RNF-42`).
* **Base de datos limpia por prueba:** Las pruebas de integración corren contra PostgreSQL 18 real aplicando migraciones EF Core con rol `harrys_owner` y ejecutando la aplicación con rol `harrys_app` (`RNF-15`).

---

## 2. Matriz de Trazabilidad: Criterios de Aceptación (`CA-01`–`CA-09`)

| CA | Escenario Verificable | Nivel | Condiciones / Entradas | Resultado Esperado Observable | Entrega |
| :--- | :--- | :--- | :--- | :--- | :---: |
| **CA-01** | **Concurrencia en última unidad (`0%` sobreventa)** | Integración (`Task.WhenAll`) | Producto con `stock_disponible = 1`; `2` clientes verificados envían `POST /api/v1/orders` en paralelo. | Exactamente `1` respuesta `201 Created` y `1` respuesta `409 STOCK_INSUFICIENTE` (o `OCUPADO_REINTENTAR`); `stock_disponible = 0`, `stock_reservado = 1`, nunca negativo. | E2 |
| **CA-02** | **Registro DNS/MX, OTP, corrección y depuración 24–48 h** | Integración + `FakeTimeProvider` | (a) Correo con dominio sin MX; (b) registro válido + corrección de correo + cancelación pendiente; (c) cuenta sin verificar avanzando reloj `48 h`. | (a) `400 DOMINIO_CORREO_INVALIDO`; (b) OTP válido activa cuenta (`200`) sin abrir sesión; cancelación devuelve `204` liberando `username`/`telefono`; (c) *worker* purga cuenta no verificada y libera `username`/`telefono`. | E1 |
| **CA-03** | **Precios/COGS congelados, edición pre-cobro y sustitución** | Unitaria + Integración | Orden confirmada con remate `2x1`; admin cambia precio del catálogo, luego edita la orden a `1` unidad y sustituye otro artículo por igual precio con `aceptacion_presencial = true`. | Cambio en catálogo no altera la orden existente; al bajar de `2` a `1` se recalcula al precio unitario de remate congelado; la línea sustituida congela `producto_entregado_id`, COGS y elegibilidad de puntos del producto entregado. | E2 |
| **CA-04** | **Corte, entrega anticipada, expiración por ventana y rescate seguro** | Integración + `FakeTimeProvider` | (a) `POST /orders` dentro de últimos `X` min previos a ventana; (b) `POST /cobrar` antes de iniciar ventana; (c) avanzar reloj `15 min` post-`hora_fin` en ventana intermedia vs `1–2 h` post-cierre en última ventana (órdenes y canjes); (d) intentar rescatar orden ya entregada con stock libre `0` vs `>= 1`. | (a) `409 FUERA_DE_CORTE`; (b) permite entrega anticipada (`ENTREGADA`); (c) expira según tipo de ventana, suma `1` strike en órdenes (sin strike en canjes), libera stock y encola correo (sin renovaciones); (d) con stock `0` devuelve `409 STOCK_INSUFICIENTE_RESCATE`; con stock libre pasa directo a `ENTREGADA`, revierte `1` strike y encola correo. | E2 |
| **CA-05** | **Anulación/reversa mismo día con sobrantes y puntos negativos** | Unitaria + Integración | Venta directa o liquidación de fiado que acreditó `5` puntos + sobrantes; cliente canjea los `5` puntos; admin anula/revierte el mismo día (y se prueba también al día siguiente). | Mismo día: recompone sobrantes, saldo baja a `-5`, bloquea nuevos canjes (`409 SALDO_INSUFICIENTE`) y baja ARCO (`409 BAJA_BLOQUEADA`), encola correo P2 de puntos negativos. Día siguiente: `409 FUERA_DE_VENTANA_MISMO_DIA`. | E1 / E3 |
| **CA-06** | **Fiado, atribución COGS y bloqueo/alerta ARCO** | Integración (Dapper) | Venta fiada a cliente verificado dentro y sobre tope; venta fiada a público general; consulta reporte antes y después de liquidar/condonar; solicitud ARCO con adeudo/orden/canje/puntos negativos vs con strikes. | Público general: `409 FIADO_NO_PERMITIDO`; sobre tope: `409 TOPE_FIADO_EXCEDIDO`. Antes de pagar no suma a recaudado ni COGS; al liquidar entra en periodo de `pagado_en` (reversible mismo día); al condonar entra a *Pérdida por incobrables*. ARCO bloqueado con `409 BAJA_BLOQUEADA` si hay pendientes; si solo hay strikes, permite flujo alertando al admin. | E3 |
| **CA-07** | **Canjes sobre stock regular, límite editable y sustitución** | Integración | Cliente bloqueado por strikes con puntos suficientes solicita canje con `max_canjes_activos_cliente = 1` y `= 2` (sin `ux_canje_activo_cliente`); admin sustituye por recompensa de menor costo en puntos. | Respeta el tope editable bajo lock `cliente FOR UPDATE` sin consumir cupo de ventana y descontando solo stock regular (`0` unidades de remate tocadas); al exceder devuelve `409 CANJE_ACTIVO`; sustitución transiciona a `ENTREGADO`, registra `AJUSTE_SUSTITUCION`, devuelve diferencia de puntos y congela COGS/`entregado_en`. | E3 |
| **CA-08** | **Correo resiliente, dispositivo verificado y horarios variables** | Integración (`FakeEmailSender`) | (a) Login con cookie `__Host-harrys_device` válida; (b) `FakeEmailSender` lanza excepción SMTP durante cobro/venta directa; (c) día inhábil reprograma orden a día con franjas distintas. | (a) Abre sesión sin 2FA ni correo; (b) venta/cobro responde `200`/`201` normalmente y el fallo queda registrado en `email_outbox` con reintento programado; (c) asigna ventana más cercana disponible, emite aviso *in-app* y encola correo P2. | E1 / E2 |
| **CA-09** | **Reversas, reprogramación cliente, entrega por lote y límite de fiado** | Integración | (a) Revertir orden entregada el mismo día; (b) `POST /orders/{id}/reasignar` a siguiente ventana (1 vez y 2.ª vez) y salto `> 1` ventana (con y sin bloqueo `APARTADOS_PEDIDOS`); (c) intentar reasignar `EXPIRADA`/`CANCELADA_*`/`ENTREGADA`/`REEMPLAZADA` u orden ajena; (d) `POST /admin/orders/entregar-lote` con 1 `FIADO` sobre tope; (e) `POST /admin/configuracion/restablecer`. | (a) Orden vuelve a `CONFIRMADA` (`revertida = true`, sin strike al vencer); (b) siguiente ventana marca `reasignada = true` (`0` strikes; 2.ª vez `409`); salto `> 1` cierra origen como `REEMPLAZADA` y crea `APARTADO` (`409 MODALIDAD_BLOQUEADA` si bloqueado); (c) `409` en no elegibles y `404` anti-IDOR; (d) éxito parcial `{ entregadas, omitidas, errores[] }` con `Idempotency-Key`; (e) restaura solo `configuracion_sistema` sin tocar horarios L–V. | E2 / E3 |

---

## 3. Pruebas de Concurrencia, Tiempo, Datos y Resiliencia

| Caso | Qué Verifica | Criterio de Éxito |
| :--- | :--- | :--- |
| **CONC-01** | Orden global de bloqueos (`cliente -> ventana_entrega -> orden/canje -> producto id ASC -> cupo_demanda_dia`) | `10` peticiones paralelas con carritos cruzados (`[P1, P2]` y `[P2, P1]`) completan con `0` deadlocks PostgreSQL (`40P01`) y `0` stock negativo (`RNF-11`). |
| **CONC-02** | `lock_timeout = 2 s` bajo contención forzada | Transacción retenida `> 2 s` provoca `409 OCUPADO_REINTENTAR` en la petición concurrente sin tumbar el pool ni dejar bloqueos colgados (`RNF-04`, `RNF-11`). |
| **CONC-03** | Idempotencia (`POST /orders`, `POST /admin/ventas-directas`, `POST /admin/orders/{id}/cobrar`) | Reenvío con misma `Idempotency-Key` e igual cuerpo devuelve misma respuesta sin duplicar registro/descuento; mismo UUID con distinto cuerpo devuelve `422 IDEMPOTENCY_KEY_REUTILIZADA` (`RNF-12`). |
| **CONC-04** | Consumo atómico de códigos y TOTP (`PS-38`, `PS-52`) | `5` peticiones simultáneas con el mismo OTP, token de recuperación, `codigo_arranque` o mismo paso TOTP producen exactamente `1` aceptación y `4` rechazos (`RNF-13`). |
| **CONC-05** | `OutboxWorker` (`SKIP LOCKED` + *lease* `2 min` + cascada SMTP) | Dos instancias concurrentes del *worker* no envían duplicados; ante cuota agotada rota al siguiente proveedor sin consumir intentos; tras `5` fallos transitorios marca `FALLIDO`; al vencer `expira_en` marca `EXPIRADO` (`RNF-09`, `RNF-18`). |
| **CONC-06** | Límite configurable de canjes activos (`max_canjes_activos_cliente`) | Con `max_canjes_activos_cliente = 1` y `= 2`, `5` peticiones paralelas `Task.WhenAll` crean exactamente el máximo configurado bajo lock `cliente FOR UPDATE` sin depender de `ux_canje_activo_cliente` (`RN-08`, `RN-22`). |
| **TIME-01** | Zona horaria `America/Mexico_City` y bloqueos de fin de semana (`RN-04`) | Solicitudes en sábado/domingo o cambios de horario en fin de semana son rechazados; límites de "mismo día" para reversas/anulaciones cortan exactamente a las `00:00 America/Mexico_City` (no UTC) (`RNF-16`). |
| **DATA-01** | Integridad financiera y precisión decimal (`RN-10`, `RN-11`, `RNF-14`) | Entradas `PAQUETE` y `MIX`, insumos fraccionables (`NUMERIC(12,3)`), `ProductoInsumo` XOR (`EXACTO` vs `VARIABLE`), `*_centavos` `int64` con conversión `checked` sin deriva de punto flotante. |
| **DATA-02** | Inmutabilidad de bitácoras y menor privilegio SQL (`RNF-15`) | Con conexión `harrys_app`, intentar `UPDATE` o `DELETE` sobre `registro_auditoria` o `movimiento_inventario` falla con error de permisos PostgreSQL (`42501`). |

---

## 4. Matriz de Pruebas de Seguridad y Privacidad (`PS-01`–`PS-52`)

| Área | Reglas | Casos de Prueba Obligatorios |
| :--- | :--- | :--- |
| **Sesiones y Cookies** | `PS-01..PS-04`, `RNF-21` | Verificar atributos `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/`, sin `Domain` en `__Host-harrys_session`; rotación de ID en login y `cambiar-password`; expiración `7 d`/`30 d` (`CLIENTE`) y `30 min`/`12 h` (`ADMIN`); revocación de la sesión más antigua al superar `5` (`CLIENTE`) o `2` (`ADMIN`); fallo al arrancar en producción con `AUTH__COOKIE_SECURE=false`. |
| **CSRF y `Origin`** | `PS-15`, `RNF-22` | Todo `POST`/`PUT`/`PATCH`/`DELETE` sin `X-CSRF-TOKEN` válido o con cabecera `Origin` externa devuelve `403 ACCESO_DENEGADO`; ningún `GET` muta estado. |
| **Contraseñas y Arranque** | `PS-05`, `PS-06`, `PS-14`, `PS-39` | Verificar parámetros Argon2id (`19 MiB`, `t=2`, `p=1`); rechazo de contraseñas `< 8` (`CLIENTE`), `< 16` (`ADMIN`), iguales a usuario/correo o en diccionario de `10 000` comunes; login con `debe_cambiar_password = true` responde `200` con `requiere_cambio_password: true` (nunca `403`); precedencia `PS-39 > PS-14` en bootstrap `ADMIN` sin *deadlock*. |
| **2FA TOTP y Dispositivos** | `PS-38..PS-46`, `RNF-24` | Flujo completo `__Host-harrys_2fa` (`SameSite=Strict`, `10 min`, máx. `5` fallos); validación TOTP `±1` paso y `10` códigos de recuperación; confirmación de ausencia total de ruta HTTP para reiniciar TOTP del `ADMIN` (solo CLI `admin-reset-totp`); `restablecer-password` y `reiniciar-totp` admin solo para `CLIENTE` con TOTP admin válido y rechazo sin mutación ante error. |
| **Anti-enumeración y Fuerza Bruta** | `PS-07..PS-13`, `RNF-25`, `RNF-26` | Comparar HTTP status, cuerpo y latencia entre cuentas existentes, pendientes e inexistentes en `login`, `registro`, `verificar-otp` (fallos `1..5` → `400` indistinguible; 6.º → `429`), `reenviar-otp`, `corregir-correo`, `recuperar-password` y `cambiar-correo`; bloqueo de login por `(IP, identificador)` sin cookie de dispositivo y por cuenta con ella. |
| **RBAC, Anti-IDOR y DTOs** | `PS-16`, `RNF-29` | Barrido automatizado de los `101` endpoints verificando `FallbackPolicy` y `AdminOnly` (`401`/`403`); cliente A consultando/cancelando orden, canje, aviso o dispositivo de cliente B recibe `404`; envío de propiedades extra (`additionalProperties: false`) o `rol`/`precio` es rechazado con `400`. |
| **Rate Limiting y Cuota SMTP** | `PS-33..PS-35`, `RNF-30` | Múltiples cuentas bajo misma IP (NAT campus) no se bloquean entre sí en límites por cuenta; `DELETE /auth/registro/cancelar` aplica `429` + `Retry-After`; al alcanzar `40%` anónimo o `80%` diario se emite aviso admin. |
| **Imágenes, XSS y Cabeceras** | `PS-18..PS-25`, `RNF-07`, `RNF-31` | Subida de archivo `> 3 MB` (`413`), formato inválido/políglota o `> 4096×4096` / animado (`415`/`400`), verificación de re-codificación WebP sin EXIF; rechazo de `CR`/`LF` en cabeceras SMTP; listas blancas Dapper en `reportes/auditoria`; `Cache-Control: private, no-store` en respuestas autenticadas y CSP sin `unsafe-inline`/`unsafe-eval`. |
| **LFPDPPP / ARCO y Logs** | `PS-26..PS-28`, `PS-47`, `PS-49`, `RNF-33` | Tras aprobar baja ARCO: anonimización de `usuario`, purga física de sesiones/dispositivos/TOTP/códigos y borrado inmediato del destinatario/cuerpo del correo de confirmación; borrado inmediato del cuerpo de correos `P1` tras envío; `0` contraseñas, tokens, secretos TOTP ni PII en logs Serilog, `registro_auditoria` y `evento_seguridad`. |

---

## 5. Pruebas de Frontend, PWA Offline y Accesibilidad

| Caso | Herramienta | Qué Verifica |
| :--- | :--- | :--- |
| **FE-01** | `Vitest` | Carrito soporta líneas separadas Regular y Remate del mismo producto y bloquea al superar `max_unidades_por_producto_app` (`5` por defecto, `RN-07`, `RN-13`). |
| **FE-02** | `Vitest` | Toda suma/multiplicación usa enteros en centavos (`number` entero) y formatea vía `Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })` sin errores de redondeo (`RNF-37`). |
| **FE-03** | `Vitest` | Avisos preventivos visibles: regla de gracia antes de confirmar orden, advertencia en *"recordar este dispositivo"* y leyenda *"Actualizado el [fecha y hora]"* (`RNF-39`). |
| **FE-04** | `Vite build` | Verificación de *chunks* separados: las rutas `/admin/*` no se incluyen en el *bundle* inicial público (`RNF-06`). |
| **PWA-01** | `Playwright` (E3) | En modo offline (`context.setOffline(true)`), el catálogo cacheado y los códigos cortos activos siguen visibles con *"Actualizado el [fecha y hora]"* y los botones de mutación quedan deshabilitados (`RNF-20`). |
| **PWA-02** | `Playwright` (E3) | Al cerrar sesión (`POST /auth/logout`), el cliente limpia la caché privada de Workbox para evitar exposición en equipos compartidos (`PS-23`, `RNF-31`). |
| **A11Y-01** | `Playwright` + inspección | Viewport `360 × 800 px` con `0 px` de desbordamiento horizontal (`scrollWidth <= clientWidth`), contraste WCAG AA `>= 4.5:1` y estados identificables por texto/icono (`RNF-35`, `RNF-36`). |

---

## 6. Plan de Ejecución por Entrega y Puertas de Salida (CI/CD)

### 6.1 Cobertura Incremental por Entrega

| Entrega | Módulos Cubiertos | Pruebas Obligatorias para Cerrar la Entrega |
| :--- | :--- | :--- |
| **Entrega 1: Operar** (Sem 1–2) | `Auth`, `Catalogo`, `Inventario`, `Ventas Directas`, `Horarios`, `Configuracion`, `OutboxWorker`, despliegue Docker + HTTPS | `NetArchTest`, unitarias de costeo/remate/centavos/auth, integración de `CA-02`, `CA-05` (ventas directas), `CA-08` (outbox y dispositivo), seguridad (`PS-01..PS-16`, `PS-24..PS-35`, `PS-38..PS-52`), `Vitest` base, `docker build`, `Trivy`, `npm audit` y `dotnet list package --vulnerable`. |
| **Entrega 2: Ordenar** (Sem 3–4) | `Orders`, `Strikes`, `Avisos`, `Contingencia` (días inhábiles / pausa), `Workbox` PWA offline, tareas horarias | `CA-01` (concurrencia `Task.WhenAll`), `CA-03`, `CA-04`, `CA-08` (reprogramación), `CA-09` (reversa de orden), `CONC-01..CONC-04`, `TIME-01` y `FE-01..FE-04`. |
| **Entrega 3: Fidelizar** (Sem 5–6) | `Fiados`, `Puntos y Canjes`, `ARCO`, `Reportes` (Dapper COGS) | `CA-05` (fiado/puntos negativos), `CA-06`, `CA-07`, `CA-09` (canjes y excepción fiado), suite E2E `Playwright` (`PWA-01`, `PWA-02`, `A11Y-01`, flujos críticos con Mailpit) y prueba de restauración `pg_restore`. |

### 6.2 Puertas de Calidad en CI (`.github/workflows/ci.yml`)

Ningún cambio se considera listo para *merge* a `main` si falla alguna de estas puertas:

1. **Backend estático y arquitectura:** `dotnet format --verify-no-changes` + `dotnet build -warnaserror` + `NetArchTest.Rules`.
2. **Backend pruebas:** `dotnet test` (unitarias + integración contra PostgreSQL 18).
3. **Frontend estático y pruebas:** `npm run lint` (`ESLint` + `vue/no-v-html`), `npx vue-tsc --noEmit`, `npm run test` (`Vitest`) y `npm run build` (verificando *chunk* diferido de `/admin/*`).
4. **Seguridad y contenedores:** `dotnet list package --vulnerable --include-transitive`, `npm audit --audit-level=high`, `docker build` (API + Nginx/PWA) y escaneo `Trivy` sin vulnerabilidades `HIGH`/`CRITICAL` corregibles.
5. **E2E (Entrega 3 / release):** `npx playwright test` contra el stack Docker con Mailpit.

---

## 7. Mapa Rápido de Artefactos por Módulo (Consulta Acotada)

Para evitar cargar contexto innecesario antes de codificar un módulo, consultar únicamente su fila correspondiente:

| Módulo | Contrato API (`docs/api/`) | Diagramas UML (`docs/diagramas-uml/` y `docs/maquinas-de-estado/`) | Tablas SQL clave (`esquema-referencia-postgresql.sql`) | Criterios / Reglas |
| :--- | :--- | :--- | :--- | :--- |
| **Auth / Cuentas / ARCO** | `paths/auth.yaml`, `paths/admin-cuentas.yaml`, `schemas/auth.yaml`, `schemas/admin-cuentas.yaml` | `RB01`, `SD01a`, `SD01b`, `SM04`, `SM05` | `usuario`, `cuenta_acceso`, `cliente`, `credencial_totp`, `codigo_recuperacion_totp`, `codigo_verificacion`, `sesion_usuario`, `sesion_2fa`, `dispositivo_verificado`, `solicitud_arco` | `CA-02`, `CA-06`, `CA-08`, `PS-01..PS-52` |
| **Catálogo e Inventario** | `paths/catalogo.yaml`, `paths/admin-inventario.yaml`, `schemas/catalogo.yaml`, `schemas/admin-inventario.yaml` | `RB02`, `SD02` | `categoria`, `producto`, `remate`, `insumo`, `producto_insumo`, `entrada_surtido`, `movimiento_inventario`, `cupo_demanda_dia` | `CA-03`, `RN-09..RN-14`, `PS-24`, `PS-25` |
| **Horarios y Configuración** | `paths/admin-horarios.yaml`, `paths/admin-configuracion.yaml`, `schemas/admin-horarios.yaml`, `schemas/admin-configuracion.yaml` | `RB03`, `SD03` | `horario_dia`, `ventana_entrega`, `dia_inhabil`, `pausa_emergencia`, `configuracion_sistema` | `CA-04`, `CA-08`, `RN-03..RN-06` |
| **Órdenes y Ventas Directas** | `paths/orders.yaml`, `paths/admin-orders.yaml`, `paths/admin-ventas-directas.yaml`, `schemas/orders.yaml`, `schemas/admin-operacion.yaml` | `RB04`, `RB05`, `SD04`, `SD05a`, `SD05b`, `SM01`, `SM03` | `orden`, `orden_linea`, `pago`, `idempotency_key`, `contador_strikes` | `CA-01`, `CA-03..CA-05`, `CA-09`, `RN-07`, `RN-15..RN-19` |
| **Fiados** | `paths/admin-fiados.yaml`, `schemas/admin-operacion.yaml`, `schemas/admin-cuentas.yaml` | `RB05`, `SD05b`, `SM03` | `pago`, `excepcion_limite_fiado`, `cliente`, `orden` | `CA-05`, `CA-06`, `CA-09`, `RN-20` |
| **Puntos y Canjes** | `paths/canjes.yaml`, `paths/admin-recompensas.yaml`, `schemas/canjes.yaml`, `schemas/admin-recompensas.yaml` | `RB06`, `SD06`, `SM02` | `recompensa`, `canje`, `movimiento_puntos`, `cliente` | `CA-05`, `CA-07`, `CA-09`, `RN-21..RN-25` |
| **Avisos, Outbox y Reportes** | `paths/avisos.yaml`, `paths/admin-avisos.yaml`, `paths/admin-reportes.yaml`, `paths/health.yaml` | `RB07`, `SD07`, `SM06` | `aviso`, `email_outbox`, `registro_auditoria`, `evento_seguridad` | `CA-06`, `CA-08`, `RN-26`, `RN-27` |
