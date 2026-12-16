---
trigger: model_decision
description: "Aplica siempre que se elabore o ejecute un plan de implementación, checklist, walkthrough o seguimiento de tarea grande (ODD Large) en el repositorio."
---

# Regla de Registro, Almacenamiento y Trazabilidad de Flujos de Trabajo (`docs/workflow/`)

Todo artefacto operativo generado durante la planificación o ejecución de un flujo de trabajo en este repositorio debe almacenarse y vincularse bajo `docs/workflow/` siguiendo estas convenciones obligatorias:

---

## 1. Estructura Oficial de Carpetas

```text
docs/workflow/
├── README.md          # Índice maestro cronológico de flujos
├── planes/            # Planes de implementación
├── checklists/        # Listas de verificación y tareas
├── tasks-large/       # Seguimiento ODD para tareas clasificadas como Large
└── walkthroughs/      # Bitácoras de cierre y resultados verificados
```

---

## 2. Convención de Nombres y Vinculación por Flujo

Todos los artefactos pertenecientes a un mismo proceso deben compartir exactamente el mismo **`[nombre-descriptivo]-[fecha]`** (`kebab-case` + fecha ISO `YYYY-MM-DD`), añadiendo sufijo `-v2`, `-v3` si se generan varios flujos con el mismo nombre en el mismo día:

* **Plan:** `docs/workflow/planes/plan-[nombre-descriptivo]-[YYYY-MM-DD].md`
* **Checklist:** `docs/workflow/checklists/checklist-[nombre-descriptivo]-[YYYY-MM-DD].md`
* **Task Large (ODD):** `docs/workflow/tasks-large/task-[nombre-descriptivo]-[YYYY-MM-DD].md`
* **Walkthrough:** `docs/workflow/walkthroughs/walkthrough-[nombre-descriptivo]-[YYYY-MM-DD].md`

---

## 3. Cabecera de Trazabilidad Obligatoria

Cada artefacto generado dentro de `docs/workflow/` debe iniciar con un bloque de metadatos con **enlaces relativos directos** a sus artefactos hermanos del mismo flujo:

```markdown
> **Flujo ID:** `[nombre-descriptivo]-[YYYY-MM-DD]` | **Estado:** `En progreso` / `Completado`  
> **Artefactos vinculados:** [Plan](../planes/plan-....md) · [Checklist](../checklists/checklist-....md) · [Walkthrough](../walkthroughs/walkthrough-....md)
```
*(Si aplica tarea ODD Large, incluir también `· [Task Large](../tasks-large/task-....md)`).*

---

## 4. Actualización del Índice Maestro

Al iniciar o cerrar un flujo, se debe agregar o actualizar su fila correspondiente en [`docs/workflow/README.md`](../../docs/workflow/README.md) indicando fecha, `Flujo ID`, enlaces relativos a cada artefacto generado y el estado actual.

---

## 5. Criterio de Proporcionalidad (KISS / ODD)

1. **Tareas triviales (*ODD Small* sin plan formal, ej. ajustes menores de config o typos):** No requieren generar archivos en `docs/workflow/`; el commit atómico es suficiente registro.
2. **Flujos planificados:** Al crear un plan, se guarda en `planes/`, su lista de verificación en `checklists/` y, al finalizar, su resumen verificado en `walkthroughs/`.
3. **Tareas grandes (*ODD Large*):** Cuando la tarea falle el *Resume test* (multi-sesión o múltiples entregables), se crea además el seguimiento en `tasks-large/` vinculado al plan y al walkthrough.
