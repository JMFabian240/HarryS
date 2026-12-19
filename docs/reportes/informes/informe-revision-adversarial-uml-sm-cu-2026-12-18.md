# Informe de Revisión Adversarial (Judgment Day — Ronda 1): Máquinas de Estado y Casos de Uso UML

> **Fecha:** `2026-12-18`  
> **Tipo:** Revisión adversarial ciega dual (*Judgment Day*, no auditoría formal inmutable)  
> **Commit evaluado:** `738a4e4` (`main`)  
> **Identidad inmutable del objetivo (`SHA-256` del manifiesto de 15 archivos):** `BE0544F468AE52BD3D55040385AAC5C9A281CF34614C74CD0506EECA1305E56F`  
> **Jueces:** `jd-judge-a` (blind read-only) y `jd-judge-b` (blind read-only)  
> **Skills resueltas:** `.agents/skills/plantuml-maquinas-estado/SKILL.md`, `.agents/skills/plantuml-casos-de-uso/SKILL.md`  
> **Veredicto Ronda 1:** **`JUDGMENT: ESCALATED ⚠️`** (pendiente de autorización para corrección en Ronda 1)

## 1. Alcance Inspeccionado y Fuentes de Verdad

**Objetivo (15 archivos):**
- `docs/maquinas-de-estado.md`
- `docs/maquinas-de-estado/SM01_orden.puml` .. `SM06_email_outbox.puml`
- `docs/diagramas-uml/casos-de-uso/00_sistema_general.puml` .. `07_reportes_y_auditoria.puml`

**Referencias verificadas (solo lectura):**
- `docs/alcance-harrys.md` (v2.12 — `RN-01`–`RN-27`, `CA-01`–`CA-09`, exclusiones Sección 4)
- `docs/requisitos/requisitos-funcionales.md` (`RF-01`–`RF-118`)
- `docs/politica-seguridad-harrys.md` (`PS-01`–`PS-52`)
- `docs/modelado-de-datos/modelo-datos.md` (v1.0)
- `docs/modelado-de-datos/esquema-referencia-postgresql.sql` (v1.0)
- `docs/arquitectura-harrys.md` (v3.6)

**Aspectos confirmados como limpios por ambos jueces:**
- Cobertura exacta de **118 / 118** requisitos (`RF-01`–`RF-118`) tanto en `00_sistema_general.puml` como en los módulos `01`–`07` (`29+10+22+9+18+23+7 = 118`).
- Literales de `CHECK` SQL coinciden con los nombres de estado en `orden.estado_orden`, `canje.estado_canje`, `pago.estado_pago`, `pago.metodo_pago`, `movimiento_fiado.tipo` y `email_outbox.estado`.
- Cumplimiento íntegro de las exclusiones de Sección 4 (sin pagos en línea, QR/barras, OAuth, push/SMS/WhatsApp, CFDI, correos masivos, comprobantes por correo de órdenes/canjes, multi-admin ni operación en fines de semana).

## 2. Resumen de Veredicto (YAML)

```yaml
target_identity: BE0544F468AE52BD3D55040385AAC5C9A281CF34614C74CD0506EECA1305E56F
round: 1
confirmed: 7
suspect: 0
contradictions: 0
info: 8
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: escalated
skill_resolution: paths-injected
```

> *Nota metodológica:* ambos jueces ejecutaron inspección estática completa sin herramienta de shell (`check_state_ortho.py`, `check_usecases.py` y `render_puml.ps1` ya se corrieron previamente al commit `738a4e4` y se volverán a ejecutar tras aplicar correcciones).

## 3. Hallazgos Confirmados (`CRITICAL` — ambos jueces coinciden)

