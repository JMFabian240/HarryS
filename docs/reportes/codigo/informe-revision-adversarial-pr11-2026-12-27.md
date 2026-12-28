# Informe de Revisión Adversarial e Impacto — PR #11 (`feat/e1-f1-notifications`)

## 1. Encabezado y Metadatos

| Campo | Valor |
| --- | --- |
| **Objetivo** | PR #11 (`feat/e1-f1-notifications` → `main`) — Entrega 1, Tarea T3 (`Notifications`, `MailKit 5.1.0`, cascada SMTP, `OutboxWorker`, `CONC-05`) |
| **Repositorio** | `JMFabian240/HarryS` |
| **Base (`origin/main`)** | `665e0e43c55e8d2a34a28066be7656a7f243c54d` |
| **Head** | `0ee7e5de3436f90e4a6684db68a285a1b2e103e9` (2 commits: `8573ec7e`, `0ee7e5de`; 21 archivos, `+3518/-9`) |
| **Fecha** | `2026-12-27` |
| **Metodología** | Análisis de impacto/regresión contra `origin/main` + revisión adversarial dual ciega Judgment Day (`jd-judge-a` + `jd-judge-b`, Ronda 1) + verificación línea por línea del orquestador |
| **Skill resuelta** | `.agents/skills/security-audit/SKILL.md` (`paths-injected`) |
| **Estado de CI** | `frontend`: PASS (23 s) · `backend`: **FAIL** (55 s, run `52206373415`) |
| **Veredicto Ronda 1** | **`JUDGMENT: ESCALATED ⚠️`** |

**Fuentes de verdad contrastadas:** [alcance-harrys.md](../../alcance-harrys.md) (`RN-27`, `RF-103`–`RF-111`), [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md) (`PS-19`, `PS-26`, `PS-28`, `PS-31`, `PS-34`, `PS-49`), [avisos.yaml](../../api/paths/avisos.yaml), [admin-avisos.yaml](../../api/paths/admin-avisos.yaml), [esquema-referencia-postgresql.sql](../../modelado-de-datos/esquema-referencia-postgresql.sql) (`email_outbox`, `email_proveedor_uso`, `aviso_in_app`, `registro_auditoria`).

**Resumen de conteos (Ronda 1):**
- **Bloqueantes deterministas de CI:** 1 (`PR11-CI1`) + 1 `CRITICAL` de un juez verificado deterministamente (`PR11-S1`).
- **`CRITICAL` confirmados por ambos jueces:** 3 (`PR11-C1`, `PR11-C2`, `PR11-C3`) + 1 mixto `CRITICAL`/`WARNING` confirmado (`PR11-C4`).
- **`CRITICAL` de un juez verificado deterministamente:** 1 adicional (`PR11-S2`).
- **`WARNING` confirmados:** 6 (`PR11-W1`–`PR11-W6`).
- **`WARNING` de un solo juez:** 2 (`Program.cs:58-61`, `AvisosService.cs:52-63`).
- **`SUGGESTION` (informativas):** 6.

---

## 2. Análisis de Impacto, Conflictos y Regresión vs. `origin/main`

