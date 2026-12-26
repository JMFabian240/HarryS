# Plan de Correcciones ER — `v0.5` → `v0.6`

- **Fecha:** `2026-12-25`
- **Base archivada:** [harrys-er-v0.5.drawio](../versiones/harrys-er-v0.5.drawio)
- **Versión resultante:** [harrys-er-v0.6.drawio](../harrys-er-v0.6.drawio)
- **Motivo:** Alineación con [alcance-harrys.md](../../../alcance-harrys.md) v2.13 (salto de más de una ventana `COMPRA -> APARTADO` con estado terminal `REEMPLAZADA`).

## Cambios Aplicados

| Elemento | Acción | Cardinalidad | Regla de negocio |
| :--- | :--- | :--- | :--- |
| `r50` (`reemplaza a`) | Nueva autorrelación binaria sobre `Orden` (`e25`) | `(0..1)` — `(0..1)` | `RN-15` (`orden.orden_origen_id`, índice único parcial `ux_orden_origen`) |
| `Configuracion_Sistema` | Sin cambio estructural de entidades (solo nuevos atributos en MR/DDL: `expiracion_ventana_min`, `max_canjes_activos_cliente`) | — | `RN-08`, `RN-16`, `RN-22` |
| `Canje` | Sin cambio estructural de entidades (se elimina `ux_canje_activo_cliente` en DDL; límite validado bajo lock `cliente FOR UPDATE`) | — | `RN-08`, `RN-22` |

## Criterios de Verificación

- Líneas `a50` y `b50` estrictamente ortogonales (90°) sin diagonales.
- Sin cruces con `a25`, `a30`, `b29`, `r33` ni `r34`.
- Cardinalidades visibles (`0..1` / `0..1`).
- Sin atributos en el ER (los atributos viven en MR y diccionario de datos).