| ID | Ubicación | Hallazgo confirmado | Evidencia / Regla violada |
| :--- | :--- | :--- | :--- |
| **JD-SM-01** | `docs/maquinas-de-estado.md:63-75`<br>`docs/maquinas-de-estado/SM03_pago.puml:23-33` | **Transiciones faltantes y callejón sin salida en `SM03_pago`:** (1) faltan `FIADO -> PENDIENTE` (`revertir_entrega_orden`) y `FIADO -> REVERTIDO` (`anular_venta_directa`), pues ambas solo salen de `PAGADO`; (2) `PENDIENTE -> REVERTIDO -> [*]` bloquea el rescate del mismo día (`EXPIRADA -> ENTREGADA`) bajo la restricción 1:1 `UNIQUE (orden_id)`. | `RN-15`, `RN-16`, `RF-70`, `RF-76`, `RF-84`, `arquitectura-harrys.md:224,226,480,482`, `esquema-referencia-postgresql.sql:590` (`uq_pago_orden`). |
| **JD-SM-02** | `docs/maquinas-de-estado.md:86`<br>`docs/maquinas-de-estado/SM04_cuenta_acceso.puml:18` | **Error *off-by-one* y guarda incompleta en OTP (`SM04`):** `.md` usa `intentos <= 5` (permite un 6.º intento tras 5 fallos) en lugar de `intentos_fallidos < 5`, omite `usado_en IS NULL`, y `.puml` elimina por completo el tope de intentos. | `PS-10`, `PS-13`, `PS-52`, `RF-03`, `esquema-referencia-postgresql.sql:98` (`intentos_fallidos`). |
| **JD-CU-01** | `docs/diagramas-uml/casos-de-uso/00_sistema_general.puml:24,54`<br>`docs/diagramas-uml/casos-de-uso/01_acceso_cuentas_y_arco.puml:31,34,57-58,73-74,81-82` | **Violación RBAC / `PS-39`:** `Administrador` está asociado a `UC_SES` (`00`), que agrupa `RF-14` (desactivar TOTP opcional), `RF-23` (perfil cliente), `RF-24` (solicitud ARCO cliente) y `RF-104`. En `01`, `Admin` hereda `Usuario -> UC_TOTP <.. UC_TOTP_OFF (RF-14)` y `Cliente` hereda `Usuario -> UC_LOGIN <.. UC_BOOT (RF-10)`. | `PS-39` (*"El ADMIN no puede operar sin TOTP activo y no puede desactivarlo"*), `arquitectura-harrys.md:343,436,445`, `RF-10`, `RF-14`, `RF-23`, `RF-24`, `RF-104`. |
| **JD-SM-03** | `docs/maquinas-de-estado.md:32,54`<br>`docs/maquinas-de-estado/SM01_orden.puml:25`<br>`docs/maquinas-de-estado/SM02_canje.puml:22` | **Expiración sin guarda `fecha_entrega == hoy`:** tanto en `SM01_orden` como en `SM02_canje`, `expirar_cron` omite comprobar que la entrega sea del día actual, lo que permitiría expirar `PEDIDO`s y canjes futuros al cierre de hoy generando *strikes* y correos indebidos. | `RN-16`, `RF-83` (*"órdenes y canjes del día"*). |
| **JD-SM-04** | `docs/maquinas-de-estado.md:28,31`<br>`docs/maquinas-de-estado/SM01_orden.puml:10-27` | **Precedencia booleana y transiciones faltantes en `SM01_orden.reprogramar`:** `[dia_inhabil or pausa_activa and desplazamiento <= max_dias_reprog]` carece de paréntesis (permite omitir el tope de días en inhábiles), omite actualizar `fecha_original`, falta la cancelación automática a `CANCELADA_ADMIN` al superar `max_dias_reprog` (o elección de pausa `RF-36`), y `SM01_orden.puml` omite `reprogramar`. | `RN-06`, `RF-36`, `RF-106`, `arquitectura-harrys.md:302`, `esquema-referencia-postgresql.sql:525`. |
| **JD-SM-05** | `docs/maquinas-de-estado.md:48-55`<br>`docs/maquinas-de-estado/SM02_canje.puml:17-24` | **Reprogramación faltante en `SM02_canje` y desfase `.md` vs `.puml`:** no existe transición `reprogramar` (dejando `reprogramado` inalcanzable en `.md:52`), falta cancelación automática a `CANCELADO_ADMIN` por superar `max_dias_reprog`, y `SM02_canje.puml:20` elimina `or reprogramado` de `cancelar_cliente`. | `RN-06`, `RF-106`, `esquema-referencia-postgresql.sql:606,610-611` (`ventana_original_id`, `fecha_original`, `reprogramado`). |
| **JD-SM-06** | `docs/maquinas-de-estado.md:88,117-118`<br>`docs/maquinas-de-estado/SM06_email_outbox.puml:18,22` | **Brechas de depuración LFPDPPP / ARCO (`SM04` y `SM06`):** `aprobar_baja_arco` omite purgar contenido y destinatario de `email_outbox`; `ENVIADO` solo purga `P1` omitiendo la depuración inmediata del correo de confirmación ARCO (`P2`); `SM06_email_outbox.puml:18` difiere la purga `P1` y solo muestra la purga de 30 días en `ENVIADO` (no en `EXPIRADO`/`FALLIDO`). | `RN-01`, `PS-28`, `PS-49`, `RF-110`, `RF-111`, `arquitectura-harrys.md:282,382`. |

## 4. Hallazgos Informativos (`WARNING` / `SUGGESTION`)

