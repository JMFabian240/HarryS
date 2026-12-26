# Reporte de Revisión Rápida de Sincronización — Diseño `v2.13`

- **Fecha:** `2026-12-25`
- **Rama revisada:** `feat/flexibilizacion-ventanas-ordenes` (PR `#2`, commit base `c953fcb`)
- **Tipo de revisión:** Revisión rápida de consistencia documental y sincronización entre artefactos
- **CI en PR `#2`:** `backend` (`pass 45s`), `frontend` (`pass 17s`) ✅
- **Contrato OpenAPI (`docs/api/**/*.yaml`):** `0` referencias obsoletas (`104` operaciones únicas, `792/792` `$ref` válidos, `0` errores)

---

## 1. Hallazgos Detectados

| ID | Severidad | Archivo(s) | Hallazgo |
| :--- | :--- | :--- | :--- |
| `SYNC-V213-01` | `MEDIA` | [alcance-harrys.md](../../alcance-harrys.md) (`L234`, `L250`) | Dos párrafos resumen aún conservan texto `v2.12`: `máx. 1 canje activo por cliente` (sin aclarar que es `1` por defecto editable) y `expiración 1–2 h post-cierre` (sin `15 min` tras ventanas intermedias). |
| `SYNC-V213-02` | `MEDIA` | [diagrama-clases-enumeraciones.puml](../../diagramas-uml/clases/diagrama-clases-enumeraciones.puml), [diagrama-clases-dominio.puml](../../diagramas-uml/clases/diagrama-clases-dominio.puml) | `EstadoOrden` no incluye `REEMPLAZADA`, y las clases de dominio aún no listan `reasignada`, `orden_origen_id`, `expiracion_ventana_min` ni `max_canjes_activos_cliente`. |
| `SYNC-V213-03` | `MEDIA` | [arquitectura-harrys.md](../../arquitectura-harrys.md) (`L470`, `L681`) | Mantiene referencias operativas previas (`1–2 h post-cierre` y descripción de canje `1 activo` fijo). |
| `SYNC-V213-04` | `BAJA` | `docs/diagramas-uml/secuencia/` (`SD04`, `SD05a`) y `docs/diagramas-uml/casos-de-uso/` (`00`, `04`, `05`) | Los nuevos flujos `POST /orders/{ordenId}/reasignar`, `POST /admin/orders/entregar-lote` y `POST /admin/configuracion/restablecer` están en alcance, DDL, `SM01` y OpenAPI, pero aún no tienen bloque dedicado en `SD04`/`SD05a` ni casos de uso específicos. |
| `SYNC-V213-05` | `BAJA` | Encabezados de `arquitectura-harrys.md`, `politica-seguridad-harrys.md`, `stack-tecnologico-harrys.md`, `requisitos-no-funcionales.md`, `modelo-datos.md`, `plan-pruebas.md`, `contrato-api.md` | Siguen citando `Alcance v2.12` en la cabecera de fuentes de verdad (debe pasar a `v2.13`). |

---

## 2. Aspectos Validados Limpios

- `docs/api/**/*.yaml`: **`0`** menciones obsoletas a `ux_canje_activo_cliente`, `1 canje` fijo, `1–2 h` sin `expiracion_ventana_min` o `v2.12`.
- `docs/modelado-de-datos/esquema-referencia-postgresql.sql`: sin `ux_canje_activo_cliente`, con `ux_orden_origen`, `REEMPLAZADA`, `reasignada`, `expiracion_ventana_min` y `max_canjes_activos_cliente`.
- `docs/modelado-de-datos/er/harrys-er-v0.6.drawio` y `docs/modelado-de-datos/mr/harrys-mr-v0.1.drawio`: XML íntegro (`299` y `436` celdas únicas).
- `check_robustness.py` y `check_sequence.py`: ambos en **`OK`**.
