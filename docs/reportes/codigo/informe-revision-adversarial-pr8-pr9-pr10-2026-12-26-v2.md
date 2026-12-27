# Informe de Revisión Adversarial e Impacto — PR #8, PR #9 y PR #10 (Ronda 2)

- **Fecha:** 2026-12-26
- **Repositorio:** `JMFabian240/HarryS`
- **Base común (`origin/main`):** `02007c3c9e2543cd5121b820782c4fffec63cd0a`
- **Método:** **Judgment Day — Ronda 2** (re-juicio adversarial ciego acotado `jd-judge-a` + `jd-judge-b` por PR sobre el ledger congelado de Ronda 1 y el delta de corrección).
- **Informe previo (inmutable):** [informe-revision-adversarial-pr8-pr9-pr10-2026-12-26.md](./informe-revision-adversarial-pr8-pr9-pr10-2026-12-26.md)
- **Skills cargadas por jueces:** `impeccable`, `security-audit`, `api-contract-design`.
- **Inmutabilidad:** Archivo de solo agregación (*append-only*); no modifica el informe de Ronda 1.

## 1. Resumen Ejecutivo

| PR | Rama | Commit HEAD (delta R2) | Checks CI | Conflictos Git | Hallazgos R1 `CRITICAL` | Regresiones / Pendientes R2 | Veredicto Ronda 2 |
|---|---|---|---|---|---|---|---|
| **#8** | `feat/e1-ui-admin` | `15ff290df435f7d0e2473023bae5c49d34d3a827` (`87f544e..15ff290`) | `backend` + `frontend` SUCCESS | Ninguno (`MERGEABLE`, sin superposición) | `PR8-C1`, `PR8-C2`, `PR8-C3` **RESUELTOS** | 1 regresión mixta (`CRITICAL` Juez B / `WARNING` Juez A) en `FinanzasView.vue:537-559` + 3 `WARNING` confirmados + 3 `WARNING` de un juez | **ESCALATED** |
| **#9** | `feat/e1-ui-tienda` | `995ce033bb1db814ba83bcc6c368c14f3e66278f` (`5aa0fc9..995ce03`) | `backend` + `frontend` SUCCESS | Ninguno (`MERGEABLE`, sin superposición) | `PR9-C1`, `PR9-M1`, `PR9-M2` (núcleo) **RESUELTOS** | 0 `CRITICAL`, 0 contradicciones; 3 `WARNING` confirmados + 1 de un juez (informativos) | **APPROVED** |
| **#10** | `feat/e1-f0-base-cli` | `b71be735f14375a2d823fc7d14d725b05c64dc33` (`6ef5463..b71be73`) | `backend` **FAILURE** (`ConfiguracionAndCliTests.cs:469`) / `frontend` SUCCESS | Ninguno (`MERGEABLE`, sin superposición) | N/A (0 en R1) | 1 regresión `CRITICAL` confirmada por ambos jueces (`GlobalExceptionHandler.cs:33-37` + `Program.cs:85-86`) + 3 `WARNING` (parcial PS-06 / diferidos a T4) | **ESCALATED** |

> **Nota sobre presupuesto Judgment Day:** Con esta Ronda 2 se completa el ciclo de re-juicio acotado (máximo dos rondas). No se extiende el presupuesto para una tercera ronda automática.

---

## 2. PR #8 — `feat/e1-ui-admin` (`JUDGMENT: ESCALATED`)

### Hallazgos de Ronda 1 verificados como resueltos

