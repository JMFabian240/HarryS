# Informe de Revisión Adversarial Dual (Sin Contexto) — ER Harry'S v0.4

| Campo | Detalle |
| :--- | :--- |
| **Fecha** | 18 de diciembre de 2026 |
| **Tipo** | Informe técnico de revisión adversarial dual (`Judgment Day` — Ronda 1) |
| **Artefacto evaluado** | [harrys-er-v0.4.drawio](../../modelado-de-datos/er/harrys-er-v0.4.drawio) |
| **Identidad del objetivo (`SHA256`)** | `D3057B024011BD4277EC5C7D6000055214A3776F1E52FBFDA3D62055E92D0DC0` |
| **Fuentes de contraste** | [Alcance v2.12](../../alcance-harrys.md), [Requisitos Funcionales](../../requisitos/requisitos-funcionales.md), [Arquitectura v3.6](../../arquitectura-harrys.md), [Política de Seguridad v1.2](../../politica-seguridad-harrys.md), [Stack Tecnológico v1.7](../../stack-tecnologico-harrys.md) y regla `er-drawio-iterativo` |
| **Skill resolution** | `paths-injected` — `SKILL.md` de `er-drawio-iterativo` |

---

## 1. Alcance y Método

Se ejecutó una revisión adversarial dual ciega (`jd-judge-a` y `jd-judge-b` en paralelo, solo lectura) sobre el diagrama [harrys-er-v0.4.drawio](../../modelado-de-datos/er/harrys-er-v0.4.drawio) (**38 entidades**, **47 relaciones binarias**, **94 conectores**). Ambos jueces inspeccionaron el XML completo y las fuentes rectoras del proyecto **sin leer** `plan-correcciones/` ni `changelog/`, con el fin de detectar omisiones, contradicciones estructurales o defectos geométricos observables directamente en el diagrama.

---

## 2. Resumen de Veredicto (Ronda 1)

| Categoría | Cantidad | IDs |
| :--- | :---: | :--- |
| **Confirmados `CRITICAL`** (acuerdo ambos jueces) | 4 | `JD-01`, `JD-02`, `JD-03`, `JD-04` |
| **Sospechosos / severidad dividida** | 1 | `JD-05` (Juez B: `CRITICAL`; Juez A: `WARNING`) |
| **Confirmados `WARNING` / `INFO`** | 4 | `JD-06`, `JD-07`, `JD-08`, `JD-09` |
| **Contradicciones entre jueces** | 0 | — |

---

## 3. Hallazgos `CRITICAL` Confirmados

### `JD-01` — Cardinalidad de `r28 (cobra)`: `Orden` → `Pago`
* **Ubicación:** `r28 (cobra)`, conectores `a28` (`Orden` = `1`) y `b28` (`Pago` = `0..N`).
* **Descripción:** El diagrama permite cero o múltiples pagos para una misma `Orden`. Esto contradice la prohibición expresa de abonos parciales (`RN-20` y Sección 4.1 de [Alcance](../../alcance-harrys.md)) y el ciclo de vida único de pago por orden (`RN-25` y sección `INSERT orden + orden_lineas + pago` de [Arquitectura](../../arquitectura-harrys.md)).
* **Corrección requerida:** Cambiar la cardinalidad hacia `Pago` a `1` (o `0..1` si se contempla pago diferido de creación, manteniendo unicidad por orden).

### `JD-02` — Entidad `Credencial_TOTP` faltante
* **Ubicación:** `Cuenta_Acceso (e6)`, `r4 (respalda)` y `Codigo_Recuperacion_TOTP (e4)`.
* **Descripción:** No existe la entidad `Credencial_TOTP`, por lo que el estado opcional/condicional de TOTP queda implícito dentro de `Cuenta_Acceso` y `Codigo_Recuperacion_TOTP` cuelga directamente de `Cuenta_Acceso` (`1` a `0..N`). Esto contraviene el criterio explícito de la skill `er-drawio-iterativo` (extraer datos TOTP incrustados a `Credencial_TOTP`) y el ciclo de vida de códigos de recuperación ligados a la activación/reinicio de TOTP (`RN-01`, `PS-38`, `PS-40`, `PS-43`, `PS-46`, `RF-12`–`RF-14`, `RF-27`–`RF-28`).
* **Corrección requerida:** Incorporar `Credencial_TOTP` (`Cuenta_Acceso (1) — (0..1) Credencial_TOTP`) y colgar `Codigo_Recuperacion_TOTP` desde `Credencial_TOTP` (`1` a `0..N`).

