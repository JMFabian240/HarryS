# Informe de Revisión Adversarial Dual (Re-juicio Acotado — Ronda 2) — ER Harry'S v0.5

| Campo | Detalle |
| :--- | :--- |
| **Fecha** | 18 de diciembre de 2026 |
| **Tipo** | Informe técnico de revisión adversarial dual (`Judgment Day` — Ronda 2 / Re-juicio acotado) |
| **Artefacto evaluado** | [harrys-er-v0.5.drawio](../../modelado-de-datos/er/harrys-er-v0.5.drawio) |
| **Identidad del objetivo (`SHA256`)** | `CCB984FAEB67A1E5BA12FDF1B57743C0B46D62A1743C45F60C1E9E7E4FAF1CCE` |
| **Commit congelado en `main`** | `f89333c13efa8142d7c461713be01b93146e8c81` |
| **Informe previo (Ronda 1)** | [informe-revision-adversarial-er-v04-2026-12-18.md](./informe-revision-adversarial-er-v04-2026-12-18.md) |
| **Delta y respaldo inspeccionados** | [CHANGELOG-er-harrys-0.5.md](../../modelado-de-datos/er/changelog/CHANGELOG-er-harrys-0.5.md), [plan-correcciones-er-v0.4-a-v0.5.md](../../modelado-de-datos/er/plan-correcciones/plan-correcciones-er-v0.4-a-v0.5.md), [harrys-er-v0.4.drawio](../../modelado-de-datos/er/versiones/harrys-er-v0.4.drawio) |
| **Skill resolution** | `paths-injected` — `SKILL.md` de `er-drawio-iterativo` |

---

## 1. Alcance y Método

Se ejecutó la **Ronda 2 (`Judgment Day` — re-juicio acotado)** mediante dos jueces ciegos de solo lectura (`jd-judge-a` y `jd-judge-b`) en paralelo sobre [harrys-er-v0.5.drawio](../../modelado-de-datos/er/harrys-er-v0.5.drawio) (**40 entidades**, **50 relaciones binarias**, **100 conectores**, **100 etiquetas de cardinalidad**).

La inspección verificó dos ejes sobre el ledger congelado de Ronda 1 y el delta `v0.4` → `v0.5`:
1. Comprobar que todos los hallazgos de Ronda 1 (`JD-01`..`JD-09`) quedaron correctamente implementados o documentados conforme a las decisiones humanas aprobadas (`JD-04` y `JD-05`).
2. Detectar posibles defectos introducidos por la corrección (`causal_disposition: "introduced"`) en semántica, cardinalidades, rutas ortogonales, cruces o etiquetas.

---

## 2. Resumen de Veredicto (Ronda 2)

| Categoría | Cantidad | IDs |
| :--- | :---: | :--- |
| **Confirmados `CRITICAL`** (acuerdo ambos jueces) | 0 | — |
| **Sospechosos (`CRITICAL` en un solo juez)** | 0 | — |
| **Contradicciones entre jueces** | 0 | — |
| **Informativos (`WARNING` / `SUGGESTION`)** | 6 | `JD-R2-01` .. `JD-R2-06` |

```yaml
target_identity: CCB984FAEB67A1E5BA12FDF1B57743C0B46D62A1743C45F60C1E9E7E4FAF1CCE
round: 2
confirmed: []
suspect: []
contradictions: []
info:
  - JD-R2-01
  - JD-R2-02
  - JD-R2-03
  - JD-R2-04
  - JD-R2-05
  - JD-R2-06
fix_work_units: []
scoped_rejudgment: approved
terminal_state: approved
skill_resolution: paths-injected
```

---

## 3. Cierre del Ledger de Ronda 1 (`JD-01` .. `JD-09`)

Ambos jueces confirmaron el cierre correcto de todos los hallazgos de la Ronda 1 en `harrys-er-v0.5.drawio` y su documentación asociada:

