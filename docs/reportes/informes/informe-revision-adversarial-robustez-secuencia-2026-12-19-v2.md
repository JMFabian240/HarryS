# Informe de Revisión Adversarial Dual — Robustez y Secuencia (Ronda 2)

- **Fecha:** `2026-12-19`
- **Método:** Judgment Day — Re-juicio ciego acotado (Ronda 2)
- **Informe previo (inmutable):** [informe-revision-adversarial-robustez-secuencia-2026-12-19.md](./informe-revision-adversarial-robustez-secuencia-2026-12-19.md)
- **Manifiesto SHA-256 (Ronda 2):** `D10B1E7994562EDE18D5BBB16F5C8ABC06E5319A76E94D24BF5F52C6F8296D38`
- **Estado / Veredicto:** **`JUDGMENT: ESCALATED ⚠️`** (habilita Ronda 2 final de correcciones acotadas)

## 1. Resumen de Conteos

| Categoría | Cantidad | Detalle |
| :--- | :---: | :--- |
| **`CRITICAL` confirmados (ambos jueces)** | **1** | `JD-R2-01` — regresión introducida en `SD01a:119-121` (`403 CAMBIO_PASSWORD_REQUERIDO` bloquea login/bootstrap/RF-26) |
| **`SUSPECT` (1 juez `CRITICAL`, otro `WARNING`/no aislado)** | **2** | `JD-R2-S01` (`SD01b:144-146` FK `email_outbox.usuario_id ON DELETE RESTRICT`), `JD-R2-S02` (`SD06:154-157` sin lease `proximo_intento_en` al cerrar tx `SKIP LOCKED`) |
| **Contradicciones** | **0** | Ambos jueces confirmaron resolución de `JD-RS-01..22` (salvo regresión `JD-R2-01`) y `JD-SUS-02..06` |
| **`WARNING` / `SUGGESTION`** | **9** | Detalles puntuales en `SD01a`, `SD01b`, `SD02`, `SD03`, `SD04`, `SD05a`, `SD05b`, `SD06`, `SD07` |

## 2. Hallazgos Abiertos para Ronda Final de Correcciones

### Confirmados (`CRITICAL` — ambos jueces)
- **`JD-R2-01` (`SD01a:119-121`)** — `debe_cambiar_password == true` retornaba `403 CAMBIO_PASSWORD_REQUERIDO` en el propio login sin emitir sesión ni pasar por `ADMIN_BOOTSTRAP`/2FA, bloqueando al `ADMIN` semilla (`PS-14`) y a clientes tras `RF-26`. `arquitectura-harrys.md:438` exige completar login/2FA y devolver `requiere_cambio_password: true` (reservando `403` para los demás endpoints).

### `SUSPECT` (`CRITICAL` en Juez B)
- **`JD-R2-S01` (`RB01:133-137`, `SD01b:144-146`)** — `DELETE Usuario` en depuración 24–48 h falla con FK `23503` si existen filas en `email_outbox` (`usuario_id ON DELETE RESTRICT`). Requiere borrar `EmailOutbox` asociado antes de `DELETE Usuario` y añadir `K_DEP --> E_OUT` en `RB01`.
- **`JD-R2-S02` (`SD06:154-157`)** — `OutboxWorker` cerraba la transacción `SKIP LOCKED` sin persistir un *lease* (`proximo_intento_en = NOW() + interval '2 minutes'`), permitiendo que workers solapados re-reclamen los mismos mensajes.

### `WARNING` / `SUGGESTION` (se cierran en el mismo lote final)
- **`JD-R2-W01` (`SD02:118-139`)** — `opt [es Orden] ... else [es Canje]` es inválido en UML 2.5.1 (debe ser `alt [es Orden] ... else [es Canje]`) y reprogramación también debe separar `alt [es Orden] / else [es Canje]` con manejo por línea.
- **`JD-R2-W02` (`SD01a:123,153-159,181`)** — `UPDATE totp_ultimo_paso` corría antes de distinguir `alt [código TOTP] / else [código de recuperación]`; `ADMIN_BOOTSTRAP` omitía `expira_en > NOW()`, `EventoSeguridad` y contador 5 fallos (`PS-39/44/47`); `CODIGO_2FA_INVALIDO` debe ser `400` (`arquitectura-harrys.md:435`).
- **`JD-R2-W03` (`SD01b:50-55`)** — `rol == CLIENTE` vive en `Usuario` (`E_USR`), no en `CuentaAcceso`; validar `rol` y `motivo` **antes** de ejecutar `UPDATE totp_ultimo_paso` (sin quemar paso TOTP en rechazos, `PS-46`).
- **`JD-R2-W04` (`SD03:79`)** — `MIX` usa `"reparto proporcional por pieza (ajuste manual opcional por producto)"` (`RN-10`), no `"por valor"`.
- **`JD-R2-W05` (`SD04:73-75,114-119,148,184-185`, `RB04`, `SD05a`)** — `CupoDemandaDia` aplica a `bajo_demanda` (`es_del_dia && permite_pedidos_demanda && modalidad == PEDIDO`) con manejo por línea para órdenes mixtas; añadir flecha `E_CFG` en `RB04`/`SD04` para `FIADO` y flechas explícitas `SELECT FOR UPDATE` a `E_CLI` en `anularVentaDirecta`, `cerrarFiado` y `revertirMismoDia` + guarda de elegibilidad en `SD05a:132-158`.
- **`JD-R2-W06` (`SD05b:48-51,85-88,109-122`)** — Aclarar lectura previa de IDs candidatos (sin retener lock de orden antes de `cliente`) y bloquear `cliente -> orden/canje -> producto id ASC -> cupo` dentro de cada `critical`; en `rescatarOrden` `CONTADO`, incluir `registrarProgresoRehab` (`SM01`, `SM03`), y envolver mutaciones `FIADO` en guarda `[dentro del límite]`.
- **`JD-R2-W07` (`SD06:104-114,191-192`)** — En `operarCanjeAdmin`, añadir guarda explícita `[saldo suficiente]` alrededor de las mutaciones; en retención programada usar redacción de `destinatario_email` + `cuerpo_texto` (no `DELETE`, alineado a `RB06`, `RF-111`, `SM06` y `alcance-harrys.md:70`).
- **`JD-R2-W08` (`SD07:41-42`)** — Especificar que `Pérdida por incobrables` suma el **`cogs_unitario_congelado` de `OrdenLinea`** de pagos `CONDONADO_INCOBRABLE` (no `pago.monto_centavos`).

## 3. Veredicto Ronda 2

```yaml
target_identity: D10B1E7994562EDE18D5BBB16F5C8ABC06E5319A76E94D24BF5F52C6F8296D38
round: 2
confirmed: 1
suspect: 2
contradictions: 0
info: 9
fix_work_units: [Fix-R1: RB01..RB07, SD01a..SD07]
scoped_rejudgment: escalated
terminal_state: escalated
skill_resolution: paths-injected — .agents/skills/plantuml-diagrama-robustez/SKILL.md, .agents/skills/plantuml-diagrama-secuencia/SKILL.md
```
