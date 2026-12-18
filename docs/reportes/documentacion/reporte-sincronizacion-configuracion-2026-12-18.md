# Reporte de Revisión y Sincronización de Parámetros Configurables — Harry'S

| Campo | Detalle |
| :--- | :--- |
| **Fecha** | 18 de diciembre de 2026 |
| **Tipo** | Reporte de revisión de consistencia y sincronización documental |
| **Artefactos revisados** | [harrys-er-v0.5.drawio](../../modelado-de-datos/er/harrys-er-v0.5.drawio), [harrys-mr-v0.1.drawio](../../modelado-de-datos/mr/harrys-mr-v0.1.drawio), [modelo-datos.md](../../modelado-de-datos/modelo-datos.md), [alcance-harrys.md](../../alcance-harrys.md), [arquitectura-harrys.md](../../arquitectura-harrys.md), [stack-tecnologico-harrys.md](../../stack-tecnologico-harrys.md), [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md), [requisitos-funcionales.md](../../requisitos/requisitos-funcionales.md), [requisitos-no-funcionales.md](../../requisitos/requisitos-no-funcionales.md) |

---

## 1. Resumen Ejecutivo

Se incorporaron las **5 constantes operativas configurables** en la tabla `configuracion_sistema` del Modelo Relacional (`harrys-mr-v0.1.drawio`) y del Diccionario de Datos (`modelo-datos.md`), manteniendo intacto el diagrama conceptual `ER v0.5` (`Configuracion_Sistema` ya existía como entidad y no modela atributos).

Tras la actualización, se ejecutó una verificación automatizada de paridad de columnas y búsqueda de redacciones rígidas residuales en toda la documentación rectora, confirmando **`STALE_CONSTANTS=0`** (cero conflictos entre artefactos).

---

## 2. Parámetros Incorporados a `configuracion_sistema`

| Columna PostgreSQL 18 | Tipo / Restricción | Valor por defecto | Regla de negocio alineada |
| :--- | :--- | :---: | :--- |
| `max_unidades_por_producto_app` | `SMALLINT NOT NULL CHECK (>= 1)` | `5` | `RN-07`, `RN-22`, `RF-39`, `RF-62`, `RF-96` |
| `max_ordenes_activas_cliente` | `SMALLINT NOT NULL CHECK (>= 1)` | `2` | `RN-08`, `RF-39`, `RF-63` |
| `gracia_cancelacion_min` | `SMALLINT NOT NULL CHECK (>= 0)` | `5` | `RN-15`, `CA-04`, `RF-39`, `RF-66`, `RNF-39` |
| `meta_rehabilitacion_strikes` | `SMALLINT NOT NULL CHECK (>= 1)` | `3` | `RN-18`, `RF-39`, `RF-86` |
| `max_dias_reprogramacion` | `SMALLINT NOT NULL CHECK (>= 1)` | `5` | `RN-06`, `RF-39`, `RF-106` |

---

## 3. Matriz de Sincronización y Evidencia de Revisión

| Artefacto | Estado | Verificación realizada |
| :--- | :---: | :--- |
| `docs/modelado-de-datos/er/harrys-er-v0.5.drawio` | Sin cambios requeridos | `Configuracion_Sistema` existe sin atributos (`40` entidades, `50` relaciones). |
| `docs/modelado-de-datos/mr/harrys-mr-v0.1.drawio` | Sincronizado | `40` tablas, `50` FKs; `mr.validar()` = `0` errores; vista previa PNG validada visualmente sin traslapes. |
| `docs/modelado-de-datos/modelo-datos.md` | Sincronizado | 5 columnas nuevas en `configuracion_sistema` + `contador_strikes` y `orden.gracia_hasta` alineados. |
| `docs/alcance-harrys.md` | Sincronizado | `RN-06`, `RN-07`, `RN-08`, `RN-13`, `RN-15`, `RN-18`, `RN-22`, resumen operativo y `CA-04` actualizados. |
| `docs/arquitectura-harrys.md` | Sincronizado | `ConfiguracionSistema`, diagrama de secuencia, reglas de negocio, endpoints y matriz `RN`/`CA` actualizados. |
| `docs/stack-tecnologico-harrys.md` | Sincronizado | Descripción de pruebas de carrito en `vitest` alineada al tope configurable. |
| `docs/requisitos/requisitos-funcionales.md` | Sincronizado | `RF-39`, `RF-62`, `RF-63`, `RF-66`, `RF-68`, `RF-71`, `RF-86`, `RF-96` y `RF-106` alineados. |
| `docs/requisitos/requisitos-no-funcionales.md` | Sincronizado | `RNF-39` alineado a gracia configurable (`5 min` por defecto). |
| `docs/politica-seguridad-harrys.md` | Sin impacto | Controles `PS-xx` de seguridad permanecen fijos por diseño. |

**Resultado de verificación cruzada:** `STALE_CONSTANTS=0` · paridad 100% entre MR (`harrys-mr-v0.1.drawio`), Diccionario de Datos (`modelo-datos.md`) y documentos rectores.