| ID Ronda 1 | Objeto | Estado en `v0.5` | Evidencia verificada |
| :--- | :--- | :---: | :--- |
| `JD-01` | `Orden — [cobra] — Pago` | Cerrado | Ajustado a cardinalidad `1 : 1` conforme a `RN-20` y `RN-25`. |
| `JD-02` | `Credencial_TOTP` | Cerrado | Incorporada `Cuenta_Acceso (1) — [configura] — (0..1) Credencial_TOTP` y reubicada `Codigo_Recuperacion_TOTP` debajo de `Credencial_TOTP`. |
| `JD-03` | `Excepcion_Limite_Fiado` | Cerrado | Incorporada `Cliente (1) — [tiene limite] — (0..1) Excepcion_Limite_Fiado` en el dominio `Fiado`. |
| `JD-04` | `Cliente — Movimiento_Fiado` y ciclo con `Pago` | Cerrado (decisión aprobada) | Mantenida como desnormalización deliberada por frontera `ADP`; documentada en `CHANGELOG-er-harrys-0.5.md`. |
| `JD-05` | Relaciones ascendentes de libros mayores | Cerrado (decisión aprobada) | Mantenidas en el ER conceptual; documentada su materialización en EF Core como IDs escalares sin navegación entre módulos (`NetArchTest.Rules`). |
| `JD-06` | Colinealidad `a11` sobre borde de `Cliente` | Cerrado | Reenrutada sin colinealidad sobre el contorno de `Cliente`. |
| `JD-07` | Espacio insuficiente de `r12 (perfil)` | Cerrado | Separación corregida entre `Cliente` y `Usuario`. |
| `JD-08` | Roce de `a27` contra vértice de `r22 (otorga)` | Cerrado | Separación libre restablecida en `v0.5`. |
| `JD-09` | `Email_Proveedor_Uso` aislada | Cerrado | Conectada mediante `Email_Proveedor_Uso (0..1) — [contabiliza] — (0..N) Email_Outbox` (`r13`). |

---

## 4. Hallazgos Informativos (`WARNING` / `SUGGESTION`, sin impacto `CRITICAL`)

Todos los hallazgos reportados en Ronda 2 corresponden exclusivamente a detalles geométricos de compactación y una imprecisión descriptiva menor en el changelog (`causal_disposition: "introduced"`). No afectan entidades, relaciones, cardinalidades ni reglas de negocio.

| ID | Severidad | Consenso | Ubicación | Descripción verificada |
| :--- | :---: | :---: | :--- | :--- |
| `JD-R2-01` | `WARNING` | Juez A y Juez B | `a19`, `r20` (`harrys-er-v0.5.drawio`) | El tramo vertical de `a19` (`x=1690`, `y=480..722`, `Cliente → registra fiado`) pasa por `x=1690`, coincidiendo con el vértice derecho de `r20 (tiene limite)` en `(1690, 605)` con `0 px` de holgura. |
| `JD-R2-02` | `WARNING` | Juez A y Juez B | `a18`, `b20`, `r19` (`harrys-er-v0.5.drawio`) | El tramo vertical de `a18` (`x=1750`, `y=480..870`) roza el vértice derecho de `r19 (registra fiado)` en `(1750, 750)` con `0 px` de holgura; además, el codo de `b20` en `(1630, 730)` queda sobre la frontera izquierda de la caja envolvente de `r19` (`x=1630`, `y=722..778`). |
| `JD-R2-03` | `WARNING` | Juez A y Juez B | `a13`, `b13`, `r13` (`harrys-er-v0.5.drawio`) | Los conectores `a13` (`540..550`) y `b13` (`670..680`) en `r13 (contabiliza)` miden `10 px` cada uno, provocando superposición parcial de las etiquetas de cardinalidad `0..1` (`a13c`) y `0..N` (`b13c`) con bordes de entidad y puntas del rombo. |
| `JD-R2-04` | `WARNING` | Juez A y Juez B | `b3`, `b16`, `a5`, `b5` (y `b2` en Juez B) | La compactación del diseño dejó tramos cortos en `b3` (`20 px`), `b16` (`20 px`), `a5`/`b5` (`22 px` c/u) y `b2` (`40 px`), situando las etiquetas de cardinalidad en negrita a `4–8 px` de los bordes de entidad. |
| `JD-R2-05` | `WARNING` (A) / `SUGGESTION` (B) | Juez A y Juez B | `r35`, `r36` (`harrys-er-v0.5.drawio`) | Los rombos hermanos `r35 (vende)` (`x=2425..2545`) y `r36 (entrega sustituto)` (`x=2545..2665`) se tocan punta con punta en `(2545, 1190)` con `0 px` de separación horizontal. |
| `JD-R2-06` | `SUGGESTION` | Juez A y Juez B | `CHANGELOG-er-harrys-0.5.md:9` y `plan-correcciones-er-v0.4-a-v0.5.md:38` | Ambos documentos reportan anchos compactos de `160–190 × 60 px` (o `160–180 × 60 px`) y `0 errores de validación geométrica`, mientras que la celda `e33 (Producto)` mide `200 × 60 px` y persisten estos 5 roces/etiquetas ajustadas detectados manualmente. |

> **Nota para futuras iteraciones (opcional):** Los hallazgos `JD-R2-01`..`JD-R2-06` son puramente cosméticos/documentales; pueden atenderse si se abre una futura versión `v0.6` del ER o dejarse asentados sin bloquear el paso al Modelo Relacional (`MR`) y Diccionario de Datos (`docs/modelo-datos.md`).

---

**JUDGMENT: APPROVED ✅**
