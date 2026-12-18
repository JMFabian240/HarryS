# Plan de Correcciones y Decisiones — ER Harry'S (v0.3 $\rightarrow$ v0.4)

> **Base de análisis:** `harrys-er-v0.3 (1).drawio`, `CHANGELOG-er-harrys-v0.3.md`, Alcance v2.12, Arquitectura v3.6, Política de Seguridad v1.2, Stack v1.7 y RF/RNF.  
> **Fecha:** 18 de diciembre de 2026  
> **Estado del plan:** Completo (5/5 hallazgos resueltos, listo para generar ER v0.4)

---

## Resumen de Estado

| # | Hallazgo | Estado | Impacto Principal |
| :-: | :--- | :---: | :--- |
| 1 | Relación `Cliente` $\rightarrow$ `Movimiento_Fiado` (ADP vs. 3FN) | **Resuelto** | Nueva relación binaria (desnormalización controlada) |
| 2 | Trazabilidad de sustituciones en `Orden_Linea` y `Canje` | **Resuelto** | 2 nuevas relaciones opcionales (`Orden_Linea` $\rightarrow$ `Producto`, `Canje` $\rightarrow$ `Recompensa`) |
| 3 | Simetría de reprogramación en `Canje` (`ventana original`) | **Resuelto** | Nueva relación opcional (`Canje` $\rightarrow$ `Ventana_Entrega`) |
| 4 | Validación de `Sesion_2FA` y cardinalidad de `Contador_Strikes` | **Resuelto** | Ratificación estructural en el ER + alta documental de `sesion_2fa` |
| 5 | Ajustes menores: encabezado, baja ARCO y pendientes de v0.3 | **Resuelto** | Actualización de encabezado, ciclo ARCO confirmado y lista de sincronización cerrada |

---

## Detalle de Hallazgos

### 1. Relación `Cliente` con `Movimiento_Fiado` (Frontera ADP vs. 3FN) — **[RESUELTO]**
* **Situación en v0.3:** `Movimiento_Fiado` solo se relaciona con `Pago` (`1` a `0..N`), sin enlace directo a `Cliente`.
* **Problema detectado:** La Arquitectura v3.6 establece que el módulo `Fiado` (Dominio 4) no debe leer tablas del módulo `Orders` (Dominio 6: `orden`, `pago`) para mantener dependencias acíclicas (ADP). Sin `cliente_id`, `Fiado` no puede calcular el adeudo del cliente de forma autónoma.
* **Decisión aprobada:** Aplicar **desnormalización controlada** agregando la relación directa:
  * `Cliente (1) — [registra fiado] — (0..N) Movimiento_Fiado`
  * Se conserva intacta la relación existente `Pago (1) — [asienta fiado] — (0..N) Movimiento_Fiado`.
* **Justificación técnica:** Es la opción más sencilla (KISS) y de mejor mantenimiento modular. Al ser `Movimiento_Fiado` un libro mayor inmutable (*append-only*) escrito únicamente desde `Orders` dentro de la misma transacción ACID, el riesgo de anomalías de actualización es nulo.
* **Acciones derivadas:**
  * Agregar la relación en `harrys-er-v0.4.drawio`.
  * Documentar en el `CHANGELOG` como desnormalización deliberada por frontera modular (bajo el mismo criterio que `Saldo_Puntos` y `Contador_Strikes`).

---

### 2. Trazabilidad de sustituciones en `Orden_Linea` y `Canje` — **[RESUELTO]**
* **Situación en v0.3:** `Orden_Linea` tenía una única relación (`vende`) hacia `Producto`, y `Canje` solo se enlazaba con `Recompensa`.
* **Problema detectado:**
  * `RN-19` y Arquitectura v3.6 requieren que `orden_linea` congele tanto el **producto original** como el **producto entregado** cuando el administrador realiza una sustitución en mostrador.
  * `RN-24` permite sustituir el producto de un `Canje` antes de entregarlo (por igual, mayor o menor costo en puntos), congelando el COGS del producto efectivamente entregado.
* **Decisión aprobada:** Agregar dos relaciones opcionales manteniendo 3FN estricta:
  * `Orden_Linea (0..N) — [entrega sustituto] — (0..1) Producto`
  * `Canje (0..N) — [entrega sustituto] — (0..1) Recompensa`
* **Justificación técnica:**
  * En ventas (`Orden_Linea`), el precio en MXN y el COGS viven directamente en `Producto` (`RN-19`).
  * En fidelidad (`Canje`), el costo en puntos vive únicamente en `Recompensa` (`RN-24`), mientras que el COGS y el inventario regular se resuelven automáticamente a través de `Recompensa` $\rightarrow$ `Producto` sin duplicar referencias ni romper 3FN dentro del módulo `Loyalty`.
* **Acciones derivadas:**
  * Agregar ambas relaciones opcionales en `harrys-er-v0.4.drawio`.

---

