---
trigger: model_decision
description: "Aplica siempre que se cree, mueva o reorganice cualquier archivo Markdown (.md) o diagrama dentro de docs/."
---

# Regla de Organización y Ubicación de Documentación en `docs/`

Todo archivo Markdown (`.md`) o diagrama nuevo o reorganizado dentro de `docs/` en **Harry´S** debe ubicarse según su naturaleza temática y mantener enlaces válidos en el repositorio:

1. **Raíz de `docs/` (solo documentos rectores únicos):**
   * Únicamente los documentos transversales únicos permanecen en la raíz de `docs/`: `alcance-harry_s.md` (congelado v2.6), y los futuros documentos rectores únicos como `arquitectura.md`, `modelo-datos.md`, `stack-tecnologico.md`, `maquinas-de-estado.md`, `plan-pruebas.md` y `README.md`.
   * Un documento nuevo solo debe colocarse en la raíz si es un documento rector único del sistema y no pertenece a ninguna familia temática ni es reporte/informe.
   * Los prototipos visuales y su `design.json` viven fuera de `docs/` en `design/harrys-gipsy/` (salvo que el usuario decida migrarlos).

2. **Agrupación temática obligatoria en subcarpetas:**
   * Cuando existan dos o más documentos sobre un mismo tema, dominio o tipo de artefacto, deben agruparse dentro de una subcarpeta descriptiva en minúsculas (`kebab-case`) bajo `docs/`:
     * `docs/requisitos/` — Requisitos Funcionales (`requisitos-funcionales.md`) y No Funcionales ISO/IEC 25010 (`requisitos-no-funcionales.md`).
     * `docs/diagramas-uml/` — Diagramas UML PlantUML (`.puml`) y documentación UML relacionada.
     * `docs/maquinas-de-estado/` — Diagramas PlantUML de máquinas de estado (órdenes, canjes, pagos, cuentas/strikes).
     * `docs/modelado_datos/` — Diagramas ER/MR (`.drawio`, `.svg`) y guías de evolución del modelado de base de datos.
     * `docs/api/` — Contratos de endpoints e integración frontend-backend.
   * Si surge una nueva familia con múltiples documentos (ej. guías de despliegue, *runbooks*, correo transaccional), crear su subcarpeta temática bajo `docs/`.

3. **Reportes, auditorías e informes (`docs/reportes/<tipo>/`):**
   * Todo reporte, auditoría o informe nuevo **debe** guardarse dentro de una subcarpeta por tipo bajo `docs/reportes/`, nunca suelto en `docs/` ni directamente en la raíz de `docs/reportes/`:
     * `docs/reportes/egm/` — Auditorías multi-revisor EGM.
     * `docs/reportes/seguridad/` — Auditorías de seguridad (OWASP, RBAC, sesiones, ARCO/LFPDPPP).
     * `docs/reportes/codigo/` — Auditorías de calidad de código, pruebas, concurrencia o rendimiento.
     * `docs/reportes/diseno/` — Auditorías visuales y de accesibilidad.
     * `docs/reportes/informes/` — Informes de cambios, análisis técnicos y comparativas entre versiones.
     * Si surge un tipo distinto, crear su subcarpeta descriptiva en minúsculas (`kebab-case`) dentro de `docs/reportes/`.
   * Para cualquier auditoría aplican además las reglas de inmutabilidad (*append-only*) y nomenclatura de [auditorias-docs.md](./auditorias-docs.md).

4. **Convención de nombres y mantenimiento de enlaces:**
   * Nombrar los archivos `.md` nuevos en minúsculas con `kebab-case`, sin espacios, tildes ni paréntesis (ej. `requisitos-funcionales.md`, `ordenes-ventanas-api.md`), respetando los archivos existentes (`alcance-harry_s.md`).
   * Usar enlaces Markdown relativos dentro de `docs/` ajustados al nivel real de profundidad (ej. `../alcance-harry_s.md` desde `docs/requisitos/` o `../../alcance-harry_s.md` desde `docs/reportes/<tipo>/`).
   * Al crear, mover o renombrar un `.md` en `docs/`, actualizar en el mismo cambio las referencias afectadas en `docs/README.md`, `README.md` y cualquier documento enlazado.