### `JD-03` — Entidad `Excepcion_Limite_Fiado` faltante
* **Ubicación:** `Usuario (e14)` / `Cliente (e15)`.
* **Descripción:** No existe la entidad `Excepcion_Limite_Fiado`. En un diagrama ER sin atributos, la excepción individual del límite de fiado en MXN (`RN-20`, `CA-09`, `RF-79`) queda sin representación estructural y mezclada conceptualmente en entidades de `Auth` en lugar de pertenecer al módulo de dominio `Fiado` (Dominio 4).
* **Corrección requerida:** Incorporar `Excepcion_Limite_Fiado` ligada a `Cliente` (`1` a `0..1`).

### `JD-04` — Frontera ADP y ciclo transitivo en `Movimiento_Fiado`
* **Ubicación:** `Movimiento_Fiado (e22)`, `r17 (registra fiado)` (`Cliente` `1` → `0..N`) y `r29 (asienta fiado)` (`Pago` `1` → `0..N`).
* **Descripción:** La presencia simultánea de `Cliente → Movimiento_Fiado` y `Pago → Movimiento_Fiado` genera un ciclo transitivo `Cliente → Orden → Pago → Movimiento_Fiado → Cliente` (no documentado dentro del propio diagrama) y mantiene una referencia obligatoria desde `Fiado` (Dominio 4) hacia `Pago` en `Orders` (Dominio 6), contraviniendo la regla de dependencias acíclicas (`ADP`: `Orders → Fiado`, sin lectura inversa desde `Fiado` hacia tablas de `Orders`).
* **Corrección requerida:** Definir en el diseño si `Pago` referencia a `Movimiento_Fiado` o si la referencia de `Pago` en `Movimiento_Fiado` se trata como identificador escalar desacoplado, documentando explícitamente la desnormalización deliberada por frontera ADP.

---

## 4. Hallazgo Sospechoso / Severidad Dividida (`JD-05`)

* **Ubicación:** `r42 (descuenta linea)`, `r46 (descuenta canje)`, `r21 (causa)` y `r22 (otorga)`.
* **Evaluación:** Juez B lo clasificó `CRITICAL` y Juez A lo clasificó `WARNING`.
* **Descripción:** Las relaciones colocan el lado `0..N` (FK en un modelo relacional directo) dentro de módulos de menor jerarquía (`Inventory` Dominio 1, `Strikes` Dominio 3, `Loyalty` Dominio 5) apuntando hacia arriba a `Orders` (Dominio 6) o `Loyalty` (`Orden_Linea`, `Canje`, `Orden`), lo que invertiría la dirección unidireccional `ADP` validada con `NetArchTest.Rules` si se implementara mediante propiedades de navegación EF Core entre módulos.
* **Acción recomendada:** Decisión humana sobre si mantener las relaciones en el ER conceptual documentando que en el modelo lógico/EF Core se materializan como IDs escalares sin navegación entre módulos, o si se invierte/desacopla mediante tabla puente en `Orders`.

---

## 5. Hallazgos `WARNING` / `INFO` (Geométricos y de Completitud)

| ID | Severidad | Ubicación | Descripción verificada |
| :--- | :---: | :--- | :--- |
| `JD-06` | `WARNING` | `a11` (`Usuario → posee r11`) | La arista `a11` corre verticalmente de forma colineal 200 px sobre el borde izquierdo de `Cliente` (`x=1320`, `y=880..1080`) y superpone la etiqueta de cardinalidad `1` (`a11c`) sobre `Cliente`. |
| `JD-07` | `WARNING` | `r12 (perfil)`, `a12`, `b12` | El rombo `r12` (`altura = 56 px`) ocupa un espacio de 60 px entre `Cliente` (`y=1080`) y `Usuario` (`y=1140`), dejando tramos de solo 2 px para `a12` y `b12` y encimando las cardinalidades `1` y `0..1`. |
| `JD-08` | `WARNING` | `a27` (`Orden → ventana original`) y `r22 (otorga)` | El segmento vertical de `a27` en `x=2510` (`y=620..866`) roza el vértice derecho `(2510, 688)` del rombo `r22 (otorga)` sin separación libre. |
| `JD-09` | `INFO` | `Email_Proveedor_Uso (e12)`, `Configuracion_Sistema (e13)`, `Dia_Inhabil (e24)`, `Pausa_Emergencia (e25)` | Cuatro entidades flotan sin relaciones en el diagrama. Destaca `Email_Proveedor_Uso`, ya que `Email_Outbox` registra el proveedor usado y actualiza los contadores por proveedor según [Arquitectura](../../arquitectura-harrys.md). |

---

## 6. Estado y Siguiente Paso

* **Estado:** Ronda 1 completada; pendiente de autorización humana para ejecutar la **Ronda 1 de corrección** (`harrys-er-v0.4.drawio` → `harrys-er-v0.5.drawio`, previo plan en `docs/modelado-de-datos/er/plan-correcciones/` y archivado de `v0.4` en `versiones/`).
