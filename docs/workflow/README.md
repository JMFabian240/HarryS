# Índice Maestro de Flujos de Trabajo (`docs/workflow/`)

Registro cronológico de los flujos de trabajo planificados en **Harry´S**, conforme a [`.agents/rules/workflow-docs.md`](../../.agents/rules/workflow-docs.md).

## Flujos Registrados

| Fecha | Flujo ID | Plan | Checklist | Task Large (ODD) | Walkthrough | Estado |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 2026-12-26 | `entrega-1-operar-2026-12-26` | [Plan](./planes/plan-entrega-1-operar-2026-12-26.md) | [Checklist](./checklists/checklist-entrega-1-operar-2026-12-26.md) | [Task Large](./tasks-large/task-entrega-1-operar-2026-12-26.md) | Pendiente al cierre | `En progreso` |

## Convenciones Rápidas

- **Estructura:** `planes/` (diseño y secuencia de ejecución), `checklists/` (verificación ejecutable por fase y puertas CI/CD), `tasks-large/` (seguimiento ODD Large multi-sesión con `Specs`, `Tasks` y `Log`) y `walkthroughs/` (bitácora de resultados verificados al cierre).
- **Trazabilidad:** Todos los artefactos de un mismo flujo comparten el mismo `Flujo ID` (`[nombre-descriptivo]-[YYYY-MM-DD]`) y se enlazan mutuamente en su cabecera.
- **Fuentes de verdad:** Todo flujo debe mantenerse sincronizado con [`docs/alcance-harrys.md`](../alcance-harrys.md) (`v2.13`), [`docs/plan-pruebas.md`](../plan-pruebas.md) y [`DESIGN.md`](../../DESIGN.md).
