# Informe de Re-evaluación Adversarial (Ronda 2) — PR #6 y PR #7

| Campo | Detalle |
| :--- | :--- |
| **Fecha** | 2026-12-26 |
| **Informe previo (inmutable)** | [`informe-revision-adversarial-pr6-pr7-2026-12-26.md`](./informe-revision-adversarial-pr6-pr7-2026-12-26.md) |
| **Repositorio** | `JMFabian240/HarryS` |
| **PR #6** | `feat/e1-f0-data-base` (base remota `45aed03d77881398405c72f8c166b3959d50202f` + delta local **sin commit/push**) |
| **PR #7** | `feat/e1-ui-base` (base remota `2f2bbaad2ec0dcd7b1a333753cb81257d3db99cc` + delta local **sin commit/push** en `harrys-wt/e1-ui-base`) |
| **Metodología** | Re-evaluación acotada de Ronda 2 (`judgment-day`: `jd-judge-a` y `jd-judge-b` ciegos en paralelo sobre el ledger congelado de Ronda 1 y el delta de correcciones) + verificación local de formato/build/pruebas |
| **Skill Resolution** | `paths-injected` — `security-audit`, `api-contract-design` (PR #6) y `impeccable`, `security-audit`, `api-contract-design` (PR #7) |
| **Veredicto PR #6** | `JUDGMENT: ESCALATED ⚠️` — [Review #6518471764](https://github.com/JMFabian240/HarryS/pull/6#pullrequestreview-6518471764) |
| **Veredicto PR #7** | `JUDGMENT: ESCALATED ⚠️` — [Review #6518471762](https://github.com/JMFabian240/HarryS/pull/7#pullrequestreview-6518471762) |
| **Acciones ejecutadas** | Inspección de solo lectura + ejecución local de linters/builds/tests + publicación de comentarios generales (`COMMENT`) en GitHub vía `gh` CLI. **No** se modificó código fuente ni el informe de Ronda 1; **no** se ejecutaron `git commit` ni `git push`. |

> **Nota importante:** Los cambios de Ronda 2 residen en los worktrees locales y todavía no han sido subidos (`push`) a las ramas remotas de PR #6 y PR #7; por ello ambas revisiones se publicaron como comentarios generales en GitHub.

---

## 1. Verificación Local Ejecutada

| Worktree | Comando | Resultado |
| :--- | :--- | :--- |
| **PR #6 (`backend/`)** | `dotnet format --verify-no-changes Harrys.slnx` | **EXIT 0** |
| **PR #6 (`backend/`)** | `dotnet build -c Release -warnaserror Harrys.slnx` | Bloqueado en entorno local por falta de licencia SixLabors (`No Six Labors license found`) |
| **PR #6 (`backend/`)** | `dotnet test --no-build -c Release --solution Harrys.slnx` | **16/16 pruebas unitarias correctas**; 3 pruebas de integración fallaron por ausencia de PostgreSQL local en `127.0.0.1:5433` |
| **PR #7 (`frontend/`)** | `npm run lint` | **EXIT 0** |
| **PR #7 (`frontend/`)** | `npm run typecheck` | **EXIT 0** |
| **PR #7 (`frontend/`)** | `npm run test` | **7/7 archivos, 46/46 pruebas correctas** |
| **PR #7 (`frontend/`)** | `npm run build` | **EXIT 0** (`AdminLayout` + 7 vistas admin separadas) |

---

## 2. Seguimiento de Hallazgos de Ronda 1

### PR #6 (`feat/e1-f0-data-base`)

| ID Ronda 1 | Estado Ronda 2 | Evidencia |
| :--- | :--- | :--- |
| PR6-C1 | **RESUELTO** | `ConnectionStringHelper` resuelve `CONNECTION_STRINGS:DEFAULT`, aplica `MaxPoolSize=50` y `Program.cs` falla rápido en `Production` si está vacía. |
| PR6-C2 | **RESUELTO** | `DineroCentavos` usa `NumberFormatInfo` explícito independiente de ICU (compatible con `aspnet:10.0-alpine`). |
| PR6-C3 | **RESUELTO** | Ausencia de `Idempotency-Key` delega a `await next(context)` conforme a OpenAPI (`required: false`). |
| PR6-C4 | **PARCIAL — regresión crítica** | Se quitó `RequestAborted` en la persistencia post-commit, pero se introdujo un `ReleaseReservationAsync` en el `catch` post-commit (`IdempotencyMiddleware.cs:198-207`) y `SanitizeJsonString` ignora `\u0000` escapado. |
| PR6-C5 | **PARCIAL (borde JSON `"null"`)** | `204`/`205` sin cuerpo y preservación de `Cache-Control`/`Location` resueltos; queda borde de literal JSON `"null"`. |
| PR6-W1 | **RESUELTO** | `GET /api/v1/health` 200/503 alineado a OpenAPI y resuelve `TimeProvider` de DI. |
| PR6-W2 | **RESUELTO** | `FromPesosExact` rechaza más de dos decimales (`PS-17`). |
| PR6-W3 | **RESUELTO** | Hash incluye método/query/`Content-Type`; `ResolveUserId` valida `IsAuthenticated`, `InvariantCulture` e `id > 0`. |
| PR6-W4 | **RESUELTO** | `UseStatusCodePages` emite `ApiErrorEnvelope` y nota explícita de orden futuro de middleware. |
| PR6-W5 | **PARCIAL** | Se revoca `INSERT, UPDATE, DELETE` sobre `"__EFMigrationsHistory"`, pero `IF EXISTS (pg_roles)` sigue omitiendo el hardening con `RAISE NOTICE` si `harrys_app` no existe. |
| PR6-W6 | **RESUELTO** | `ci.yml` parsea `--format json` con `jq` y falla ante paquetes vulnerables. |
| PR6-S1 | **RESUELTO** | Ancla `\z` aplicada en `RequestIdMiddleware`. |
| PR6-S2 | **RESUELTO** | `OperationCanceledException` del cliente manejado como `499` en `Debug`. |
| PR6-S3 | **RESUELTO** | `ERROR_INTERNO` documentado en `docs/api/contrato-api.md` §6. |
| PR6-S4 | **PARCIAL** | Se añadieron pruebas de concurrencia real y aislamiento entre usuarios; faltan `RequestAborted` post-commit, `25P02` en `finally`, `\u0000`/`22P05` y JSON `"null"`. |

### PR #7 (`feat/e1-ui-base`)

| ID Ronda 1 | Estado Ronda 2 | Evidencia |
| :--- | :--- | :--- |
| PR7-C1 | **RESUELTO** (advertencia CSS/pesos) | Sin `<link>` a Google Fonts; 12 archivos `.woff2` locales en `frontend/public/fonts/`. Quedan `@import` tras `@font-face` y alias de pesos `900`/`700`. |
| PR7-C2 | **RESUELTO** (borde en `cargarPerfil`) | `resetCsrfCache()` en `establecerUsuario`/`limpiarSesion` + guardia de generación en `fetchCsrfToken()`. Falta reset en `cargarPerfil` `200` si cambia `usuario.id`. |
| PR7-C3 | **NO RESUELTO (bloqueo)** | `403 CAMBIO_PASSWORD_REQUERIDO` deja `usuario = null` (`estaAutenticado === false`), rebotando `/cuenta` → `/login?redirect=/cuenta`. |
| PR7-C4 | **RESUELTO** (ajuste `safe-area`) | Las 7 rutas admin, `Tienda` y `Salir` accesibles en móvil vía header + drawer `Más`. Queda solapamiento de `bottom-[80px]` con `safe-area`. |
| PR7-C5 | **RESUELTO** | Etiqueta móvil `'Solo pedidos'` conforme a `RN-04`. |
| PR7-W1 | **RESUELTO** | `try/catch/finally` en `handleLogout()`. |
| PR7-W2 | **RESUELTO** | `StatusTag` oscuro `danger` alcanza `6.51:1` (WCAG AA). |
| PR7-W3 | **RESUELTO** (borde latente) | `.chamfer-btn` interno sin recortar el anillo de foco (`11.75:1` / `6.12:1` en usos actuales). |
| PR7-W4 | **RESUELTO** | `CatalogoView` considera stock regular+remate, promos, guarda `RangeError`, alerta/vacío excluyentes y búsqueda por remate. |
| PR7-W5 | **RESUELTO** | Errores separados, `AbortController`/secuencia y `reintentarTodo()`. |
| PR7-W6 | **RESUELTO** | `BaseButton` renderiza `RouterLink` con prop `to` y `44px` en vistas auth/404. |
| PR7-W7 | **PARCIAL** | Topbar admin scrollable y texto `11px` resueltos; falta `calc(... + env(safe-area-inset-bottom))` en drawer y `<main>`. |
| PR7-W8 | **PARCIAL** | Ruta catch-all `404` añadida; `sanitizeRedirectPath()` aún permite `\t`/`\n`/`\r` y controles ASCII. |
| PR7-W9 | **RESUELTO** | `tseslint.configs.recommended`, `no-explicit-any`, `ban-ts-comment` y `vue/no-v-html` activos en ESLint. |
| PR7-S1 | **PARCIAL** | `X-Request-ID`, `Retry-After`, `Headers` y normalización en `apiRequest` resueltos; faltan `try/catch` en `fetchCsrfToken()`, prefijo `/api/`, caracteres de control y `parseRetryAfter('   ')`. |
| PR7-S2 | **PARCIAL** | `money.ts` ruta `BigInt` resuelta; `datetime.ts` combina `hour12: false` con `hourCycle: 'h23'` (ECMA-402 ignora `hourCycle`). |

---

## 3. Hallazgos Restantes y Regresiones del Delta — PR #6

| ID | Severidad | Consenso | Ubicación | Hallazgo y Evidencia | Corrección Recomendada |
| :--- | :--- | :--- | :--- | :--- | :--- |
| PR6-R2-C1 | **CRÍTICO** | A + B (confirmado) | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:198-207` | Regresión del fix `PR6-C4`: tras completarse `await next(context)` (`completed = true`) con respuesta `2xx`, el `catch` de `ExecuteUpdateAsync` llama `ReleaseReservationAsync(...)`, borrando la fila `clave_idempotencia` mientras igual devuelve `2xx`. Cualquier reintento re-ejecuta la mutación (`CA-01`). | Nunca borrar la reserva en el `catch` post-commit de una respuesta `2xx`; conservarla `in-flight` o persistir un sobre mínimo seguro para impedir doble ejecución. |
| PR6-R2-C2 | **CRÍTICO** | A (crítico) + B (warn) | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:326-352` | `SanitizeJsonString` solo elimina `'\0'` literal, no la secuencia escapada `\u0000` emitida por `System.Text.Json`. PostgreSQL `jsonb` la rechaza con `22P05`, disparando el borrado post-commit de `PR6-R2-C1`. | Sanitizar también `\u0000` escapado y *surrogates* UTF-16 sueltos antes de serializar a `jsonb`. |
| PR6-R2-W1 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:18,124-148,189-196,262-279` | `InFlightLease` fijo de 30 s sin renovación ni chequeo de filas afectadas en `ExecuteUpdateAsync`; `ReleaseReservationAsync` en `!completed` reutiliza el mismo `DbContext` scoped (ante `25P02` deja la fila bloqueada 30 s). | Usar scope/conexión independiente en `finally`, comprobar filas afectadas y evaluar renovación/lease seguro. |
| PR6-R2-W2 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Common/Idempotency/IdempotencyMiddleware.cs:329-346,420-446` | Un `2xx` con literal JSON `"null"` se serializa como `"Body":null` y se deserializa como `HasValue == false`, devolviendo 0 bytes con `Content-Type: application/json` en replay. | Distinguir explícitamente cuerpo JSON `"null"` de ausencia de cuerpo. |
| PR6-R2-W3 | ADVERTENCIA | A + B | `backend/src/Harrys.Api/Data/Migrations/20261226080530_InitialE1Schema.cs:1079-1096` | `IF EXISTS (pg_roles)` sigue omitiendo todas las revocaciones con `RAISE NOTICE` si `harrys_app` no existe. Además, editar la migración ya commiteada no re-ejecutará el `REVOKE` en bases que ya la tengan aplicada. | Asegurar creación previa de `harrys_app` en despliegue y/o emitir migración adicional en entornos ya migrados. |
| PR6-R2-W4 | ADVERTENCIA | A + B | `backend/tests/Harrys.Tests/Integration/IdempotencyMiddlewareTests.cs` | Faltan pruebas para `RequestAborted` post-commit, `25P02` en `finally`, fallo `ExecuteUpdateAsync` / `\u0000` (`22P05`) y replay de `"null"`. | Incorporar esos casos en la suite de integración. |
| PR6-R2-S1 | SUGERENCIA | A + B | `IdempotencyMiddleware.cs:288-294,356`, `ci.yml:62-70`, `Program.cs:101` | Truncado silencioso en `BuildEndpointKey` (`> 120` chars), `NumberStyles.Integer` en vez de `NumberStyles.None`, índice faltante en `expira_en`, verificación de `.problems` en `jq` de `ci.yml` y offset `America/Mexico_City` / `Cache-Control: private, no-store` al integrar auth (`T4`). | Atender de forma incremental junto con `T4` / hardening. |

---

## 4. Hallazgos Restantes y Regresiones del Delta — PR #7

| ID | Severidad | Consenso | Ubicación | Hallazgo y Evidencia | Corrección Recomendada |
| :--- | :--- | :--- | :--- | :--- | :--- |
| PR7-R2-C1 | **CRÍTICO** | A + B (confirmado) | `frontend/src/shared/stores/auth.ts:38-42` y `frontend/src/app/router.ts:137-149` | `PR7-C3` no resuelto: ante `403 CAMBIO_PASSWORD_REQUERIDO` en `cargarPerfil()`, `usuario` queda en `null` (`estaAutenticado === false`), por lo que `/cuenta` (directa o redirigida desde `/admin/*`) rebota a `/login?redirect=/cuenta` e impide cambiar la contraseña (`PS-14`). | Permitir `to.name === 'cuenta'` cuando `requiereCambioPassword === true` antes de evaluar `!estaAutenticado` (o exponer estado de sesión restringida) y cubrirlo en `router.test.ts` sin pre-poblar `usuario`. |
| PR7-R2-W1 | ADVERTENCIA | A + B | `frontend/src/shared/stores/auth.ts:26-47` | Las ramas `403` no limpian la bandera contraria (`requiereTotp` vs `requiereCambioPassword`), `cargarPerfil()` en `200` no resetea CSRF si cambia `usuario.id`, y con `usuario === null` en `403` `AppShell` oculta `Salir`. | Limpiar la bandera opuesta, resetear CSRF al cambiar `usuario.id` y mostrar `Salir` en sesiones restringidas. |
| PR7-R2-W2 | ADVERTENCIA | A + B | `frontend/src/shared/components/AppShell.vue:264,275` | `#mobile-admin-drawer` usa `bottom-[80px]` sin `+ env(safe-area-inset-bottom)` (solapa `bnav`) y `<main>` mantiene `pb-[96px]` sin *safe-area*. | Usar `bottom-[calc(80px+env(safe-area-inset-bottom))]` y `pb-[calc(96px+env(safe-area-inset-bottom))]`. |
| PR7-R2-W3 | ADVERTENCIA | A + B | `frontend/src/app/router.ts:22-29` y `frontend/src/shared/api/client.ts:45-60,119-136` | `sanitizeRedirectPath()` y `assertSafeRelativePath()` permiten controles ASCII (`\t`, `\n`, `\r`, `\x00-\x1f`), por lo que `/\t/evil.com` se resuelve a `//evil.com`. Además, `assertSafeRelativePath()` no exige `/api/`, `parseRetryAfter('   ')` devuelve `0` y `fetchCsrfToken()` no envuelve `TypeError` en `ApiError(0, 'ERROR_RED')`. | Rechazar caracteres de control ASCII, exigir prefijo `/api/` para CSRF, hacer `.trim()` antes del check en `parseRetryAfter()` y normalizar `TypeError` en `fetchCsrfToken()`. |
| PR7-R2-W4 | ADVERTENCIA | A + B | `frontend/src/app/style.css:1-147` | `@import 'tailwindcss';` aparece en L147 después de 16 bloques `@font-face` (debe precederlos según CSS Cascading). `font-weight: 900` aliasa `-800-.woff2` y `700` aliasa `-500-.woff2`. | Mover `@import 'tailwindcss';` a la línea 1; verificar tablas `fvar` y declarar rangos variables (`800 900`, `500 700`) o incluir archivos dedicados. |
| PR7-R2-W5 | ADVERTENCIA | B (verificado ECMA-402) | `frontend/src/shared/utils/datetime.ts:10-11,18-19` | `hour12: false` junto con `hourCycle: 'h23'` hace que `hour12` invalide `hourCycle` según ECMA-402. | Eliminar `hour12: false` y conservar únicamente `hourCycle: 'h23'`. |
| PR7-R2-W6 | ADVERTENCIA | A | `frontend/src/shared/components/BaseButton.vue:35-55` | Defectos latentes: `focusRingClass` depende solo de `props.onBone` (no de la variante), y `danger-outline` fija `alert-bone` incluso sobre fondo oscuro. | Derivar el color del anillo y `danger-outline` considerando variante + `onBone`. |
| PR7-R2-S1 | SUGERENCIA | A + B | `AppShell.vue:105-116,240-303`, `BaseButton.vue:84-99`, `CatalogoView.vue:109,130-137` | Controles móviles de `34px`/`36px` frente a piso `44px`, cierre con `Escape`/foco y `max-h` en drawer móvil, estado `disabled`/`loading` en rama `RouterLink` de `BaseButton`, y `min-w-0` en celdas del grid del drawer. | Pulir en la siguiente iteración de UI. |

---

## 5. Decisión Final

De acuerdo con las reglas de `judgment-day` (segunda revisión acotada con hallazgos severos remanentes), ambos PRs cierran en **`JUDGMENT: ESCALATED ⚠️`**. Se recomienda corregir exclusivamente el bloqueador crítico de cada PR (`PR6-R2-C1`/`C2` en PR #6 y `PR7-R2-C1` en PR #7) junto con las advertencias de seguridad/layout listadas, ejecutar las suites con PostgreSQL y licencia SixLabors, y hacer `commit`/`push` para el merge.
