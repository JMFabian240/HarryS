# Informe de Revisión Adversarial (Judgment Day — Ronda 2): Máquinas de Estado y Casos de Uso UML

> **Fecha:** `2026-12-18`  
> **Tipo:** Re-juicio acotado (*Judgment Day* Ronda 2, cierre)  
> **Informe previo (inmutable):** [informe-revision-adversarial-uml-sm-cu-2026-12-18.md](./informe-revision-adversarial-uml-sm-cu-2026-12-18.md)  
> **Base:** `main` (`738a4e4`) + delta de corrección Lote A (8 archivos modificados)  
> **Identidad final del manifiesto (`SHA-256`):** `771A8F9F4FB26CB2B70FF23AF1A75088AEF117D69E28FE66EDEE0BBF94599C2D`  
> **Jueces:** `jd-judge-a` (`findings: []`) y `jd-judge-b` (`findings: []`)  
> **Skills resueltas:** `.agents/skills/plantuml-maquinas-estado/SKILL.md`, `.agents/skills/plantuml-casos-de-uso/SKILL.md`  
> **Veredicto Final:** **`JUDGMENT: APPROVED ✅`**

## 1. Resumen de Veredicto (YAML)

```yaml
target_identity: 771A8F9F4FB26CB2B70FF23AF1A75088AEF117D69E28FE66EDEE0BBF94599C2D
round: 2
confirmed: 0
suspect: 0
contradictions: 0
info: 8
fix_work_units:
  - WU-1: JD-SM-01 (SM03_pago FIADO/REVERTIDO rescue transitions + T1-T16 legend)
  - WU-2: JD-SM-02 (SM04 OTP intentos_fallidos < 5 + usado_en == null)
  - WU-3: JD-CU-01 (00/01 RBAC separation: RF-14/23/24/104 Cliente-only, RF-10 Admin-only)
  - WU-4: JD-SM-03 (SM01/SM02 expirar_cron fecha_entrega == hoy)
  - WU-5: JD-SM-04 (SM01 mutually exclusive reprogramar/pause-cancel + fecha_original si null)
  - WU-6: JD-SM-05 (SM02 reprogramar + pause-cancel + or reprogramado restored)
  - WU-7: JD-SM-06 (SM04 purge-before-enqueue + SM06 immediate P1 body & ARCO P2 dest+body purge + 30d on all terminals)
scoped_rejudgment: approved
terminal_state: approved
skill_resolution: paths-injected
```

## 2. Estado de Cierre de los 7 Hallazgos `CRITICAL`

