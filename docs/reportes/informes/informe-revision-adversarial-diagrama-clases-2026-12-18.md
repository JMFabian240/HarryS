# Informe de Revisión Adversarial (Judgment Day — Ronda 1): Diagramas de Clases UML

> **Fecha:** `2026-12-18`  
> **Tipo:** Revisión adversarial ciega dual (*Judgment Day*, no auditoría formal inmutable)  
> **Identidad inmutable del objetivo (`SHA-256` del manifiesto de 3 archivos):** `8EDCF1C44AB7110BB5F73040414D8BA3CD722C90E666600D350CA084B667D56A`  
> **Jueces:** `jd-judge-a` y `jd-judge-b` (blind read-only)  
> **Skill resuelta:** `.agents/skills/plantuml-diagrama-clases/SKILL.md`  
> **Veredicto Ronda 1:** **`JUDGMENT: ESCALATED ⚠️`** (2 `CRITICAL` confirmados pendientes de autorización para Ronda 1 de corrección)

## 1. Alcance Inspeccionado

**Objetivo (`docs/diagramas-uml/clases/`):**
- `diagrama-clases-base.puml` (`17` clases, `15` relaciones)
- `diagrama-clases-dominio.puml` (`23` clases, `15` relaciones)
- `diagrama-clases-enumeraciones.puml` (`19` enumeraciones)

**Fuentes de verdad cruzadas:** `esquema-referencia-postgresql.sql`, `modelo-datos.md`, `arquitectura-harrys.md`, `maquinas-de-estado.md`, `alcance-harrys.md`, `politica-seguridad-harrys.md`.

**Confirmado limpio por ambos jueces:**
- **19 / 19 enumeraciones:** coincidencia literal 100% con los `CHECK (... IN (...))` de PostgreSQL 18 y estados de `docs/maquinas-de-estado.md`.
- **Notación y ADP:** multiplicidad en ambos extremos, sin agregación compartida, 0 referencias `base -> dominio`, y los 5 `FK* [ADP]` escalares coinciden con `arquitectura-harrys.md`.
- **Exclusiones y seguridad:** sin atributos prohibidos ni funcionalidades excluidas de la Sección 4.

## 2. Resumen de Veredicto (YAML)

```yaml
target_identity: 8EDCF1C44AB7110BB5F73040414D8BA3CD722C90E666600D350CA084B667D56A
round: 1
confirmed: 2
suspect: 0
contradictions: 0
info: 6
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: escalated
skill_resolution: paths-injected
```

## 3. Hallazgos Confirmados (`CRITICAL` — ambos jueces coinciden)

| ID | Ubicación | Hallazgo confirmado | Evidencia / Regla violada |
| :--- | :--- | :--- | :--- |
| **JD-CL-01** | `docs/diagramas-uml/clases/diagrama-clases-dominio.puml:196-210,290,316` | **`Canje` omite `recompensa_entregada_id` (`recompensaEntregadaId : long [0..1]`) y su FK a `Recompensa`**, dejando 49 / 50 FKs modeladas y perdiendo la trazabilidad de sustituciones de recompensa (`RN-24`). | `esquema-referencia-postgresql.sql:604,621-622`, `modelo-datos.md:403`, `arquitectura-harrys.md:290`, `alcance-harrys.md:158-162` (contrastar con `OrdenLinea.productoEntregadoId`). |
| **JD-CL-02** | `docs/diagramas-uml/clases/diagrama-clases-base.puml:215` | **Multiplicidad incorrecta `Usuario "1" -down- "1" CuentaAcceso`:** tras la eliminación física de `cuenta_acceso` en una baja ARCO (`PS-28`) o depuración automática, `usuario` persiste anonimizado (`activo = FALSE`), por lo que la relación real es **`1 : 0..1`**. | `modelo-datos.md:59,653-654`, `politica-seguridad-harrys.md:93` (`PS-28`), `maquinas-de-estado.md:100`, `esquema-referencia-postgresql.sql:47-49` (`uq_cuenta_acceso_usuario`). |

## 4. Hallazgos Informativos (`WARNING` / `SUGGESTION` — ambos jueces coinciden)

| ID | Severidad | Descripción resumida |
| :--- | :--- | :--- |
| **JD-CL-INFO-01** | `WARNING` | `ClaveIdempotencia` está estereotipada `<<configuracion>>` en `base.puml:134,233`; `arquitectura-harrys.md:322,330` la ubica en `Orders` (transversal), no en `Configuracion`. |
| **JD-CL-INFO-02** | `WARNING` | Faltan restricciones `UNIQUE` compuestas en cuerpo/leyenda: `uq_clave_idempotencia (usuario_id, endpoint, clave_uuid)`, `uq_cupo_demanda_producto_fecha (producto_id, fecha)` y `uq_producto_insumo (producto_id, insumo_id)`. |
| **JD-CL-INFO-03** | `WARNING` | 16 valores `DEFAULT` numéricos omitidos en `dominio.puml` (`Producto`: 6, `CupoDemandaDia`: 1, `Insumo`: 3, `SaldoPuntos`: 2, `ContadorStrikes`: 4). |
| **JD-CL-INFO-04** | `WARNING` | Restricciones `CHECK` numéricas/temporales omitidas: las 13 cotas de `ConfiguracionSistema` (ej. `expiracion_horas` `1.0..2.0`, `depuracion_cuentas_horas` `24..48`, `tasa_pesos_por_punto > 0`), límites `>= 0` en reservas de `Producto`, `> 0` en `topePedidosDiario`/`ProductoInsumo`, coherencia de promos en `RemateConfig`, y `hora_cierre > hora_apertura` / `hora_fin > hora_inicio`. |
| **JD-CL-INFO-05** | `WARNING` | Leyenda `dominio.puml:316` omite `OrdenLinea.productoEntregadoId -> Producto`, etiqueta FKs no derivables como `"derivables"` y usa anotaciones inconsistentes (`sin tag` en `Orden`, `{FK}` en `OrdenLinea`, `{FK lógica}` en `Recompensa`/`Canje`). |
| **JD-CL-INFO-06** | `SUGGESTION` | Leyenda de `enumeraciones.puml:190-193` omite la tabla de colores de los 7 módulos estereotipados. |

## 5. Siguiente Paso

Se requiere confirmación para aplicar la **Ronda 1 de corrección**: solo los **2 `CRITICAL` confirmados** (`JD-CL-01`, `JD-CL-02`) o incluir también los **6 `JD-CL-INFO-01`–`06`**, seguido de re-validación con `check_crossings.py` y re-juicio acotado Ronda 2.
