# Informe de Revisión Adversarial e Impacto — PR #11 (`feat/e1-f1-notifications`) — Ronda 2

## 1. Encabezado y Metadatos

| Campo | Valor |
| --- | --- |
| **Objetivo** | PR #11 (`feat/e1-f1-notifications` → `main`) — Ronda 2 (re-juicio acotado final Judgment Day) |
| **Repositorio** | `JMFabian240/HarryS` |
| **Base (`origin/main`)** | `665e0e43c55e8d2a34a28066be7656a7f243c54d` |
| **Delta evaluado** | `0ee7e5de3436f90e4a6684db68a285a1b2e103e9..eca74b9dac20210f958a4706c9bc7aeadffd0959` (commit de correcciones `5f6087b7`, 12 archivos de código/pruebas, `+855/-291` incl. reporte R1) |
| **Informe anterior (inmutable)** | [informe-revision-adversarial-pr11-2026-12-27.md](./informe-revision-adversarial-pr11-2026-12-27.md) |
| **Fecha** | `2026-12-27` |
| **Metodología** | Re-juicio acotado dual ciego Judgment Day (`jd-judge-a` + `jd-judge-b`, Ronda 2 final) sobre el ledger congelado de Ronda 1 y el delta de correcciones |
| **Skill resuelta** | `.agents/skills/security-audit/SKILL.md` (`paths-injected`) |
| **Estado de CI (`run 52210440905`)** | `backend`: **PASS** (1 m 24 s) · `frontend`: **PASS** (31 s) |
| **Conflictos Git** | `MERGEABLE` / `CLEAN`, único PR abierto, cero conflictos |
| **Veredicto Terminal (Ronda 2)** | **`JUDGMENT: ESCALATED ⚠️`** |

**Fuentes de verdad contrastadas:** [alcance-harrys.md](../../alcance-harrys.md) (`RN-27`, `RF-103`–`RF-111`), [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md) (`PS-19`, `PS-26`, `PS-28`, `PS-31`, `PS-34`, `PS-49`).

**Resumen de conteos (Ronda 2):**
- **`CRITICAL` confirmados por ambos jueces:** 2 (`PR11-R2-C1` `fix_caused`, `PR11-C3` `unresolved`).
- **`CRITICAL` de un solo juez verificado deterministamente:** 1 (`PR11-R2-S1` `fix_caused`).
- **`WARNING` confirmados por ambos jueces:** 2 (`PR11-W3` `unresolved`/`fix_caused`, `PR11-W6` `unresolved`).
- **`WARNING`/`SUGGESTION` `fix_caused`:** 1 (`PR11-R2-W1`).
- **`SUGGESTION` menores:** 2.
- Presupuesto de 2 rondas de Judgment Day agotado (`terminal_state: escalated`).

---

## 2. Trazabilidad del Ledger de Ronda 1

| Estado | IDs | Detalle |
| --- | --- | --- |
| **RESUELTOS (`RESOLVED`)** | `PR11-CI1`, `PR11-S1`, `PR11-C1`, `PR11-C2`*, `PR11-C4`, `PR11-S2`, `PR11-W1`, `PR11-W2`*, `PR11-W3(a)/(c)`, `PR11-W4`, `PR11-W5`*, warnings de un juez, 6 sugerencias R1 | `CA2026` corregido (`using var doc`), fallback de conexión CI en `LoadConnectionStrings()`, `ChangeTracker.Clear()` en `finally`, `TryRenewLeaseAsync` verificado y renovado en cascada (*pero introdujo `PR11-R2-C1`), `SweepExpiredPendingRowsAsync` con `FOR UPDATE SKIP LOCKED` + `LIMIT` + `activeLeaseCutoff`, bloqueo `FOR UPDATE` + predicado de lease en mutaciones de `OutboxProcessor`, `DisconnectAsync` aislado tras `sendAccepted`, `P1_RESERVE` reevaluado en failover y `CuotaAgotadaHasta` considerado en `ProviderAvailability` (*salvo nota menor en línea 501), `ComputeUsableDailyLimitAsync` y `RegistroOtpPrefix` sin falso positivo `TOTP`, guard `long` contra overflow en `Skip`, `5xx` de destinatario falla rápido (*pero sobre-amplio para `535`/`530`/`502`–`504`, ver `PR11-R2-S1`), `SMTP:ENABLE_OUTBOX_WORKER=false` en `ConfiguracionAndCliTests`, ventana `IniciaEn`/`ExpiraEn` en `MarcarAvisoLeidoAsync`, y las 6 sugerencias de Ronda 1. |
| **NO RESUELTOS / PARCIALES** | `PR11-C3`, `PR11-W3(b)/(d)`, `PR11-W6` | Ver secciones 3 y 4. |

