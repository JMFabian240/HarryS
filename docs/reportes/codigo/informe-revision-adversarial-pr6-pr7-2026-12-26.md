# Informe de Revisión de Impacto, Regresión y Adversarial — PR #6 y PR #7

| Campo | Detalle |
| :--- | :--- |
| **Fecha** | 2026-12-26 |
| **Repositorio** | `JMFabian240/HarryS` |
| **PR #6** | `feat/e1-f0-data-base` → `main` (`45aed03d77881398405c72f8c166b3959d50202f`) — CI: verde (`backend`, `frontend`) |
| **PR #7** | `feat/e1-ui-base` → `main` (`2f2bbaad2ec0dcd7b1a333753cb81257d3db99cc`) — CI: verde (`backend`, `frontend`) |
| **Metodología** | Análisis de impacto/regresión contra `main`, infraestructura Docker/Nginx/CI y fuentes de verdad + doble revisión adversarial ciega (`judgment-day`, Ronda 1: `jd-judge-a` y `jd-judge-b`) |
| **Skill Resolution** | `paths-injected` — `security-audit`, `api-contract-design` (PR #6) y `impeccable`, `security-audit`, `api-contract-design` (PR #7) |
| **Veredicto PR #6** | `JUDGMENT: ESCALATED ⚠️` — [Review #6518331619](https://github.com/JMFabian240/HarryS/pull/6#pullrequestreview-6518331619) |
| **Veredicto PR #7** | `JUDGMENT: ESCALATED ⚠️` — [Review #6518331623](https://github.com/JMFabian240/HarryS/pull/7#pullrequestreview-6518331623) |
| **Acciones ejecutadas** | Solo lectura sobre el código fuente + publicación de comentarios de revisión en GitHub (`gh` CLI, evento `COMMENT`). **No** se modificó código, **no** se ejecutaron `git commit` ni `git push`. |

> **Nota sobre transporte GitHub:** El servidor MCP `github` devolvió `Authentication Failed: Bad credentials`, por lo que la publicación de ambas revisiones se realizó con `gh` CLI autenticado como `JMFabian240` usando evento `COMMENT` (GitHub no permite `REQUEST_CHANGES` sobre PRs del mismo autor).

---

## 1. Fuentes de Verdad Contrastadas

- [`alcance-harrys.md`](../../alcance-harrys.md) (`RN-04`, `RN-13`, exclusiones)
- [`politica-seguridad-harrys.md`](../../politica-seguridad-harrys.md) (`PS-02`, `PS-14`, `PS-15`, `PS-17`, `PS-21`, `PS-23`, `PS-37`, `PS-39`, `PS-42`, `PS-48`, `PS-50`)
- [`contrato-api.md`](../../api/contrato-api.md), [`openapi.yaml`](../../api/openapi.yaml) y esquemas/parámetros en `docs/api/`
- [`esquema-referencia-postgresql.sql`](../../modelado-de-datos/esquema-referencia-postgresql.sql)
- [`DESIGN.md`](../../../DESIGN.md) y [`especificacion-pantallas.md`](../../design/especificacion-pantallas.md)
- Infraestructura existente en `main`: `docker-compose.yml`, `.env.example`, `backend/Dockerfile`, `nginx/nginx.conf`, `.github/workflows/ci.yml` y `database/dev-init/01-roles.sh`

---

## 2. Matriz de Impacto Cross-PR y contra `main`

| Dimensión | Estado | Detalle |
| :--- | :--- | :--- |
| **Conflictos Git (`main` ↔ PR #6 ↔ PR #7)** | Sin conflictos | Superficies completamente disjuntas (`backend/` + `ci.yml` + `docs/workflow/` en PR #6; `frontend/` en PR #7). |
| **PR #6 ↔ `docker-compose.yml` / `.env.example`** | **Impacto crítico** | `Program.cs:26` consulta `"CONNECTION_STRINGS__DEFAULT"`, pero ASP.NET Core normaliza `__` a `:` (`"CONNECTION_STRINGS:DEFAULT"`). Al arrancar con la variable documentada, `defaultConnection` queda vacío, se omite `MaxPoolSize = 50` (`PS-37`), `HarrysDbContext` queda sin cadena de conexión y `/api/v1/health` pasa en falso (`200 Healthy`). |
| **PR #6 ↔ `backend/Dockerfile` (`aspnet:10.0-alpine`)** | **Impacto crítico** | `DineroCentavos.cs:7` invoca `CultureInfo.GetCultureInfo("es-MX")` en el inicializador estático; Alpine solo instala `tzdata` sin `icu-libs` (modo invariante), causando `CultureNotFoundException` / `TypeInitializationException`. |
| **PR #7 ↔ `nginx/nginx.conf:24`** | **Impacto crítico** | `frontend/index.html:7-12` agrega `<link>` a Google Fonts (`fonts.googleapis.com` / `fonts.gstatic.com`), bloqueados por `style-src 'self'; font-src 'self'` (`PS-21`), rompiendo tipografía y modo offline PWA. |
| **PR #6 ↔ PR #7 (Contrato `Idempotency-Key`)** | **Desalineación** | `IdempotencyMiddleware.cs:42-50` rechaza con `400` la ausencia de `Idempotency-Key`, mientras OpenAPI (`common.yaml:25-31`) lo define `required: false` y `frontend/src/shared/api/client.ts` (PR #7) lo envía como opcional. |
| **PR #6 ↔ PR #7 (`X-Request-ID` y `Retry-After`)** | Mejora sugerida | PR #6 emite `X-Request-ID`, pero `ApiError` en PR #7 descarta tanto `X-Request-ID` como `Retry-After`. |
| **PR #6 ↔ `esquema-referencia-postgresql.sql`** | Conforme | Las 28 tablas de E1 (columnas, tipos, defaults, PKs, FKs, `ON DELETE`, `CHECK` e índices) coinciden con el SQL de referencia; las 12 tablas de E2/E3 quedan diferidas según lo planificado. |

---

## 3. Hallazgos Consolidados — PR #6 (`feat/e1-f0-data-base`)

**Resumen:** 5 Críticos/Severos · 6 Advertencias/Medios · 4 Sugerencias · **Veredicto:** `JUDGMENT: ESCALATED ⚠️`

| ID | Severidad | Consenso | Ubicación | Hallazgo y Evidencia | Corrección Recomendada |
| :--- | :--- | :--- | :--- | :--- | :--- |
| PR6-C1 | **CRÍTICO** | Judge B + Verificado | `backend/src/Harrys.Api/Program.cs:26-49` | `builder.Configuration["CONNECTION_STRINGS__DEFAULT"]` devuelve `null` para la variable de entorno homónima (`docker-compose.yml:55`, `.env.example:30`) porque ASP.NET Core normaliza `__` a `:`. Cae en `options.UseNpgsql()` sin conexión, omite `MaxPoolSize=50` (`PS-37`) y `/api/v1/health` responde `200 Healthy` sin chequear PostgreSQL. Además, L34-35 omite el alias `"Max Pool Size"`. | Leer `"CONNECTION_STRINGS:DEFAULT"` (o `GetConnectionString("Default")`), usar `csBuilder.ContainsKey("Max Pool Size")` y fallar rápido en `Production` si está vacía. |
| PR6-C2 | **CRÍTICO** | Judge B + Verificado | `backend/src/Harrys.Api/Common/Money/DineroCentavos.cs:7` | `CultureInfo.GetCultureInfo("es-MX")` en inicializador estático lanza `CultureNotFoundException`/`TypeInitializationException` en `mcr.microsoft.com/dotnet/aspnet:10.0-alpine` (`backend/Dockerfile:16-19`), que no instala `icu-libs`. | Instalar `icu-libs` + `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=false` en `Dockerfile`, o formatear MXN sin depender de ICU (`NumberFormatInfo` explícito). |
| PR6-C3 | **CRÍTICO** | A + B (confirmado) | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:42-50` | Rechaza con `400 VALIDACION_INVALIDA` si falta `Idempotency-Key`, contradiciendo `docs/api/components/parameters/common.yaml:25-31` (`required: false`), `contrato-api.md` §4 y `client.ts` (PR #7). | Si falta la cabecera, delegar a `await next(context)`; validar UUID `400` solo cuando se envía. |
| PR6-C4 | **CRÍTICO** | A + B (confirmado) | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:124-158` | Tras `completed = true`, `ReadToEndAsync` (L140) y `ExecuteUpdateAsync` (L146-152) usan `context.RequestAborted`. Ante desconexión del cliente post-commit (o error JSONB `22P05`), la reserva queda atascada en `status_code = 0` durante 24 h (`409 OCUPADO_REINTENTAR`) sin *lease timeout*. En `finally` (`!completed`, L135), `ReleaseReservationAsync` reutiliza el mismo `DbContext` sin `try/catch`, pudiendo enmascarar la excepción original con `25P02`. | Usar `CancellationToken.None` al leer/persistir la respuesta, añadir *lease* corto para filas `in-flight`, y aislar/proteger `ReleaseReservationAsync` con `try/catch` o scope independiente. |
| PR6-C5 | **CRÍTICO** | A + B (confirmado) | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:216-266` | `ToValidJsonPayload` transforma cuerpos vacíos en `"{}"` y `ReplayOrConflictAsync` escribe siempre `"{}"` con `Content-Type: application/json`, provocando `InvalidOperationException` al reproducir `204 No Content`/`205` y alterando cuerpos vacíos `200`/`201`. No preserva cabeceras originales (`Cache-Control: private, no-store` `PS-23`, `Location`). | No escribir cuerpo ni `Content-Type` en `204`/`205`; distinguir vacío real de `"{}"`; guardar y restaurar cabeceras relevantes. |
| PR6-W1 | ADVERTENCIA | A + B (preexistente) | `backend/src/Harrys.Api/Program.cs:69-81` | `GET /api/v1/health` (heredado de `main`) diverge de `docs/api/components/schemas/health.yaml` y `paths/health.yaml`: falta `database`, usa PascalCase (`Healthy`), no devuelve `ErrorEnvelope` (`SERVICIO_NO_DISPONIBLE`) en `503` y usa `TimeProvider.System` directo en lugar del registrado en DI. | Alinear salida y `503` al contrato OpenAPI y resolver `TimeProvider` desde DI. |
| PR6-W2 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Common/Money/DineroCentavos.cs:23-27` | `FromPesos(decimal)` redondea silenciosamente entradas con más de dos decimales (`MidpointRounding.AwayFromZero`), mientras `PS-17` exige rechazarlas en la frontera de la API. | Añadir/exigir conversión estricta que valide `pesos * 100m == decimal.Truncate(pesos * 100m)`. |
| PR6-W3 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:53,232-236` | `endpointPath`/`requestHash` omiten método HTTP y `QueryString` (y `Content-Type`); `ResolveUserId` no valida `IsAuthenticated`, `CultureInfo.InvariantCulture` ni `id > 0` (riesgo de FK `23503 -> 500`). | Incluir método y query en clave/hash y endurecer `ResolveUserId`. |
| PR6-W4 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Program.cs:58-61` | Falta documentar/asegurar que `IdempotencyMiddleware` quede **después** de `UseAuthentication()`, `UseAuthorization()`, CSRF y `UseRateLimiter()`. Tampoco se configura `UseStatusCodePages` para emitir `ApiErrorEnvelope` en `404`/`405`. | Reordenar al activar auth y añadir `UseStatusCodePages`. |
| PR6-W5 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Data/Migrations/20261226080530_InitialE1Schema.cs:1079-1091` | `GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES` también otorga escritura/borrado a `harrys_app` sobre `"__EFMigrationsHistory"`. El `IF EXISTS (pg_roles)` omite silenciosamente la revocación si `harrys_app` no existe. | Revocar `INSERT, UPDATE, DELETE` sobre `"__EFMigrationsHistory"` para `harrys_app` y asegurar la creación previa del rol. |
| PR6-W6 | ADVERTENCIA | A + B (preexistente) | `.github/workflows/ci.yml:60` | `dotnet list package --vulnerable --include-transitive` sale con código `0` aunque encuentre paquetes vulnerables (`PS-50`). | Parsear salida/JSON o fallar el paso ante vulnerabilidades. |
| PR6-S1 | SUGERENCIA | A + B | `backend/src/Harrys.Api/Common/Errors/RequestIdMiddleware.cs:10` | `ValidRequestIdRegex` usa `$` en lugar de `\z`, permitiendo `\n` final en invocaciones directas. | Cambiar `$` por `\z`. |
| PR6-S2 | SUGERENCIA | A | `backend/src/Harrys.Api/Common/Errors/GlobalExceptionHandler.cs:57-64` | `OperationCanceledException` por cancelación del cliente (`RequestAborted`) se registra y responde como `500 ERROR_INTERNO`. | Manejar cancelación del cliente sin log `Error`. |
| PR6-S3 | SUGERENCIA | A + B | `backend/src/Harrys.Api/Common/Errors/ErrorCodes.cs:35` | `ERROR_INTERNO` no está documentado en `docs/api/contrato-api.md` §6. | Incorporar la fila `ERROR_INTERNO` en el catálogo. |
| PR6-S4 | SUGERENCIA | A + B | `backend/tests/Harrys.Tests/Integration/IdempotencyMiddlewareTests.cs:24-120` | Pruebas solo secuenciales en un único `DbContext`/transacción; faltan concurrencia real (`23505`/`409`), `RequestAborted`, excepción en `finally`, replay `204` y aislamiento entre usuarios. Además, `movimiento_inventario.canje_id` y `orden_linea.remate_config_id` carecen de guarda temporal `CHECK (IS NULL)` hasta E3 y `clave_idempotencia.expira_en` no tiene índice para purga. | Ampliar pruebas y evaluar índice/guardas en E1–E3. |

---

## 4. Hallazgos Consolidados — PR #7 (`feat/e1-ui-base`)

**Resumen:** 5 Críticos/Severos · 9 Advertencias/Medios · 2 Sugerencias (+ notas PWA/catálogo) · **Veredicto:** `JUDGMENT: ESCALATED ⚠️`

| ID | Severidad | Consenso | Ubicación | Hallazgo y Evidencia | Corrección Recomendada |
| :--- | :--- | :--- | :--- | :--- | :--- |
| PR7-C1 | **CRÍTICO** | A + B (confirmado) | `frontend/index.html:7-12` | Links externos a Google Fonts (`fonts.googleapis.com` / `fonts.gstatic.com`) violan `PS-21` y son bloqueados por `nginx/nginx.conf:24` (`style-src 'self'; font-src 'self'`), causando errores CSP, fallo tipográfico y pérdida de soporte offline PWA. | Eliminar `<link>` externos y alojar las fuentes localmente desde `'self'`. |
| PR7-C2 | **CRÍTICO** | A + B (confirmado) | `frontend/src/shared/stores/auth.ts:48-63` | `establecerUsuario()` y `limpiarSesion()` no llaman `resetCsrfCache()`; el token antiforgery (`PS-15`) queda ligado a la identidad previa tras login/2FA/cambio de clave (`PS-02`) o expiración `401`, causando `403` en mutaciones posteriores (incluido `logout`). Además `fetchCsrfToken()` en `client.ts:70-103` carece de contador de generación contra carreras concurrentes con `resetCsrfCache()`. | Invocar `resetCsrfCache()` en ambos métodos y añadir generación/invalidación segura en `fetchCsrfToken()`. |
| PR7-C3 | **CRÍTICO** | A + B (confirmado) | `frontend/src/app/router.ts:100-130` y `frontend/src/shared/stores/auth.ts:24-37` | `attachAuthGuards()` ignora `requiereCambioPassword` y `requiereTotp` (`PS-14`/`PS-39`). Además `cargarPerfil()` solo maneja `401`, relanza `403 CAMBIO_PASSWORD_REQUERIDO`/`TOTP_REQUERIDO` y errores `503`/red marcando `inicializado = true` en `finally`; el `catch` del guard llama `limpiarSesion()` y redirige a `/login`, impidiendo reintentar tras errores transitorios. | Validar banderas de sesión restringida, distinguir `403` por código sin cerrar sesión y no fijar `inicializado = true` ante `5xx`/red. |
| PR7-C4 | **CRÍTICO** | A + B (confirmado) | `frontend/src/shared/components/AppShell.vue:66-78,187-238` | `mobileNavItems` trunca las 7 rutas admin con `.slice(0, 5)`, dejando `/admin/finanzas` y `/admin/outbox` inaccesibles en `< 1024px`. El header móvil omite `Salir` (`PS-23`/`PS-42`) y enlace a `Tienda` (`/`). | Añadir menú/acceso móvil a las 7 rutas admin, botón `Salir` y enlace a `/`. |
| PR7-C5 | **CRÍTICO** | A + B (confirmado) | `frontend/src/shared/components/AppShell.vue:199-201` | El header móvil colapsa `'Fuera de horario (Solo pedidos)'` en `'Consulta'`, contradiciendo `RN-04` y el comportamiento en desktop. | Mostrar etiqueta distinta (ej. `'Solo pedidos'`) cuando `estadoTienda === 'Fuera de horario (Solo pedidos)'`. |
| PR7-W1 | ADVERTENCIA | A + B | `frontend/src/shared/components/AppShell.vue:99-102` | `handleLogout()` no envuelve `await authStore.cerrarSesion()` en `try/catch`; si `POST /api/v1/auth/logout` falla, deja promesa rechazada sin manejar y no navega a `/login`. | Envolver en `try/catch` o garantizar navegación tras limpiar sesión local. |
| PR7-W2 | ADVERTENCIA | A + B | `frontend/src/shared/components/StatusTag.vue:42-46` | Variante `danger` en oscuro (`#ff5c78` sobre `bg-alert-dark/15`) sobre `bg-naval-hull` (`#11263b`) obtiene **4.34:1** (< **4.5:1** WCAG AA para `11px`). | Ajustar color de texto o fondo para superar `4.5:1`. |
| PR7-W3 | ADVERTENCIA | A + B | `frontend/src/shared/components/BaseButton.vue:31-59` | `.chamfer-btn` (`clip-path`) recorta `focus-visible:outline-2` (`outline-offset-2`) y `hover:shadow-holo-glow` (también en `AppShell.vue:175`). `primary` usa `outline-cyan-bone` (`#0e6274`) con **2.34:1** sobre `ArmorPlate` (`#0f2134`). | Mover el anillo de foco fuera del `clip-path` y garantizar contraste `>= 3:1`. |
| PR7-W4 | ADVERTENCIA | A + B | `frontend/src/features/catalogo/CatalogoView.vue:104-135` | Solo evalúa `stock_regular_libre > 0` (marca `'Agotado'`/`0%` aunque exista `stock_remate_libre > 0`), muestra `'Remate'` aunque `stock_remate_libre === 0`, omite promociones (`promo_tipo`, `promo_cantidad`, `promo_precio_total_centavos`), no resguarda `RangeError` en `formatFechaHoraMx()` y muestra alerta y `'Sin resultados'` a la vez. Placeholder cita `'remate'` pero solo filtra `item.nombre`. | Considerar ambos sub-stocks y metadatos de remate (`RN-13`), capturar errores de fecha y excluir estado vacío cuando hay error. |
| PR7-W5 | ADVERTENCIA | A + B | `frontend/src/shared/stores/catalogo.ts:20-59` | `cargarCatalogo()` y `cargarEstadoTienda()` comparten `this.error` sin `AbortController`/secuencia contra respuestas desordenadas; `Reintentar` en `CatalogoView.vue:63` solo recarga el catálogo. | Separar errores (o reintentar ambos) y cancelar/descartar solicitudes obsoletas. |
| PR7-W6 | ADVERTENCIA | A + B | `frontend/src/features/auth/LoginView.vue:27-32` (+ otras 3 vistas auth) | `<RouterLink><BaseButton>` anida `<button>` dentro de `<a>` (HTML5 inválido, doble tab stop, ARIA conflictivo) y usa `compact` (`34px`) frente al mínimo `44px` en móvil de `DESIGN.md`. | Permitir `to` en `BaseButton` o estilizar el enlace sin anidar `<button>`. |
| PR7-W7 | ADVERTENCIA | A + B | `frontend/src/shared/components/AppShell.vue:118-238` | Topbar admin en `1024px–1279px` acumula 7 enlaces + logo + acciones en `h-[72px]` sin wrap/scroll; `bnav` móvil combina `h-[80px]` fijo con `pb-[env(safe-area-inset-bottom)]` bajo `border-box` y usa `text-[10px]` (`DESIGN.md` fija piso `11px`). | Permitir scroll/wrap o menú compacto y ajustar altura + `safe-area` del `bnav`. |
| PR7-W8 | ADVERTENCIA | A + B | `frontend/src/app/router.ts:21-120` | Falta ruta catch-all `/:pathMatch(.*)*` (pantalla en blanco en rutas desconocidas) y helper reutilizable `PS-48` para validar redirecciones seguras (`/` y no `//`). | Agregar fallback 404 y exportar validador de redirección interna. |
| PR7-W9 | ADVERTENCIA | A + B | `frontend/eslint.config.mjs:9-21` | `typescript-eslint` solo se carga como `parser`, sin habilitar reglas (`tseslint.configs.recommended` / `no-explicit-any` / `ban-ts-comment`), dejando sin enforcement `AGENTS.md` §4. | Activar reglas recomendadas/estrictas de TypeScript en ESLint. |
| PR7-S1 | SUGERENCIA | A + B | `frontend/src/shared/api/client.ts:105-156` | `ApiError` descarta `Retry-After` y `X-Request-ID`; errores de red propagan `"Failed to fetch"` crudo; no restringe `path` relativo `/api/` antes de adjuntar `X-CSRF-TOKEN`; usa objeto plano sensible a mayúsculas para headers. | Preservar cabeceras, normalizar `TypeError`, validar `path` relativo y usar `Headers`. |
| PR7-S2 | SUGERENCIA | A + B | `frontend/src/shared/utils/money.ts:19` y `datetime.ts:3-18` | `formatMxnFromCentavos` pasa por `Number(...)` (pérdida de precisión cerca de `Number.MAX_SAFE_INTEGER`); `Intl.DateTimeFormat` usa `hour12: false` sin `hourCycle: 'h23'` (riesgo de `24:xx` a medianoche según ICU). | Formatear sin perder precisión y agregar `hourCycle: 'h23'`. |

> **Nota adicional (`PS-23` / PWA):** `cerrarSesion()`/`limpiarSesion()` no limpian aún Cache Storage privado y `vite-plugin-pwa` sigue sin registrarse en `frontend/vite.config.ts` (se deberá cerrar al implementar la unidad PWA).

---

## 5. Limitaciones de la Revisión

- Los jueces (`jd-judge-a` y `jd-judge-b`) operaron en modo estrictamente solo lectura sin ejecutar builds ni contenedores Docker/Nginx en esta sesión. Todos los hallazgos fueron demostrados de forma determinista contra el código fuente, archivos de configuración y contratos rectores.
- La ejecución de tests y builds reportada como verde corresponde a los checks de GitHub Actions de cada PR (`headRefOid` verificado antes de publicar).