- **`PR8-C1` (`InventarioView.vue`):** `guardarProducto()` normaliza con `String(prodForm.tope_demanda_diario ?? '').trim()`, valida entero `>= 1` y ejecuta dentro del `try/catch` con error visible.
- **`PR8-C2` (`VentaDirectaView.vue`):** `confirmarVenta()` canoniza y ordena las líneas del carrito antes de comparar con `lastAttemptPayload` y rota `idempotencyKey` si el borrador cambia tras un fallo.
- **`PR8-C3` secuencial (`InventarioView.vue`):** `abrirVinculos()` limpia `vinculos.value = []` al abrir/cerrar, muestra `vinculoError` dentro del propio modal y deshabilita `Agregar`/`Guardar` cuando `vinculoLoadError` es `true`.
- **Otros `WARNING` de Ronda 1 resueltos:** fallback RFC 4122 UUID v4 en `helpers.ts`; paginación en `VentaDirectaView`, `InventarioView`, `CuentasView`, `FinanzasView` y `OutboxView` (salvo la regresión en Rotación detallada abajo); recarga tras `PUT` en `HorariosView`, validación de `corte_minutos_previo` y preservación de horas `null` en días inactivos; validación numérica en `ConfiguracionView` y `existencia_contada` en `InventarioView`; limpieza de `costoAsignadoPesos` al cambiar `MIX` → `PAQUETE`; guarda `entidad === 'PRODUCTO'` en `cargarTodo()`; `step` condicional; `min-w-0 w-full` en selects de `entradas`/`vinculos`; `role="tablist"`/`role="tab"`/`aria-selected` y `focus-within` en label de archivo; recarga de cuentas y badge `c.activo` tras `reiniciar-totp` en `CuentasView`; validación estricta de enteros en anulación, limpieza de `clienteSeleccionado` al editar búsqueda y remoción de `Idempotency-Key` cruda en el ticket de `VentaDirectaView`.

### Regresión introducida en Ronda 2 (contradicción `CRITICAL` Juez B / `WARNING` Juez A)

1. **`frontend/src/features/admin/FinanzasView.vue:537-559`**
   - **Problema:** Se pegó por error el bloque de paginación de Auditoría (`auditoriaPage`, `auditoriaTotal`, `AUDITORIA_PAGE_SIZE`, `cargarAuditoria(...)`) dentro de `<section v-show="tabActiva === 'rotacion'">`. `GET /api/v1/admin/reportes/rotacion` (`getRankingRotacion()`) devuelve un arreglo sin paginación. Al abrir `Rotación` tras cargar `Auditoría` con más de 20 registros, muestra el contador de páginas de Auditoría y al pulsar `Anterior`/`Siguiente` dispara peticiones a `/api/v1/admin/reportes/auditoria` mutando el estado de Auditoría sin paginar Rotación.
   - **Corrección sugerida:** Eliminar el bloque de paginación de la pestaña `Rotación` (mantenerlo solo en `Auditoría`) y añadir una prueba que visite `Rotación` después de cargar `Auditoría` con `total > 20`.

### Hallazgos `WARNING` confirmados por ambos jueces

1. **`frontend/src/features/admin/HorariosView.vue:71-136` (regresión introducida):** `cupoError` es una única `ref` compartida entre todos los días y ventanas que nunca se limpia en `eliminarVentana()` ni en `cargarHorarios()`. Ingresar un `cupo_maximo` inválido y luego eliminar esa ventana o pulsar `Recargar` deja `guardarSemana()` bloqueado. Además, una entrada no numérica asigna `Number.NaN` a `ventana.cupo_maximo`, que se renderiza visualmente vacío (`Sin límite`) mientras sigue bloqueando el guardado.
2. **`CuentasView.vue:661-669`, `InventarioView.vue:1675-1683`, `ConfiguracionView.vue:587-595` (parcial R1):** Los modales incorporaron `aria-labelledby`, `tabindex="-1"` y `@keydown.escape`, pero abrir un modal no mueve el foco al diálogo ni implementa *focus trap* / restauración de foco; pulsar `Escape` inmediatamente tras abrir no cierra el diálogo si el foco sigue en el botón disparador.
3. **`frontend/src/features/admin/InventarioView.vue:469-497` (residual R1):** `abrirVinculos()` carece de guarda de secuencia o validación de producto activo tras `await listarVinculosInsumosProducto(producto.id)`. Un `GET` lento del producto A que resuelva después de cerrar y abrir el producto B puede sobrescribir `vinculos.value`, `vinculoError` o `vinculoLoadError` de B.

### Hallazgos `WARNING` reportados por un juez

