# Informe de Revisión Adversarial e Impacto — PR #8, PR #9 y PR #10

- **Fecha:** 2026-12-26
- **Repositorio:** `JMFabian240/HarryS`
- **Base común (`origin/main`):** `02007c3c9e2543cd5121b820782c4fffec63cd0a`
- **Método:** Análisis de impacto/regresión contra `main` y contratos OpenAPI + **Judgment Day** (revisión adversarial ciega dual `jd-judge-a` + `jd-judge-b` por PR, **Ronda 1**).
- **Skills cargadas por jueces:** `impeccable`, `security-audit`, `api-contract-design`.
- **Inmutabilidad:** Este informe es de solo agregación (*append-only*) y complementa los informes previos de [PR #6 y PR #7 (Ronda 1)](./informe-revision-adversarial-pr6-pr7-2026-12-26.md) y [PR #6 y PR #7 (Ronda 2)](./informe-revision-adversarial-pr6-pr7-2026-12-26-v2.md).

## 1. Resumen Ejecutivo

| PR | Rama | Commit HEAD | Archivos | Checks CI | Conflictos Git | Confirmados (`CRITICAL`) | Sospechosos / `WARNING` | `SUGGESTION` | Veredicto Judgment Day |
|---|---|---|---|---|---|---|---|---|---|
| **#8** | `feat/e1-ui-admin` | `87f544e6a1aa4411b9c11b323a2d56710c74ab22` | 11 | `backend` + `frontend` SUCCESS | Ninguno (`MERGEABLE`) | **3** | 12 | 4 | **ESCALATED** |
| **#9** | `feat/e1-ui-tienda` | `5aa0fc951e3a388da87a3b168da7a2f225e75132` | 10 | `backend` + `frontend` SUCCESS | Ninguno (`MERGEABLE`) | **1** (+2 contradicción `CRITICAL`/`WARNING`) | 8 | 6 | **ESCALATED** |
| **#10** | `feat/e1-f0-base-cli` | `6ef5463a2177aa9029df00e0b9b3f5cf42e3511a` | 17 | `backend` + `frontend` SUCCESS | Ninguno (`MERGEABLE`) | **0** | 8 (3 confirmados + 5 sospechosos) | 6 | **APPROVED** |

### Análisis de impacto cruzado entre PRs y `main`

- **Superposición de archivos:** Cero archivos compartidos entre PR #8, PR #9 y PR #10.
- **Merge base:** Los tres PRs parten exactamente del mismo commit de `origin/main` (`02007c3c9e2543cd5121b820782c4fffec63cd0a`) y son `MERGEABLE` (`CLEAN`).
- **Alineación cruzada:** Los PRs #8 y #9 consumen correctamente la infraestructura de PR #7 (`apiRequest`, `resetCsrfCache`, `authStore`, `router.ts` con precedencia PS-39/PS-14). PR #10 se integra en `Program.cs` sin romper `IdempotencyMiddleware` ni `/api/v1/health` de PR #6.
- **Nota de verificación:** La inspección de los 6 jueces fue estática de solo lectura; el estado de CI de GitHub (`backend` + `frontend`) figura en `SUCCESS` para los tres PRs. Los hallazgos críticos confirmados fueron verificados línea por línea por el orquestador.

---

## 2. PR #8 — `feat/e1-ui-admin` (`JUDGMENT: ESCALATED`)

### Hallazgos `CRITICAL` confirmados por ambos jueces

1. **`PR8-C1` — `frontend/src/features/admin/InventarioView.vue:305-307`**
   - **Problema:** `guardarProducto()` ejecuta `prodForm.tope_demanda_diario.trim()` fuera del `try/catch`, mientras `<input id="inv-prod-tope" type="number" v-model="prodForm.tope_demanda_diario">` (líneas 803-809) hace que Vue 3 convierta el valor a `number`. Cualquier entrada numérica lanza `TypeError: prodForm.tope_demanda_diario.trim is not a function`, bloqueando el guardado sin mostrar error. Además, valores `< 1` se convierten silenciosamente a `null` en lugar de validar `minimum: 1`.
   - **Corrección sugerida:** Normalizar con `String(prodForm.tope_demanda_diario ?? '').trim()`, validar entero `>= 1` cuando no esté vacío y mover la validación dentro del manejo de errores visible.

2. **`PR8-C2` — `frontend/src/features/admin/VentaDirectaView.vue:187-218`**
   - **Problema:** Tras un fallo en `confirmarVenta()` (`400`/`409`/timeout), modificar el carrito, el tipo de cliente, el cliente seleccionado o el método de pago no rota `idempotencyKey`. El siguiente intento reenvía la misma `Idempotency-Key` con un cuerpo distinto, provocando `422 Unprocessable Entity` según `docs/api/components/parameters/common.yaml:24-30` hasta descartar manualmente el borrador.
   - **Corrección sugerida:** Mantener la misma clave solo mientras el payload serializado sea idéntico al último intento fallido; rotar `idempotencyKey` automáticamente si cambia el carrito, cliente o método de pago.

3. **`PR8-C3` — `frontend/src/features/admin/InventarioView.vue:418-436`**
   - **Problema:** `abrirVinculos(producto)` asigna `vinculoProducto.value = producto` sin limpiar `vinculos.value = []` antes de `listarVinculosInsumosProducto(producto.id)`. Si la carga del producto B falla (con el banner de error oculto detrás del modal `z-50`), el modal muestra los insumos del producto A y permite guardar (`PUT`) sobrescribiendo los vínculos del producto B.
   - **Corrección sugerida:** Limpiar `vinculos.value = []` al abrir el modal, mostrar el error dentro del propio modal y deshabilitar el botón de guardado cuando la carga falle.

### Hallazgos `WARNING` relevantes

- **Errores ocultos detrás de modales `z-50`** (`CuentasView.vue:319-326`, `InventarioView.vue:716`, `ConfiguracionView.vue:190`): Los banners `role="alert"` se renderizan en la página subyacente y quedan tapados por el overlay modal.
- **Paginación bloqueada en `page: 1`** (`VentaDirectaView.vue:140-143`, `InventarioView.vue:173-176`, `CuentasView.vue:82-105`, `FinanzasView.vue:92-100`, `OutboxView.vue:51-56`): Registros posteriores a la primera página son inaccesibles.
- **`HorariosView.vue:115-146`:** `guardarSemana()` no recarga `getHorariosAdmin()` tras `PUT`, dejando ventanas nuevas con `id: null`; `corte_minutos_previo` vacío se coerciona a `0` y `cupo_maximo < 1` a `null`; días inactivos con horas `null` se sobrescriben con `'08:00'`/`'18:00'`.
- **`ConfiguracionView.vue:50-82`:** Limpiar inputs `v-model.number` produce `""`, que `construirPatch()` envía como cadena en el JSON Merge Patch. En `InventarioView.vue:621`, `existencia_contada` vacío se convierte silenciosamente en `0`.
- **`CuentasView.vue:212-216`:** Tras `reiniciarTotpClienteAdmin()`, no se invoca `cargarCuentas()`, dejando `TOTP: Activo` obsoleto en pantalla.
- **`VentaDirectaView.vue:228-235` y `488-496`:** `ejecutarAnulacion()` usa `Number.parseInt` (trunca `"12.5"` a `12`); editar `#vd-cliente-search` no limpia `clienteSeleccionado`.
- **`InventarioView.vue:524-548` y `188-193`:** Al cambiar de `MIX` a `PAQUETE` se siguen enviando `costo_asignado_centavos` ocultos; se permite `step="0.001"` para productos enteros; `cargarTodo()` asigna IDs de productos a `bajaForm.id`/`ajusteForm.id` aunque la entidad seleccionada sea `INSUMO`.
- **`helpers.ts:45-58`:** El fallback de `generateIdempotencyKey()` devuelve hex sin guiones ni bits RFC 4122 v4 (violando `format: uuid` de OpenAPI).
- **Accesibilidad y responsive:** Modales sin `aria-labelledby`, `Escape` ni focus trap (`CuentasView.vue:547-730`); tabs sin `role="tablist"`/`role="tab"`/`aria-selected`; `<select>` en grids de `InventarioView.vue:1152-1174` sin `min-w-0 w-full`.
- **Fechas y concurrencia (`FinanzasView.vue:56-100`):** No valida `fecha`/`desde`/`hasta` requeridos ni cancela peticiones obsoletas al cambiar de pestaña.

### `SUGGESTION` (principales)

- Evitar mostrar `Idempotency-Key` cruda en el ticket (`VentaDirectaView.vue:595-597`).
- Añadir `overflow-x-auto`/`shrink-0` en tabs de `CuentasView.vue:289-317` y mostrar estado `c.activo`.
- Aumentar altura de botones compactos de tabla (`~24px`) hacia `34px`/`44px` (`DESIGN.md`) y añadir foco visible al `<input type="file" class="sr-only">`.
- Ampliar `t15-admin-views.test.ts` y `t15-admin-ops.test.ts` para cubrir `#inv-prod-tope`, mutación de borrador tras fallo en venta directa, `reiniciar-totp` y errores en modales.

---

## 3. PR #9 — `feat/e1-ui-tienda` (`JUDGMENT: ESCALATED`)

### Hallazgo `CRITICAL` confirmado por ambos jueces

1. **`PR9-C1` — `frontend/src/features/auth/LoginView.vue:64-75`**
   - **Problema:** Cuando `POST /api/v1/auth/login` responde `requiere_segundo_factor: true`, `LoginView` navega a `/verificar-2fa` sin limpiar `authStore.requiereTotp` / `usuario` ni llamar `resetCsrfCache()`. Si un flujo previo de enrolamiento (`enrolar_totp`) o un `403 TOTP_REQUERIDO` dejó `requiereTotp = true` (por ejemplo al pulsar "Regresar al acceso" en `Verificar2FaView.vue:388`), `/verificar-2fa` renderiza modo enrolamiento obligatorio en vez del reto 2FA estándar, bloqueando el inicio de sesión y conservando un token CSRF previo a la transición `__Host-harrys_2fa`.
   - **Corrección sugerida:** Limpiar el estado previo de sesión (`requiereTotp`, `requiereCambioPassword`, `usuario`) y ejecutar `resetCsrfCache()` antes de navegar a `/verificar-2fa`.

### Hallazgos con severidad mixta (`CRITICAL` en Juez B / `WARNING` en Juez A)

2. **`PR9-M1` — `frontend/src/features/auth/CuentaView.vue:150-175`**
   - **Problema:** Tras `POST /api/v1/auth/cambiar-password` (que rota la sesión según PS-02 y `docs/api/paths/auth.yaml`), `handleCambiarPassword` no llama `resetCsrfCache()`. Como `authStore.cargarPerfil()` solo resetea CSRF si cambia `usuario.id`, las siguientes mutaciones del mismo usuario envían un `X-CSRF-TOKEN` obsoleto sin reintento.
3. **`PR9-M2` — `frontend/src/features/auth/Verificar2FaView.vue:119-155`**
   - **Problema:** Tras `activarTotp()` (PS-39), no se llama `resetCsrfCache()`. Además, `handleContinuarDespuesDeCodigos()` captura y silencia cualquier error de `authStore.cargarPerfil()` con un `catch` vacío (contrario a `AGENTS.md` §4), dejando `authStore.requiereTotp = true`, de modo que `router.push('/admin/venta-directa')` o `/cuenta` rebota silenciosamente a `/verificar-2fa`.

### Hallazgos `WARNING` relevantes

- **`CatalogoView.vue:166-178`:** Al fallar `copiarClabe()`, `errorBanco` se asigna sin ocultar `datosBancarios`, pero el bloque `v-else-if="errorBanco"` es mutuamente excluyente con `v-else-if="datosBancarios"`, silenciando el error.
- **`CatalogoView.vue:140-164`:** `cargarDatosBancarios()` no cancela ni secuencia peticiones previas con `AbortSignal`, no llama `authStore.limpiarSesion()` en `401`, confunde `403` (ej. `ADMIN` autenticado en endpoint solo `CLIENTE`) con sesión no iniciada y no resetea `cargandoBanco = false` cuando no hay sesión. (Juez A también señala que al recargar `/` no se hidrata el perfil antes de consultar datos bancarios.)
- **`CuentaView.vue:80-84`:** Al recargar `/cuenta` con `403 CAMBIO_PASSWORD_REQUERIDO` (PS-14) y `usuario === null`, `esAdmin` cae a `false` y `minPasswordLength` a `8` en lugar de `16` para `ADMIN`.
- **`CuentaView.vue:433-444`:** El progreso de rehabilitación (`progreso_rehab_compras` / `progreso_rehab_apartados`) usa `v-else-if` tras `bloqueo_*`, ocultándose precisamente cuando la modalidad está bloqueada (`RN-18`).
- **`RegistroView.vue:85-136` y `423-430`:** El checkbox `acepta_privacidad` permanece habilitado mientras `aviso` es `null` (LFPDPPP / `RN-01`); formularios con `novalidate` envían valores vacíos o malformados directo a endpoints con *rate limit* (`verificar-otp`, `recuperar-password`).
- **Manejo inconsistente de `429 Retry-After`** (`RegistroView.vue`, `Verificar2FaView.vue`, `CuentaView.vue`): Varios handlers descartan `error.retryAfterSeconds`.
- **`RecuperarPasswordView.vue:44-60`:** Tras `restablecerPassword()` (que revoca sesiones según PS-12/PS-43), no se llama `authStore.limpiarSesion()`.
- **Defensa en profundidad (`Verificar2FaView.vue:293-298`, `CuentaView.vue:819-824`):** Validar que `totpSetup.otpauth_uri` comience con `otpauth://` antes de vincular `:href`.

### `SUGGESTION` (principales)

- Convertir `codigoArranque` a mayúsculas en el submit (`LoginView.vue:203`) y limpiar su valor si se colapsa el campo.
- Evitar doble llamada a `cargarPerfil()` al entrar a `/cuenta` bajo PS-14 y deshabilitar formularios secundarios.
- Reemplazar `Math.min(100, stock * 10)` en `PowerMeter` (`CatalogoView.vue:421-425`) para no mostrar porcentajes arbitrarios.
- Eliminar `if (disableBtn.exists())` en `t14-cuenta.test.ts:169-171` y cubrir recarga PS-14 sin `usuario`, fallo de portapapeles, `resetCsrfCache()` tras cambio de contraseña y transición `enrolar_totp -> requiere_segundo_factor`.

---

## 4. PR #10 — `feat/e1-f0-base-cli` (`JUDGMENT: APPROVED`)

No se encontraron hallazgos `CRITICAL` confirmados. Se registran los siguientes `WARNING` y `SUGGESTION` como seguimiento recomendado (especialmente antes/durante T4).

### Hallazgos `WARNING`

1. **`ConfiguracionService.cs:59-112` (confirmado por ambos jueces):** `ActualizarAsync` y `RestablecerFabricaAsync` serializan los objetos completos `antes`/`despues` —incluyendo `titular` y `clabe_o_cuenta`— en `registro_auditoria.snapshot_json` (append-only). Esto contradice `RN-01`/`RF-115` (no almacenar nombres ni datos personales en snapshots de auditoría inmutables).
2. **`ConfiguracionEndpoints.cs:15-83` (confirmado por ambos jueces):** Los endpoints `/api/v1/admin/configuracion` usan validación manual `RequireAdmin(ctx)` sin `.RequireAuthorization("AdminOnly")`, validación CSRF/Origin (`PS-15`) ni `RateLimiter` (`PS-33` / `429`). Aunque hoy fallan cerrado con `401` mientras no exista middleware de autenticación en `Program.cs`, debe conectarse explícitamente en T4.
3. **`CliCommandRunner.cs:76-84` (confirmado por ambos jueces):** `SeedBaseAsync` valida `ADMIN_SEED__PASSWORD` solo por longitud mínima (`>= 16`, `PS-14`), omitiendo las validaciones `PS-06` (máximo 128 caracteres, distinto de usuario/correo y lista de contraseñas comunes).
4. **`ConfiguracionEndpoints.cs:20-83` (Juez B):** `SetNoStore` fija `Cache-Control: private, no-store` antes de posibles excepciones (`ApiDomainException`, `PostgresException 55P03`). `ExceptionHandlerMiddleware` limpia headers antes de `GlobalExceptionHandler.TryHandleAsync`, por lo que respuestas `400`, `404`, `409` y `500` pierden `Cache-Control: private, no-store` (`PS-23`).
5. **`CliCommandRunner.cs:72-92` (Juez A):** `SeedBaseAsync` inserta `configuracion_sistema` y llama `SaveChangesAsync` antes de validar longitudes de `ADMIN_SEED__USERNAME`/`EMAIL` o insertar `usuario`/`cuenta_acceso`. Si ocurre un rollback posterior, la secuencia identity no transaccional consume `id = 1` de forma permanente y bloquea reintentos con `harrys_app` contra `ck_config_singleton`.
6. **`CliCommandRunner.cs:45-60` (Juez A):** `RunAsync` inspecciona solo `args[0]` e ignora argumentos adicionales (`admin-reset-totp --help` o `seed-demo --dry-run` ejecutan mutaciones reales).
7. **`CliCommandRunner.cs:433-455` (Juez A):** `AdminResetTotpAsync` no encola alerta de seguridad `P1` en `email_outbox` (`RN-01` / `PS-47`).
8. **`CliCommandRunner.cs:444-461` (Juez B; Juez A como `SUGGESTION`):** `evento_seguridad.identificador_hash` e `ip_hash` usan SHA-256 sin clave/sal sobre entradas de baja entropía (`username`, `cli:<osUser>`). Recomendable migrar a HMAC-SHA256 con clave de servidor.

### `SUGGESTION` (principales)

- Añadir `NeedsRehash` en `IPasswordHasher`/`Argon2idPasswordHasher` (`PS-05`) y `ClearPassword = true` en `Argon2Config`.
- Usar `await using var app = builder.Build()` en modo CLI para flushing limpio de Serilog (`Program.cs:65-82`), y fallar rápido ante subcomandos CLI con typos en lugar de arrancar el servidor HTTP.
- Registrar movimientos iniciales de inventario en `SeedDemoAsync` (`RN-09`) y verificar unicidad por `Username`/`Telefono` además de `Email`.
- Documentar `415` y `404` (y `maximum: 32767` en campos `SMALLINT`) en `docs/api/paths/admin-configuracion.yaml` y `docs/api/components/schemas/admin-configuracion.yaml`.
- Ampliar `ConfiguracionAndCliTests.cs` para `Cache-Control` en respuestas de error, `lock_timeout` (`409 OCUPADO_REINTENTAR`), límites numéricos y snapshots de auditoría.

---

## 5. Conclusión

- **PR #8:** `JUDGMENT: ESCALATED` — 3 defectos `CRITICAL` confirmados que deben corregirse antes de fusionar.
- **PR #9:** `JUDGMENT: ESCALATED` — 1 defecto `CRITICAL` confirmado (más 2 riesgos de sesión/CSRF con severidad mixta) que deben corregirse antes de fusionar.
- **PR #10:** `JUDGMENT: APPROVED` — Sin defectos `CRITICAL` confirmados; atender los `WARNING` de auditoría sin PII, `Cache-Control` en errores, secuencia identity en `seed-base` y controles `PS-06`/`PS-47` antes o en conjunto con T4.