- **Conflictos Git:** `MERGEABLE` sin conflictos ni solapamiento con otros PRs abiertos (PR #11 es el único PR abierto).
- **Paridad con Frontend (`frontend/src/features/admin/api.ts`, `OutboxView.vue`):** `GET /api/v1/admin/avisos/outbox` coincide en estructura con `OutboxAdminResponse`, y `AdminNoStoreMiddleware` cubre `/api/v1/admin/avisos/*` con `Cache-Control: private, no-store`. Nota menor: `AvisosService.cs:305` devuelve `limite_mensual = DailyLimit * 30` cuando `MonthlyLimit` es `null`, mientras `OutboxProcessor.cs:349-351` aplica `int.MaxValue`, lo que puede renderizar barras de alerta >100 % en meses de 31 días en `OutboxView.vue`.
- **Regresión en `ConfiguracionAndCliTests` (`backend/src/Harrys.Api/Program.cs:58-61`):** `OutboxWorker` tiene `EnableOutboxWorker = true` por defecto y se registra siempre que `CONNECTION_STRINGS:DEFAULT` esté definido. `ConfiguracionAndCliTests.cs:454-467` levanta `WebApplicationFactory<Program>` con `CONNECTION_STRINGS:DEFAULT` sin desactivar `SMTP:ENABLE_OUTBOX_WORKER`, justo después de que el paso 7 encola una alerta P1 de reinicio TOTP (`CliCommandRunner.cs:526-539`), activando polling en segundo plano y posibles carreras durante la ejecución/disposal de la prueba.
- **Impacto en `CliCommandRunner` (`backend/src/Harrys.Api/Program.cs:33-35`):** `SmtpOptionsValidator.ValidateForEnvironment` se ejecuta antes de `CliCommandRunner.IsCliCommand(args)` (línea 86) y exige `USE_STARTTLS=true` en todo entorno distinto de `Development` (incluido `Testing`). Cualquier error o desconfiguración temporal de `SMTP__*` bloquea comandos de emergencia (`admin-bootstrap`, `admin-reset-totp`, `seed-base`) y `seed-demo` en `Testing` aunque ninguno abre conexión SMTP.
- **Impacto en alerta TOTP de CLI (`backend/src/Harrys.Api/Cli/CliCommandRunner.cs:530`):** El filtro de cuota anónima del 40 % (`PS-34`) usa `ILIKE '%OTP%'` / `Contains("OTP", StringComparison.OrdinalIgnoreCase)`, que coincide por subcadena con `"TOTP"`. Esto descuenta la alerta autenticada `"Alerta de seguridad: TOTP reiniciado por CLI"` (y futuras alertas TOTP `PS-47`/`PS-51`) del cupo anónimo de registro.

---

## 3. Bloqueantes Deterministas de CI

| ID | Ubicación | Origen | Descripción |
| --- | --- | --- | --- |
| `PR11-CI1` | `backend/tests/Harrys.Tests/Concurrency/OutboxConcurrencyAndPolicyTests.cs:614, 627` | CI run `52206373415` | `error CA2026` en `dotnet build -c Release -warnaserror`: `Use 'JsonElement.Parse' instead of 'JsonDocument.Parse(...).RootElement' to avoid resource leaks`. |
| `PR11-S1` | `backend/tests/Harrys.Tests/Concurrency/OutboxConcurrencyAndPolicyTests.cs:868-878` | Judge A (`CRITICAL`) · verificado deterministamente | `LoadConnectionStrings()` lanza `InvalidOperationException` si faltan `CONNECTION_STRINGS__MIGRATIONS` o `CONNECTION_STRINGS__DEFAULT`, sin fallback a `TEST_PG_HOST`, `TEST_PG_PORT`, `POSTGRES_DB`, `HARRYS_OWNER_PASSWORD`, `HARRYS_APP_PASSWORD` exportadas por `.github/workflows/ci.yml:56-62` (a diferencia de `ConfiguracionAndCliTests.cs` e `IdempotencyMiddlewareTests.cs`). Al corregir `CA2026`, las 3 pruebas de la clase fallarán en CI. |

---

## 4. Hallazgos `CRITICAL` Confirmados (Bloqueantes)

| ID | Ubicación | Consenso | Descripción observable y prueba |
| --- | --- | --- | --- |
| `PR11-C1` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:426-495` (también `547-573`, `594-623`, `206-236`, `238-281`) | Ambos jueces `CRITICAL` | `db.ChangeTracker.Clear()` solo se invoca en el camino feliz tras `CommitAsync`, nunca en `finally`/`catch`. Si `SaveChangesAsync` o `CommitAsync` falla (p. ej. `lock_timeout` `55P03` o error transitorio) tras mutar `outboxRow` y `provRow`, el `catch` externo (`151-161`) llama a `RecordTransientFailureAsync` sobre el mismo `HarrysDbContext` sucio. EF Core devuelve las entidades ya mutadas (`EnviadoEn`, `EmailProveedorUsoId`, `Intentos+1`, `CuerpoTexto=null` y `DestinatarioEmail=null` en ARCO por `ApplySensitivePayloadPurge`, y contadores de `provRow` incrementados), persistiendo una fila `PENDIENTE` corrupta con payload P1/ARCO purgado, `Intentos` duplicados y cuota inflada. |
| `PR11-C2` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:68-80, 369-424` | Ambos jueces `CRITICAL` | `ProcessPendingBatchAsync` ignora el retorno `bool` de `TryRenewLeaseAsync` para `claimed[i]`: si la renovación falla porque otro worker ya reclamó el lease vencido o barrió la fila, el ciclo continúa y ejecuta `emailSender.SendAsync`, provocando envío duplicado (`CONC-05`). Además, `SendWithCascadeAsync` no verifica ni renueva el lease entre proveedores SMTP en cascada pese al timeout de 15 s por operación en `MailKitEmailSender`. |
| `PR11-C3` | `backend/src/Harrys.Api/Infrastructure/Email/MailKitEmailSender.cs:125-146` | Ambos jueces `CRITICAL` | `ClassifyQuotaOutcome` deshabilita un proveedor SMTP completo en `email_proveedor_uso.cuota_agotada_hasta` hasta el próximo reinicio diario o mensual ante errores de un solo destinatario o mensaje: todo código `452` (`InsufficientStorage`, incl. `452 4.2.2` buzón lleno o `452 4.5.3`) se clasifica incondicionalmente como cuota agotada, y cualquier `421`/`535`/`550`/`552`/`554` con subcadenas genéricas (`limit`, `quota`, `exceeded`, `daily`, `monthly`, `too many`, p. ej. `552 5.2.2` buzón lleno o `552 5.3.4` tamaño máximo) puede dejar fuera de servicio el relay compartido hasta 24 h o un mes completo. |
| `PR11-C4` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:206-236` | Judge A `CRITICAL` / Judge B `WARNING` (confirmado) | `SweepExpiredPendingRowsAsync` consulta todas las filas `PENDIENTE` vencidas sin `FOR UPDATE SKIP LOCKED`, sin `LIMIT` y sin comprobar lease (`proximo_intento_en`), y actualiza por `id` vía `SaveChangesAsync`. Puede barrer una fila en envío por otro worker (forzando `LeaseLost` y subcontando cuota), sobrescribir `ENVIADO`/`FALLIDO` recién confirmados a `EXPIRADO`, o fallar con `lock_timeout = '2s'` (`55P03`) abortando el tick completo antes de reclamar P1/P2 vigentes. |
| `PR11-S2` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:440-491, 553-570, 600-622, 632-655` | Judge A `CRITICAL` · verificado deterministamente | `MarkSentAndIncrementQuotaAsync`, `MarkExpiredAsync`, `RecordPermanentFailureAsync` y `RecordTransientFailureAsync` verifican el lease mediante un `FirstOrDefaultAsync` sin bloqueo y luego actualizan `email_outbox` vía `SaveChangesAsync` sin `FOR UPDATE` sobre `email_outbox` ni predicado atómico `WHERE estado = 'PENDIENTE' AND proximo_intento_en = @lease` (en contraste con `TryRenewLeaseAsync` y `DeferWithoutConsumingAttemptAsync`). Si otro worker reclama la fila entre el `SELECT` y `SaveChangesAsync`, el worker obsoleto igual incrementa `email_proveedor_uso` y sobrescribe la fila (`CONC-05`). |

---

## 5. Hallazgos `WARNING` Confirmados y de un Solo Juez

### Confirmados por ambos jueces

| ID | Ubicación | Descripción |
| --- | --- | --- |
| `PR11-W1` | `backend/src/Harrys.Api/Infrastructure/Email/MailKitEmailSender.cs:92-122` | `DisconnectAsync(quit: true, ct)` se ejecuta dentro del mismo `try/catch` que `SendAsync`. Si el relay acepta el correo (`250 OK`) y corta o agota tiempo en `QUIT`, se clasifica como `TransientFailure` y se reenvía hasta 5 veces. |
| `PR11-W2` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:115-123, 324-367, 369-423` | `P1Reserve` se valida una sola vez sobre la suma inicial y no se reevalúa por proveedor durante la cascada de failover (P2 puede consumir cuota reservada para P1, `RN-27`). Además, `ProviderAvailability` omite `CuotaAgotadaHasta` y deriva `IsMonthlyExhausted` solo de `enviadosMes >= MonthlyLimit`, provocando bucles de diferimiento diario tras `MonthlyQuotaExhausted` externo y cálculo incorrecto de `usableDailyLimit` para la alerta del 80 %. |
| `PR11-W3` | `backend/src/Harrys.Api/Modules/Notifications/Services/NotificationOutboxService.cs:92-179`, `NotificationsConstants.cs:48-50` | En `VerificarCapacidadAnonimaAsync`: (a) `totalDailyLimit` incluye proveedores en cooldown/agotamiento mensual; (b) `CountAsync` carece de bloqueo o reserva (TOCTOU); (c) `ILIKE '%OTP%'` / `Contains("OTP")` coincide con `"TOTP"` y códigos 2FA de dispositivo (`PS-34`); (d) `EmitDailyAdminAlertIfMissingAsync` llama `BeginTransactionAsync` sin verificar `db.Database.CurrentTransaction is null`, lanzando `InvalidOperationException` si se invoca dentro de una transacción de negocio (`RF-107`). |
| `PR11-W4` | `backend/src/Harrys.Api/Modules/Notifications/Services/AvisosService.cs:256-259` | Multiplicación `int` sin comprobación `(page - 1) * pageSize` produce overflow para valores altos de `page` (`>= 21474838` con `page_size=100`), generando `OFFSET` negativo (`2201X`) y HTTP `500 ERROR_INTERNO`. |
| `PR11-W5` | `backend/src/Harrys.Api/Infrastructure/Email/MailKitEmailSender.cs:97-108` | Errores SMTP `5xx` permanentes no relacionados con cuota (`550 5.1.1 User unknown`, `553`) retornan `TransientFailure`, desperdiciando 5 reintentos y retrasando la purga `PS-49` de payloads P1. |
| `PR11-W6` | `backend/src/Harrys.Api/Program.cs:33-35` | `SmtpOptionsValidator.ValidateForEnvironment` se ejecuta antes de `CliCommandRunner.IsCliCommand(args)` (línea 86), bloqueando CLI de emergencia y `seed-demo` en `Testing`. |

### Reportados por un solo juez (`WARNING`)

- `backend/src/Harrys.Api/Program.cs:58-61` (Judge A): `OutboxWorker` activo por defecto durante `ConfiguracionAndCliTests` (`WebApplicationFactory<Program>` con `CONNECTION_STRINGS:DEFAULT` tras encolar alerta P1 TOTP).
- `backend/src/Harrys.Api/Modules/Notifications/Services/AvisosService.cs:52-63` (Judge A): `MarcarAvisoLeidoAsync` omite el predicado de ventana activa (`IniciaEn <= nowUtc && (ExpiraEn == null || ExpiraEn > nowUtc)`) que sí aplica `ListarAvisosAsync`.

---

## 6. Sugerencias (`SUGGESTION` / Informativas)

- `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:493`: Aislar excepciones de `CheckAndEmitDailyQuotaAlertAsync` para que un fallo en la alerta no dispare el `catch` externo y reporte como `Deferred` un correo ya enviado.
- `backend/src/Harrys.Api/Modules/Notifications/Endpoints/AvisosEndpoints.cs:16-31`: Un principal autenticado con claim de ID inválido cae silenciosamente a listado anónimo en vez de retornar `401 SESION_REQUERIDA`, y `PATCH /{avisoId}/leer` asigna `CacheControl` directo en lugar de `Response.OnStarting` (expuesto a `ClearCacheHeaders` en excepciones no controladas).
- `backend/src/Harrys.Api/Modules/Notifications/Endpoints/AdminAvisosEndpoints.cs:15-18`: `POST /api/v1/admin/avisos` no rechaza claves JSON duplicadas (a diferencia de `ConfiguracionPatchParser` en T2).
- `backend/src/Harrys.Api/Modules/Notifications/Services/AvisosService.cs:20-49, 305`: `ListarAvisosAsync` no acota avisos personales leídos históricos; `ListarOutboxAdminAsync` reporta `limite_mensual = DailyLimit * 30` cuando `MonthlyLimit` es `null`.
- `backend/src/Harrys.Api/Common/Email/SmtpOptions.cs:61`: `MailAddress.TryCreate` acepta `"Nombre <correo>"` aunque `MailKitEmailSender` pasa `options.From` como dirección pura a `MailboxAddress`.
- `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:151-161`: `ArgumentException` de `EmailHeaderValidator.EnsureNoCrLf` en filas insertadas directo en BD se reintenta 5 veces como fallo transitorio en lugar de marcarse como `FALLIDO` permanente.

---

## 7. Resumen de Veredicto (Judgment Day)

```yaml
target_identity: "JMFabian240/HarryS#11@0ee7e5de3436f90e4a6684db68a285a1b2e103e9"
round: 1
confirmed:
  - PR11-C1
  - PR11-C2
  - PR11-C3
  - PR11-C4
suspect:
  - PR11-S1  # verificado deterministamente contra ci.yml
  - PR11-S2  # verificado deterministamente en OutboxProcessor.cs
contradictions: []
info:
  - PR11-W1
  - PR11-W2
  - PR11-W3
  - PR11-W4
  - PR11-W5
  - PR11-W6
  - "Program.cs:58-61 (single-judge WARNING)"
  - "AvisosService.cs:52-63 (single-judge WARNING)"
  - "6 SUGGESTION items"
ci_blockers:
  - PR11-CI1
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: escalated
skill_resolution: "paths-injected — .agents/skills/security-audit/SKILL.md"
```

**JUDGMENT: ESCALATED ⚠️**
