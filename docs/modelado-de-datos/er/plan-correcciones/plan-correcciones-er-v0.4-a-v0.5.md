# Plan de Correcciones y Decisiones — ER Harry'S (v0.4 → v0.5)

> **Base de análisis:** [harrys-er-v0.4.drawio](../harrys-er-v0.4.drawio), [informe-revision-adversarial-er-v04-2026-12-18.md](../../../reportes/informes/informe-revision-adversarial-er-v04-2026-12-18.md), [control_de_versiones_er_v0_4.md](../changelog/control_de_versiones_er_v0_4.md) y regla `er-drawio-iterativo`.  
> **Fecha:** 18 de diciembre de 2026  
> **Estado del plan:** Aplicado en [harrys-er-v0.5.drawio](../harrys-er-v0.5.drawio) (`v0.4` archivada en `versiones/`).

---

## 1. Resumen de Acciones Planificadas

| ID Origen | Severidad | Objetivo en `v0.5` | Acción Propuesta |
| :--- | :---: | :--- | :--- |
| `JD-01` | `CRITICAL` | `r28 (cobra)`: `Orden` → `Pago` | **[APROBADO]** Cambiar cardinalidad de `1 : 0..N` a `1 : 1` (un pago único por orden sin abonos parciales, `RN-20`/`RN-25`). |
| `JD-02` | `CRITICAL` | `Credencial_TOTP` y `r4 (respalda)` | **[APROBADO]** Extraer `Credencial_TOTP` desde `Cuenta_Acceso` (`1 : 0..1`) y colgar `Codigo_Recuperacion_TOTP` de `Credencial_TOTP` (`1 : 0..N`). |
| `JD-03` | `CRITICAL` | `Excepcion_Limite_Fiado` | **[APROBADO]** Extraer `Excepcion_Limite_Fiado` ligada a `Cliente` (`1 : 0..1`) dentro del dominio `Fiado` (`RN-20`, `RF-79`). |
| `JD-04` | `CRITICAL` | `Movimiento_Fiado`, `Pago` y `Cliente` | **[APROBADO]** Conservar `Cliente → Movimiento_Fiado` (ya aprobada en `v0.4` por ADP) y documentar que `pago_id` en `Movimiento_Fiado` es referencia escalar sin navegación EF Core hacia `Orders`. |
| `JD-05` | Sospechoso | `r42`, `r46`, `r21`, `r22` | **[APROBADO]** Conservar las relaciones conceptuales en el ER y documentar en `changelog` que en EF Core se materializan como IDs escalares sin navegación ascendente entre módulos (para cumplir `NetArchTest.Rules`). |
| `JD-06` | `WARNING` | `a11` (`Usuario → posee`) | **[APROBADO]** Sacar el punto de salida de `Usuario` con desplazamiento horizontal para no correr colineal sobre el borde izquierdo de `Cliente`. |
| `JD-07` | `WARNING` | `r12 (perfil)` entre `Cliente` y `Usuario` | **[APROBADO]** Reubicar y ampliar la separación para que las etiquetas `1` y `0..1` no se encimen con los bordes. |
| `JD-08` | `WARNING` | `a27` (`Orden → ventana original`) y `r22` | **[APROBADO]** Desplazar la ruta vertical de `a27` para no rozar el vértice de `r22 (otorga)`. |
| `JD-09` | `INFO` | `Email_Proveedor_Uso` (y tablas globales) | **[APROBADO]** Enlazar `Email_Proveedor_Uso (0..1) — [contabiliza] — (0..N) Email_Outbox`. `Configuracion_Sistema`, `Dia_Inhabil` y `Pausa_Emergencia` permanecen como entidades globales sin FK directa. |

---

## 2. Detalle Técnico de Cambios en el Grafo

### 2.1 Altas de Entidades (`+2`)
1. **`Credencial_TOTP`:** Aloja el secreto cifrado, estado activo y último paso usado (`PS-38`), separando la autenticación condicional TOTP de `Cuenta_Acceso`.
   * `Cuenta_Acceso (1) — [configura] — (0..1) Credencial_TOTP`
   * Reemplaza el origen de `r4 (respalda)`: `Credencial_TOTP (1) — [respalda] — (0..N) Codigo_Recuperacion_TOTP`
2. **`Excepcion_Limite_Fiado`:** Aloja el monto límite personalizado en MXN por cliente (`RN-20`, `RF-79`), sacándolo de `Usuario`/`Cliente`.
   * `Cliente (1) — [tiene limite] — (0..1) Excepcion_Limite_Fiado`

### 2.2 Ajuste de Cardinalidades (`1` — `[APROBADO]`)
* `Orden (1) — [cobra] — (1) Pago`: refleja que toda orden tiene exactamente un registro de pago (`Pendiente → Pagado | Fiado → Pagado`), prohibiendo abonos parciales (`RN-20`, Sección 4.1).

### 2.3 Estandarización de Tamaño de Entidades y Limpieza Geométrica
* Reducir las entidades sobredimensionadas (`Usuario`, `Cliente`, `Cuenta_Acceso`, `Producto`, `Movimiento_Inventario`) al **tamaño normal estándar** de las demás entidades (`160–180 × 60 px`).
* Reorganizar las relaciones alrededor de estas entidades compactas mediante rutas ortogonales a 90° limpias y equilibradas para mantener la mejor estética y legibilidad posible sin cruces ni encimados.
* Resolver `JD-06`, `JD-07` y `JD-08`: separar `Usuario` y `Cliente` (`>= 120 px`), enrutar `a11 (Usuario → posee)` sin tocar el borde de `Cliente` y mantener margen `>= 25 px` entre `a27 (ventana original)` y `r22 (otorga)`.
* Validar que `er.validar()` devuelva lista vacía y revisar la vista previa PNG.

---

## 3. Totales Proyectados para `harrys-er-v0.5.drawio`

* **Entidades:** **40** (`38` de `v0.4` + `Credencial_TOTP` + `Excepcion_Limite_Fiado`).
* **Relaciones binarias:** **50** (`47` de `v0.4` + `Cuenta_Acceso–Credencial_TOTP` + `Cliente–Excepcion_Limite_Fiado` + `Email_Proveedor_Uso–Email_Outbox`).
* **Versión:** Archivar `harrys-er-v0.4.drawio` en `docs/modelado-de-datos/er/versiones/` y generar `docs/modelado-de-datos/er/harrys-er-v0.5.drawio` con encabezado `Versión 0.5 · 18/12/2026`, actualizando el changelog en `docs/modelado-de-datos/er/changelog/`.
