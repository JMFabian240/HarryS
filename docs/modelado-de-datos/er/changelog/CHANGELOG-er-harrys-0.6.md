# Changelog ER — Harry´S (`v0.6`)

| Versión | Fecha | Base | Cambios principales |
| :--- | :--- | :--- | :--- |
| `v0.6` | `2026-12-25` | `v0.5` | Agrega autorrelación binaria `Orden (0..1) — [reemplaza a] — (0..1) Orden` (`r50`, `a50`, `b50`) para trazabilidad de salto `> 1` ventana (`COMPRA -> APARTADO`, estado terminal `REEMPLAZADA`, `RN-15`). |

## Restricciones no representables por líneas

- Una `Orden` solo puede derivar en **máximo 1** nueva orden `APARTADO` (`ux_orden_origen`), únicamente desde estado `CONFIRMADA` y por acción del `CLIENTE` (la orden resultante no hereda otro salto libre).
- `Orden` cerrada en estado `REEMPLAZADA` no genera *strike* ni cuenta contra `max_ordenes_activas_cliente` (`RN-08`).
- `max_canjes_activos_cliente` (`1` por defecto, editable en `configuracion_sistema`) sustituye al índice único fijo `ux_canje_activo_cliente` en PostgreSQL y se valida atómicamente bajo bloqueo `cliente FOR UPDATE` (`RN-08`, `RN-22`).

## Sincronización con documentos

- Alineado con [alcance-harrys.md](../../../alcance-harrys.md) v2.13, [requisitos-funcionales.md](../../../requisitos/requisitos-funcionales.md) (`RF-119..RF-122`), [esquema-referencia-postgresql.sql](../../esquema-referencia-postgresql.sql), [modelo-datos.md](../../modelo-datos.md) y [harrys-mr-v0.1.drawio](../../mr/harrys-mr-v0.1.drawio).