---

## 3. Hallazgos `CRITICAL` Activos (Ronda 2 — Bloqueantes)

| ID | Ubicación | Disposición / Consenso | Descripción observable y prueba |
| --- | --- | --- | --- |
| `PR11-R2-C1` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:150, 173-192, 430-454` | `fix_caused` · **Ambos jueces `CRITICAL`** | `ProcessPendingBatchAsync` pasa la instancia inmutable `item` por valor a `SendWithCascadeAsync`. Cuando `SendWithCascadeAsync` renueva el lease vía `TryRenewLeaseAsync` (`idx > 0` o `leaseHalfLife`), actualiza únicamente su copia local `currentItem`. Si ocurre una excepción tras esa renovación (`ArgumentException`, `55P03`, etc.), los bloques `catch` externos invocan `RecordPermanentFailureAsync(item, ...)` y `RecordTransientFailureAsync(item, ...)` con el `item.LeaseUntilUtc` obsoleto previo a la renovación. Como ambos métodos exigen `WHERE id = @id AND estado = 'PENDIENTE' AND proximo_intento_en = @lease FOR UPDATE`, coinciden con 0 filas y retornan `false`: `intentos` nunca incrementa, `ultimo_error` no se persiste, `MaxDeliveryAttempts = 5` nunca dispara y los payloads P1/ARCO (`PS-19`/`PS-49`/`PS-28`) nunca se purgan, generando un bucle infinito de reintentos cada expiración de lease. |
| `PR11-C3` | `backend/src/Harrys.Api/Infrastructure/Email/MailKitEmailSender.cs:36-52, 192-213` | `unresolved` · **Ambos jueces `CRITICAL`** | `AccountQuotaPhrases` aún incluye frases de throttling transitorio (`"rate limit exceeded"`, `"too many messages"`), el substring sin anclar `"credit"` y `"quota exceeded"` genérico sobre códigos `421`/`450`/`451`/`452`/`535`/`550`/`552`/`554` (incluso ampliado con `450` y `451`). Un límite temporal por segundo/sesión (`421 4.7.0 Too many messages in this session`, `451 4.7.1 Rate limit exceeded`) o un rechazo de contenido/spam que mencione `"credit"` desactiva todo el proveedor SMTP compartido en `email_proveedor_uso.cuota_agotada_hasta` hasta `NextDailyResetUtc` (hasta 24 h). Inversamente, errores reales de cuota de cuenta que mencionen `"recipient"` caen primero en `RecipientOrMessageErrorIndicators` y fallan permanentemente sin failover. |
| `PR11-R2-S1` | `backend/src/Harrys.Api/Infrastructure/Email/MailKitEmailSender.cs:202-218`, `OutboxProcessor.cs:486-490, 732-734` | `fix_caused` · **Judge B `CRITICAL`** (verificado deterministamente) | `ClassifySmtpCommandOutcome` mapea incondicionalmente todo `5xx` no-cuota a `PermanentFailure`, incluidos errores de autenticación, configuración o servidor propios de un proveedor (`535` credenciales expiradas/inválidas, `530`, `534`, `502`, `503`, `504`). Si un solo proveedor falla con `535`, `OutboxProcessor` marca cada correo en cola como `FALLIDO` y purga los cuerpos P1/ARCO en el intento 1 sin hacer failover a los proveedores secundarios sanos ni reintentar. |

---

## 4. Hallazgos `WARNING` Activos (Ronda 2)

| ID | Ubicación | Disposición / Consenso | Descripción |
| --- | --- | --- | --- |
| `PR11-W3` | `backend/src/Harrys.Api/Modules/Notifications/Services/NotificationOutboxService.cs:103-167, 223-283` | `unresolved` / `fix_caused` · **Ambos jueces `WARNING`** | (a) Sin transacción externa (`ownsTx == true`), `VerificarCapacidadAnonimaAsync` hace `CommitAsync` y libera `pg_advisory_xact_lock` antes de que el llamador ejecute `EncolarCorreo` + `SaveChangesAsync`, dejando abierta la carrera TOCTOU del tope 40 % (`PS-34`). (b) Con transacción externa (`ownsTx == false`), cuando se agota el cupo, `EmitDailyAdminAlertIfMissingAsync` ejecuta `db.SaveChangesAsync(ct)` sobre el `DbContext`/transacción del llamador (flusheando entidades no relacionadas y perdiendo el aviso `ALERTA_CUOTA_ANON_40` si el llamador hace rollback para devolver `429`) y sobrescribe `SET LOCAL lock_timeout = '2s'`. |
| `PR11-W6` | `backend/src/Harrys.Api/Program.cs:33-39` | `unresolved` · **Ambos jueces `WARNING`** | `SmtpOptionsBinder.Bind(builder.Configuration)` sigue ejecutándose fuera de `if (!isCliCommand)`. Un entero o booleano malformado en `SMTP__*` lanza `InvalidOperationException` y bloquea comandos CLI de emergencia (`admin-bootstrap`, `admin-reset-totp`, `seed-base`) y `seed-demo`. |
| `PR11-R2-W1` | `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:182-192, 438-442, 493-498, 748-800` | `fix_caused` · Judge B `WARNING` / Judge A `SUGGESTION` | `RecordTransientFailureAsync` devuelve `false` tanto por pérdida de lease como por reintento programado (inflando `deferred++` / `RetriedDeferred` ante lease perdido), y `SendWithCascadeAsync:440` ignora el `bool` de `MarkExpiredAsync` (inflando `expired++`). |

---

## 5. Sugerencias Menores (`SUGGESTION`)

- `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:501-502` (Judge A): Cuando todos los proveedores agotan cuota mensual durante `SendWithCascadeAsync`, `ComputeEarliestReset(allAvailabilities, nowUtc)` lee el snapshot previo a la cascada y difiere a `NextDailyResetUtc` en vez de `NextMonthlyResetUtc` el primer día.
- `backend/src/Harrys.Api/Modules/Notifications/Services/OutboxProcessor.cs:582-596` (Judge B): El `catch (Exception)` alrededor de `CheckAndEmitDailyQuotaAlertAsync` traga la excepción sin registrar log, dejando sin observabilidad los fallos de persistencia de la alerta SMTP del 80 %.

---

## 6. Resumen de Veredicto (Judgment Day)

```yaml
target_identity: "JMFabian240/HarryS#11@eca74b9dac20210f958a4706c9bc7aeadffd0959"
round: 2
confirmed:
  - PR11-R2-C1  # fix_caused (ambos jueces CRITICAL)
  - PR11-C3     # unresolved (ambos jueces CRITICAL)
suspect:
  - PR11-R2-S1  # fix_caused (Judge B CRITICAL, verificado deterministamente)
contradictions: []
info:
  - PR11-W3     # unresolved / fix_caused (ambos jueces WARNING)
  - PR11-W6     # unresolved (ambos jueces WARNING)
  - PR11-R2-W1  # fix_caused (Judge B WARNING / Judge A SUGGESTION)
  - "OutboxProcessor.cs:501-502 (SUGGESTION)"
  - "OutboxProcessor.cs:582-596 (SUGGESTION)"
fix_work_units:
  - "5f6087b7 (aplicado por el usuario)"
scoped_rejudgment: escalated
terminal_state: escalated
skill_resolution: "paths-injected — .agents/skills/security-audit/SKILL.md"
```

**JUDGMENT: ESCALATED ⚠️**