| ID | Archivos modificados | Estado | Evidencia de cierre (ambos jueces) |
| :--- | :--- | :--- | :--- |
| **JD-SM-01** | `docs/maquinas-de-estado.md`, `SM03_pago.puml` | **RESUELTO ✅** | Agregadas `FIADO -> PENDIENTE` (`T5`), `FIADO -> REVERTIDO` (`T12`), `REVERTIDO -> PAGADO` (`T14`, `puntos/rehab`), `REVERTIDO -> FIADO` (`T15`, `verificado`, `correo`) y guarda terminal `T16` (`[fin_de_dia or orden_cancelada or orden_anulada]`), compatible con `uq_pago_orden UNIQUE (orden_id)`. Leyenda `T1`–`T16` consistente 1:1. |
| **JD-SM-02** | `docs/maquinas-de-estado.md`, `SM04_cuenta_acceso.puml` | **RESUELTO ✅** | Reemplazado `intentos <= 5` por `intentos_fallidos < 5`, añadido `usado_en == null` y citas `PS-09`, `PS-10`, `PS-13`, `PS-52` en ambos artefactos. |
| **JD-CU-01** | `00_sistema_general.puml`, `01_acceso_cuentas_y_arco.puml` | **RESUELTO ✅** | En `00`: `RF-14, 23-24, 104` aislados en `UC_CTA_C` (solo `Cliente`), `RF-10` en `UC_CTA_A` (solo `Admin`) y `UC_SES` acotado a `RF-08-09, 11-13, 15-17, 20-22` (`118/118` RF). En `01`: `UC_TOTP_OFF` (`RF-14`) conectado solo a `Cliente` y `UC_BOOT` (`RF-10`) solo a `Admin` (`29/29` RF). |
| **JD-SM-03** | `docs/maquinas-de-estado.md`, `SM01_orden.puml`, `SM02_canje.puml` | **RESUELTO ✅** | Añadida guarda `fecha_entrega == hoy` en `expirar_cron` en ambas tablas y `.puml` (`RN-16`, `RF-83`). |
| **JD-SM-04** | `docs/maquinas-de-estado.md`, `SM01_orden.puml` | **RESUELTO ✅** | Transición interna `reprogramar` (`fecha_original si null`) y `cancelar_por_reprogramacion_o_pausa` (`correo`) con guardas **mutuamente excluyentes y exhaustivas** sobre `(dia_inhabil or pausa_activa)`. |
| **JD-SM-05** | `docs/maquinas-de-estado.md`, `SM02_canje.puml` | **RESUELTO ✅** | Añadidas `reprogramar` (interna) y `cancelar_por_reprogramacion_o_pausa` con las mismas guardas excluyentes y restaurado `or reprogramado` en `cancelar_cliente`. |
| **JD-SM-06** | `docs/maquinas-de-estado.md`, `SM04_cuenta_acceso.puml`, `SM06_email_outbox.puml` | **RESUELTO ✅** | Orden estricto **purga previa → encolar confirmación ARCO** en `aprobar_baja_arco` (`RF-29`), desvinculación `evento_seguridad.cuenta_acceso_id = NULL`, purga inmediata de cuerpo `P1` y de **contenido + destinatario** en confirmación ARCO (`P2`) tras envío (`RN-01`), y `depurar_30d` en `EXPIRADO`, `ENVIADO` y `FALLIDO` (`RF-111`). |

## 3. Verificación Automatizada de Renderizado y Geometría

| Diagrama | Script | Resultado |
| :--- | :--- | :--- |
| `SM01_orden.puml` | `check_state_ortho.py` | `transiciones analizadas: 13` — **`OK: ortogonal y sin cruces`** |
| `SM02_canje.puml` | `check_state_ortho.py` | `transiciones analizadas: 10` — **`OK: ortogonal y sin cruces`** |
| `SM03_pago.puml` | `check_state_ortho.py` | `transiciones analizadas: 17` — `0` diagonales (`7` cruces de Smetana en el grafo bidireccional denso de 5 estados / 17 aristas; leyenda `T1`–`T16` para lectura sin ambigüedad) |
| `SM04_cuenta_acceso.puml` | `check_state_ortho.py` | `transiciones analizadas: 6` — **`OK: ortogonal y sin cruces`** |
| `SM06_email_outbox.puml` | `check_state_ortho.py` | `transiciones analizadas: 7` — **`OK: ortogonal y sin cruces`** |
| `00_sistema_general.puml` | `check_usecases.py` | `enlaces analizados: 21  cruces: 0` — **`OK: sin cruces`** |
| `01_acceso_cuentas_y_arco.puml` | `check_usecases.py` | `enlaces analizados: 31  cruces: 1` (toque de flechas `UC_OTP_RE` × `UC_CORR_REG` en el borde de `UC_REG`; sin cruce visual) |

> *Nota:* los **8 hallazgos informativos diferidos (`JD-INFO-01`..`08`)** permanecen registrados en el informe de Ronda 1 para eventual pulido futuro (Lote B), sin afectar la validez funcional ni de seguridad del paquete UML.
> *Nota de ejecución:* `jd-fix-agent` no contaba con herramientas de escritura/shell en este entorno; el orquestador aplicó directamente los 7 ajustes acotados y ejecutó la renderización/validación local.