### 3. Simetría de reprogramación en `Canje` (`ventana original`) — **[RESUELTO]**
* **Situación en v0.3:** `Orden` tiene dos relaciones hacia `Ventana_Entrega` (`agenda` y `ventana original`), mientras que `Canje` solo tiene `agenda`.
* **Problema detectado:** Según `RN-06` y `RF-106`, los canjes también se reprograman automáticamente a la ventana más cercana ante días inhábiles o pausas de emergencia.
* **Decisión aprobada:** Aplicar **Opción A**, agregando la relación opcional por simetría con `Orden`:
  * `Canje (0..N) — [ventana original] — (0..1) Ventana_Entrega`
* **Justificación técnica:** Permite que `ReprogramacionService` aplique exactamente el mismo algoritmo a órdenes y canjes (DRY/KISS), evita arrastrar desvíos de franja horaria ante dobles reprogramaciones consecutivas y garantiza trazabilidad completa en avisos *in-app* y correos.
* **Acciones derivadas:**
  * Agregar la relación opcional en `harrys-er-v0.4.drawio`.
  * Registrar el alta de `ventana_original` en `canje` dentro de los pendientes de sincronización con Arquitectura.

---

### 4. Validación de `Sesion_2FA` y `Contador_Strikes` — **[RESUELTO]**
* **Situación en v0.3:**
  * `Sesion_2FA` existe en el ER ligada a `Cuenta_Acceso`, pero la Arquitectura v3.6 no la lista explícitamente como tabla en el módulo `Auth`.
  * `Contador_Strikes` tiene cardinalidad `1` a `0..1` con `Cliente` (una sola fila agregada con contadores para `Compras` y `Apartados/Pedidos`).
* **Decisión aprobada:**
  * **Ratificar `Sesion_2FA`** sin cambios estructurales en el ER (`Cuenta_Acceso (1) — [inicia] — (0..N) Sesion_2FA`).
  * **Opción A para `Contador_Strikes`:** Mantener la cardinalidad **`1` a `0..1`** (fila única agregada por cliente).
* **Justificación técnica:**
  * Al no usar Redis (Stack v1.7), la sesión parcial `__Host-harrys_2fa` (`PS-44`) debe persistirse en PostgreSQL separada de `Sesion_Usuario` para no mezclar sesiones incompletas con sesiones autenticadas.
  * El contador agregado (`0..1`) coincide con Arquitectura v3.6, sigue KISS/YAGNI y permite actualizar ambos contadores en paralelo en un solo `UPDATE` atómico durante doble bloqueo (`RN-18`).
* **Acciones derivadas:**
  * Sin cambios en el grafo del `.drawio` para estas dos entidades.
  * Registrar el alta de la tabla `sesion_2fa` en el módulo `Auth` dentro de los pendientes de sincronización con Arquitectura.

---

### 5. Ajustes menores, ciclo ARCO y sincronización documental — **[RESUELTO]**
* **Decisión aprobada:**
  1. **Encabezado del diagrama:** Actualizar el título interno de `harrys-er-v0.4.drawio` a `Versión 0.4 · 18/12/2026`.
  2. **Ciclo de baja ARCO (`PS-28`):** Confirmado sobre la separación `Usuario` / `Cuenta_Acceso` / `Cliente`:
     * `Cuenta_Acceso` se **elimina físicamente** junto con sus entidades dependientes de seguridad (`Sesion_Usuario`, `Sesion_2FA`, `Dispositivo_Verificado`, `Codigo_Verificacion`, `Codigo_Recuperacion_TOTP`). `Evento_Seguridad` conserva su historial sin PII con `cuenta_acceso_id = NULL` (`0..1`).
     * `Usuario` se **conserva anonimizado** (`baja-<id>`, sin PII) para mantener intactas `Registro_Auditoria` y `Solicitud_ARCO`.
     * `Cliente` se **conserva sin PII** junto con `Saldo_Puntos`, `Contador_Strikes`, `Orden`, `Canje` y `Movimiento_Fiado` para preservar la integridad contable histórica.
  3. **Lista de sincronización documental posterior** (a aplicar cuando se congele el ER):
     * Agregar `sesion_2fa` al módulo `Auth` en Arquitectura.
     * Agregar `cliente_id` en `movimiento_fiado`, y `recompensa_entregada_id` + `ventana_original_id` en `canje`.
     * Alinear nombres de FKs (`usuario_id` $\rightarrow$ `cuenta_acceso_id` / `cliente_id`) en Arquitectura, RF/RNF y Política, así como la jerarquía global de bloqueos `FOR UPDATE`.

---

## Resumen Consolidado para `harrys-er-v0.4.drawio`

* **Totales proyectados:** **38 entidades** (sin altas ni bajas) y **47 relaciones binarias** (+4 respecto a v0.3).
* **Relaciones nuevas a incorporar:**
  1. `Cliente (1) — [registra fiado] — (0..N) Movimiento_Fiado`
  2. `Orden_Linea (0..N) — [entrega sustituto] — (0..1) Producto`
  3. `Canje (0..N) — [entrega sustituto] — (0..1) Recompensa`
  4. `Canje (0..N) — [ventana original] — (0..1) Ventana_Entrega`
* **Ajuste visual/metadatos:** Actualizar encabezado del diagrama a `Versión 0.4`.