| ID | Severidad | Jueces | Descripción resumida |
| :--- | :--- | :--- | :--- |
| **JD-INFO-01** | `WARNING` | A + B | En `SM01`–`SM06` el pseudostate inicial `[*]` lleva *triggers* y guardas (y múltiples salidas en `SM01` y `SM03`), contraviniendo `.agents/skills/plantuml-maquinas-estado/SKILL.md:26` y UML 2.5.1 §14.2.3.4.3 (usar una sola transición sin *trigger* ni guarda o `<<choice>>`). |
| **JD-INFO-02** | `WARNING` | A + B | `Reloj / Cron` está asociado erróneamente a operaciones síncronas o disparadas por `Admin`/eventos (`RF-61`, `RF-85`, `RF-86`, `RF-89`, `RF-90`, `RF-106`, `RF-107`, `RF-115`, `RF-117`, `RF-118` en `00`; `RF-85`/`RF-86` en `05`; `RF-106` en `06`). Además, `UC_OUT_PROC` (`06`) omite `Cron / OutboxWorker` (solo conecta a `SMTP`). |
| **JD-INFO-03** | `WARNING` | A + B | Desfases de guardas/efectos y nomenclatura entre `.md` y `.puml` en `SM01`–`SM06`: `SM01_orden.puml:24` fusiona `cancelar_admin` y `cerrar_revertida` en una sola flecha y pierde `fin_del_dia`; faltan `pago = REVERTIDO` (`SM01` líneas 31–33), `cupo_demanda_dia`, `revertida = TRUE`, `fiado_activo`, `SMTP__P1_RESERVE`, `ultimo_error`, `configuracion_sistema` (dice `configuracion`), `cantidad <= max_unidades_por_producto_app`, `saldo >= diferencia` en sustitución de canje de mayor costo, `RF-98` (`antes de la entrega`), reversión de `progreso` y correo de reactivación en `SM05`, rescate con `BLOQUEADA`, purga manual `RF-25`, e internos de `SM06` (`backoff` / `cuota_agotada`). |
| **JD-INFO-04** | `WARNING` | A + B | `SM04_cuenta_acceso.puml:15-23` usa `-->` sin pistas direccionales explícitas (`-down->`, `-right->`, `-left->`, `-up->`) exigidas por `plantuml-maquinas-estado/SKILL.md:16,35`. |
| **JD-INFO-05** | `WARNING` | A + B | `01_acceso_cuentas_y_arco.puml`: el actor `"Usuario autenticado"` se conecta a `UC_LOGIN` (`RF-08, 09`), `UC_VAL_MX` (`RF-02, 05`) no recibe `<<include>>` desde `UC_CORR_REG` ni cubre `RF-21`, y `UC_BOOT` (`RF-10`) carece de restricción `[Admin sin TOTP]`. |
| **JD-INFO-06** | `WARNING` | A (B como `SUGGESTION`) | `06_fidelidad_canjes_y_avisos.puml`: `Administrador` no tiene asociación con `UC_AVI_PUB` (`RF-103`) ni `UC_AVI_L` (`RF-104`) pese a recibir avisos *in-app* personales de seguridad y cuota (`PS-07`, `PS-34`, `PS-39`, `PS-47`, `RF-118`). |
| **JD-INFO-07** | `WARNING` | A + B | Acciones posteriores al ciclo de vida (`UC_REV_COB` `RF-76`, `UC_RESC` `RF-84`, `UC_REV_LIQ` `RF-81`, `UC_VD_ANUL` `RF-70`) están modeladas como `<<extend>>` de la creación/cobro en lugar de casos de uso independientes (`UC_RESC` incluyendo opcionalmente `UC_COBRO`). |
| **JD-INFO-08** | `SUGGESTION` | A + B | Mejoras menores: `Visitante <|- Cliente` en `00` sugiere que un cliente ya verificado hereda `UC_REG`; `RF-10` agrupado en `UC_CTA_A` en vez de `UC_SES` (`00`); transiciones de cierre `fin_de_dia -> [*]` simétricas para `ENTREGADA`/`ENTREGADO`/`PAGADO`; `RF-03..06` y `RF-19` como solicitudes asíncronas independientes; transiciones internas `RF-71`/`RF-72` en `CONFIRMADA` (`SM01`). |

## 5. Siguiente Paso

Según el protocolo *Judgment Day*, se requiere confirmación del usuario antes de lanzar la **Ronda 1 de corrección** (`jd-fix-agent`) sobre los **7 hallazgos `CRITICAL` confirmados** (y definir si además se desea corregir en el mismo lote los `JD-INFO-*` de sincronización `.md`/`.puml`). Tras aplicar los cambios se re-renderizarán y validarán todos los SVG/PNG con `check_state_ortho.py` y `check_usecases.py`, y se ejecutará el re-juicio acotado de ambos jueces.