- **`CuentasView.vue:172-173` y `ConfiguracionView.vue:174-192`:** Los handlers de error en modales escriben simultáneamente en el error del modal y en `error` de la página; al cerrar el modal solo se limpia el error del modal, dejando una alerta obsoleta en la vista subyacente.
- **`CuentasView.vue:402-408`:** `SearchInput` enlaza `@clear="cargarCuentas"` sin pasar página `1`; al limpiar la búsqueda desde la página 2+, recarga la página anterior en vez de reiniciar a la página 1.
- **`FinanzasView.vue:75-160`:** Los retornos tempranos por validación ocurren antes de incrementar `activeRequestSeq` y sin asignar `cargando.value = false`; cambiar desde una pestaña con petición lenta en vuelo a otra con fechas inválidas deja `cargando` en `true` y permite que un error tardío sobrescriba la alerta de validación.

### `SUGGESTION`

- Aplicar `min-h-[34px]` a los botones `Editar` de las tablas de Categorías e Insumos en `InventarioView.vue:1099-1105, 1210-1216`.
- Tener presente que el filtrado cliente de `VentaDirectaView.vue:68-79` opera solo sobre la página cargada (`PRODUCTOS_PAGE_SIZE = 50`).
- Agregar pruebas de regresión en `t15-admin-ops.test.ts` (ausencia de paginación en `Rotación` tras cargar `Auditoría`) y en `t15-admin-views.test.ts` (`cupo_maximo` inválido seguido de `eliminarVentana`/`cargarHorarios`).

---

## 3. PR #9 — `feat/e1-ui-tienda` (`JUDGMENT: APPROVED`)

No se encontraron hallazgos `CRITICAL` ni contradicciones. Los hallazgos de Ronda 1 quedaron resueltos y CI está en verde (`backend` + `frontend` SUCCESS).

### Hallazgos de Ronda 1 verificados como resueltos

- **`PR9-C1` (`LoginView.vue:63-74`):** Llama `authStore.limpiarSesion()` (resetea CSRF y limpia `requiereTotp`, `requiereCambioPassword` y `usuario`) antes de navegar a `/verificar-2fa` sin `modo=enrolar`.
- **`PR9-M1` (`CuentaView.vue:166`):** Llama `resetCsrfCache()` tras `cambiarPassword()` y antes de `cargarDatosCuenta()` (verificado en `t14-cuenta.test.ts`).
- **`PR9-M2` (núcleo, `Verificar2FaView.vue:142, 152-179`):** Llama `resetCsrfCache()` tras `activarTotp()` y muestra errores lanzados por `authStore.cargarPerfil()` con botón `btn-reintentar-perfil`.
- **Otros `WARNING` de Ronda 1 resueltos:** `CatalogoView` separa `errorCopiarClabe` de `errorBanco`, añade `AbortController` + `bancoSeq`, distingue `401`/`403`, hidrata perfil al montar y elimina `PowerMeter`; `CuentaView` valida `otpauth://`, muestra `progreso_rehab_*` independiente de `bloqueo_*`, evita doble `cargarPerfil()` bajo PS-14 inicializado, deshabilita formularios secundarios bajo PS-14 y formatea `429 Retry-After`; `RegistroView` deshabilita `acepta_privacidad` hasta cargar `aviso`, valida inputs antes de endpoints con *rate limit* y muestra `429 Retry-After`; `RecuperarPasswordView` llama `limpiarSesion()` tras `restablecerPassword()`, valida email y muestra `429 Retry-After`; `LoginView` convierte `codigoArranque` a mayúsculas y lo limpia al colapsar; `t14-cuenta.test.ts` elimina `if (disableBtn.exists())`.

### Hallazgos `WARNING` confirmados por ambos jueces (informativos)

