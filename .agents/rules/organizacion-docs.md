---
trigger: model_decision
description: "Aplica siempre que se cree, mueva o reorganice cualquier archivo Markdown (.md) o diagrama dentro de docs/."
---

# Regla de Organización y Ubicación de Documentación en `docs/`

Todo archivo Markdown (`.md`) o diagrama nuevo o reorganizado dentro de `docs/` en **Harry´S** debe ubicarse según su naturaleza temática y mantener enlaces válidos en el repositorio:

1. **Raíz de `docs/` (solo documentos rectores únicos):**
   * Únicamente los documentos transversales únicos permanecen en la raíz de `docs/`: `alcance-harrys.md` (congelado v2.12), `arquitectura-harrys.md`, `stack-tecnologico-harrys.md`, `politica-seguridad-harrys.md` y los futuros documentos rectores únicos como `maquinas-de-estado.md`, `plan-pruebas.md` y `README.md`.
   * Un documento nuevo solo debe colocarse en la raíz si es un documento rector único del sistema y no pertenece a ninguna familia temática ni es reporte/informe.
   * Los prototipos visuales y su `design.json` viven en `docs/design/mockups/` (base oficial en `docs/design/mockups/harrys-gipsy/`), junto a `docs/design/especificacion-pantallas.md`.

2. **Agrupación temática obligatoria en subcarpetas:**
   * Cuando existan dos o más documentos sobre un mismo tema, dominio o tipo de artefacto, deben agruparse dentro de una subcarpeta descriptiva en minúsculas (`kebab-case`) bajo `docs/`:
     * `docs/requisitos/` — Requisitos Funcionales (`requisitos-funcionales.md`) y No Funcionales ISO/IEC 25010 (`requisitos-no-funcionales.md`).
     * `docs/diagramas-uml/` — Diagramas UML PlantUML (`.puml`) y documentación UML relacionada.
     * `docs/maquinas-de-estado/` — Diagramas PlantUML de máquinas de estado (órdenes, canjes, pagos, cuentas/strikes).
     * `docs/modelado-de-datos/` — Modelado de base de datos, incluyendo `modelo-datos.md` (diccionario de datos), `esquema-referencia-postgresql.sql` (DDL de referencia), `docs/modelado-de-datos/er/` (diagrama ER vigente, histórico en `versiones/`, planes en `plan-correcciones/` y registro en `changelog/`) y `docs/modelado-de-datos/mr/` (diagramas relacionales MR).
     * `docs/api/` — Contratos de endpoints e integración frontend-backend.
   * Si surge una nueva familia con múltiples documentos (ej. guías de despliegue, *runbooks*, correo transaccional), crear su subcarpeta temática bajo `docs/`.

3. **Reportes, auditorías e informes (`docs/reportes/<tipo>/`):**
   * Todo reporte, auditoría o informe nuevo **debe** guardarse dentro de una subcarpeta por tipo bajo `docs/reportes/`, nunca suelto en `docs/` ni directamente en la raíz de `docs/reportes/`:
     * `docs/reportes/egm/` — Auditorías multi-revisor EGM.
     * `docs/reportes/seguridad/` — Auditorías de seguridad (OWASP, RBAC, sesiones, ARCO/LFPDPPP).
     * `docs/reportes/codigo/` — Auditorías de calidad de código, pruebas, concurrencia o rendimiento.
     * `docs/reportes/diseno/` — Auditorías visuales y de accesibilidad.
     * `docs/reportes/informes/` — Informes de cambios, análisis técnicos y comparativas entre versiones.
     * `docs/reportes/documentacion/` — Auditorías de sincronización y consistencia de los documentos rectores.
     * Si surge un tipo distinto, crear su subcarpeta descriptiva en minúsculas (`kebab-case`) dentro de `docs/reportes/`.
   * Para cualquier auditoría aplican además las reglas de inmutabilidad (*append-only*) y nomenclatura de [auditorias-docs.md](./auditorias-docs.md).

4. **Convención de nombres y mantenimiento de enlaces:**
   * **Obligatorio:** Todo archivo de documentación (`.md` y diagramas) en `docs/` debe nombrarse en minúsculas con `kebab-case`, sin espacios, tildes, guiones bajos ni paréntesis (ej. `alcance-harrys.md`, `requisitos-funcionales.md`, `ordenes-ventanas-api.md`). Esto aplica también a las referencias a esos archivos desde cualquier documento, regla o *skill*.
   * Usar enlaces Markdown relativos dentro de `docs/` ajustados al nivel real de profundidad (ej. `../alcance-harrys.md` desde `docs/requisitos/` o `../../alcance-harrys.md` desde `docs/reportes/<tipo>/`).
   * Al crear, mover o renombrar un `.md` en `docs/`, actualizar en el mismo cambio las referencias afectadas en `docs/README.md`, `README.md` y cualquier documento enlazado.