1. **`frontend/src/features/catalogo/CatalogoView.vue:221-245` (introducido):** En una recarga en frío autenticada de `/` (`!authStore.inicializado`), `authStore.cargarPerfil()` actualiza `usuario`, lo cual dispara `watch(() => authStore.estaAutenticado)` invocando `cargarDatosBancarios()`, y luego `onMounted` vuelve a invocar `await cargarDatosBancarios()`, abortando la primera petición en vuelo o disparando un segundo `GET /api/v1/catalogo/datos-bancarios`.
2. **`frontend/src/features/auth/CuentaView.vue:400-575` (parcial PS-14):** Cuando `/cuenta` se recarga con `403 CAMBIO_PASSWORD_REQUERIDO` y `authStore.usuario === null` (`rolConocido === null`), el banner superior menciona correctamente 16/8 caracteres, pero el badge de rol sigue mostrando `CLIENTE`, el texto del formulario indica *"Mínimo 8 caracteres para tu cuenta de cliente."*, la etiqueta muestra `(mín. 8)` y la validación cliente `minlength` usa `8` en lugar de copy neutro / `16` para `ADMIN`.
3. **`frontend/src/__tests__/t14-tienda-auth.test.ts:822-875` (introducido):** El test de regresión de `PR9-M2` declara e incrementa `csrfFetches`, pero nunca realiza una aserción sobre ese contador ni ejecuta una mutación posterior que verifique el refetch del token CSRF tras `activarTotp()`.

### `WARNING` / `SUGGESTION` residuales

- **`Verificar2FaView.vue:152-179`:** Un `403 TOTP_REQUERIDO` o `401` en `authStore.cargarPerfil()` no lanza excepción (retorna `null`), por lo que `handleContinuarDespuesDeCodigos()` cae a `router.push('/cuenta')` y rebota silenciosamente vía guard; además `btn-confirmar-codigos` omite `:loading="enviando"`.
- **`RecuperarPasswordView.vue:55-68`:** Con `novalidate` en el formulario, `handleRestablecer()` solo valida `!tokenTrim` y no `minLength: 16` según `RestablecerPasswordRequest`.
- **`CuentaView.vue:443-453`:** `v-if="perfil.progreso_rehab_compras"` / `apartados` oculta el valor `0` (mínimo válido en esquema) cuando está bloqueado.
- **`CatalogoView.vue:180-188, 237-240`:** Mapea cualquier `403` a `bancoNoPermitido` sin inspeccionar `error.code`, y `onMounted` captura errores de `cargarPerfil()` sin registro en log.
- **`t14-tienda-auth.test.ts:503-533`:** El test de `PR9-C1` verifica la llamada a `limpiarSesion()` en lugar de un refetch real de `/api/v1/auth/csrf`.

---

## 4. PR #10 — `feat/e1-f0-base-cli` (`JUDGMENT: ESCALATED`)

### Regresión `CRITICAL` confirmada por ambos jueces (causa del fallo de CI `backend`)

1. **`backend/src/Harrys.Api/Common/Errors/GlobalExceptionHandler.cs:33-37` + `Program.cs:85-86`**
   - **Problema:** Asignar `httpContext.Response.Headers.CacheControl = "private, no-store"` de forma directa dentro de `GlobalExceptionHandler.TryHandleAsync` no sobrevive al envío de respuesta: `ExceptionHandlerMiddlewareImpl` registra `Response.OnStarting(ClearCacheHeaders, ...)` antes de invocar `TryHandleAsync`, y ese callback sobrescribe `Cache-Control` a `no-cache,no-store` (eliminando `private`) además de fijar `Pragma: no-cache` y `Expires: -1`. Esto deja sin resolver el hallazgo `#4` de Ronda 1 (`PS-23`) en respuestas de excepción (`400`, `404`, `409 55P03`, `500`) y provoca el fallo exacto de GitHub CI en `ConfiguracionAndCliTests.cs:469` (`Assert.True(res.Headers.CacheControl?.Private == true && res.Headers.CacheControl?.NoStore == true)` → `False`).
   - **Corrección recomendada:** Registrar un middleware ligero **antes** de `app.UseExceptionHandler()` en `Program.cs` que, para rutas `/api/v1/admin`, adjunte un callback `context.Response.OnStarting` fijando `Cache-Control: private, no-store`. Debido al orden LIFO de `Response.OnStarting`, se ejecutará después de `ClearCacheHeaders` y cubrirá también respuestas de `UseStatusCodePages` (`401`/`403`/`404`/`405`). Nota: registrar `OnStarting` dentro de `TryHandleAsync` seguiría perdiendo frente a `ClearCacheHeaders` por el orden LIFO.

### Hallazgos de Ronda 1 verificados como resueltos

- **`#1` (`ConfiguracionService.cs:15-21, 68-87, 117-130`):** Redacta `banco`, `titular`, `clabe_o_cuenta` y `referencia_instruccion` con `[REDACTADO]` y evita persistir objetos `antes`/`despues` completos con datos bancarios en `registro_auditoria`.
- **`#5` orden de validación (`CliCommandRunner.cs:86-127`):** Prevalida username, email y contraseña antes de abrir la transacción en `SeedBaseAsync`.
- **`#6` (`CliCommandRunner.cs:62-66`):** Rechaza argumentos adicionales (`args.Length > 1`).
- **`#7` (`CliCommandRunner.cs:513-525`):** `AdminResetTotpAsync` encola alerta `P1` en `email_outbox` de forma atómica.
- **Sugerencias resueltas:** `ClearPassword = true` en `Argon2idPasswordHasher.cs:32`; `await using var app` en `Program.cs:62`; movimiento inicial `ENTRADA_PAQUETE` y validación de unicidad por `Email`/`Username`/`Telefono` en `SeedDemoAsync`.

### Hallazgos `WARNING` pendientes o diferidos

- **`CliCommandRunner.cs:28-36` (`#3` parcial):** `CommonWeakPasswords` solo contiene 6 literales fijos en lugar de la lista local de 10 000 contraseñas comunes requerida por `PS-06` (sí se agregaron máximo 128 y rechazo por igualdad con usuario/correo).
- **`ConfiguracionEndpoints.cs:15-83` (`#2` diferido a T4):** Sigue usando verificación manual `RequireAdmin(ctx)` sin `.RequireAuthorization("AdminOnly")`, CSRF/Origin (`PS-15`) ni `RateLimiter` (`PS-33` / `429`). Falla cerrado con `401` mientras no exista middleware de auth en `Program.cs`.
- **`CliCommandRunner.cs:502-511` (`#8` diferido a T4):** `evento_seguridad.identificador_hash` e `ip_hash` siguen usando SHA-256 sin clave/sal (`Sha256Hex`) hasta incorporar HMAC con Data Protection en T4.

### `SUGGESTION`

- Pre-chequear colisiones de unicidad de `username`, `email` y teléfono antes de insertar `configuracion_sistema` en `SeedBaseAsync` para eliminar el caso borde residual de la secuencia `id = 1`.
- Ampliar aserciones en `ConfiguracionAndCliTests.cs` para `Cache-Control` en `415`/`404`/`409`/`500`, contraseña `> 128` o igual a usuario/correo, `admin-reset-totp --help` y redacción de `Titular`/`ReferenciaInstruccion`.

---

## 5. Conclusión

- **PR #8 (`feat/e1-ui-admin`):** `JUDGMENT: ESCALATED` — Los 3 `CRITICAL` de Ronda 1 quedaron resueltos; corregir la regresión de paginación en `FinanzasView.vue:537-559` y el bloqueo de `cupoError` en `HorariosView.vue:71-136` (más foco/secuencia recomendados) antes de fusionar.
- **PR #9 (`feat/e1-ui-tienda`):** `JUDGMENT: APPROVED` — Sin hallazgos `CRITICAL` ni contradicciones, CI en verde. Los 3 `WARNING` informativos pueden corregirse en este PR o en seguimiento inmediato.
- **PR #10 (`feat/e1-f0-base-cli`):** `JUDGMENT: ESCALATED` — Corregir `Cache-Control: private, no-store` moviendo el `Response.OnStarting` a un middleware previo a `app.UseExceptionHandler()` en `Program.cs` para resolver el fallo de CI en `ConfiguracionAndCliTests.cs:469` y cerrar `PS-23`.
