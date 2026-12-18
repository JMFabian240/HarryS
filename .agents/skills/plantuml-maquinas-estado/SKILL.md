---
name: plantuml-maquinas-estado
description: "Trigger: maquina de estado, state machine, estados, transiciones, lifecycle, docs/maquinas-de-estado. Diseña y verifica diagramas UML 2.5.1 de máquinas de estado en PlantUML con líneas rectas u ortogonales a 90 grados."
license: Apache-2.0
metadata:
  author: "harrys-team"
  version: "1.0"
---

## Activation Contract

Activa esta skill siempre que se cree, edite, revise o renderice la especificación `docs/maquinas-de-estado.md` o cualquier diagrama de estados `.puml` bajo `docs/maquinas-de-estado/`.

## Hard Rules

- **Cero diagonales (estricto):** Toda transición debe dibujarse exclusivamente con líneas rectas horizontales/verticales o ángulos de **90°** (`skinparam linetype ortho` + pistas direccionales `-down->`, `-right->`, `-left->`, `-up->`).
- **Sintaxis UML 2.5.1 obligatoria:** Etiqueta las transiciones con `trigger [guard] / effect` (cada segmento opcional según corresponda). Las guardas `[...]` deben ser expresiones booleanas puras sin efectos secundarios.
- **Legibilidad humana primero:** Evita cruces de flechas y etiquetas montadas; ordena los estados por flujo lógico (inicial arriba/izquierda, terminales abajo/derecha) usando estados compuestos solo cuando reduzcan complejidad real.
- **Fidelidad a fuentes de verdad:** Ningún literal de estado, transición o guarda puede contradecir `docs/alcance-harrys.md` (`RN-01`–`RN-27`, especialmente `RN-25`), `docs/arquitectura-harrys.md` ni `docs/modelado-de-datos/modelo-datos.md`.
- **Versionado limpio:** Solo versiona `.md` y `.puml` en `docs/`; los PNG/SVG de verificación van a `$env:TEMP\puml-out`.

## Decision Gates

| Necesidad / Situación | Regla de modelado UML 2.5.1 |
| :--- | :--- |
| Inicio y fin de ciclo | Pseudostate inicial `[*]` sin trigger ni guarda; estado(s) terminal(es) hacia `[*]`. |
| Bifurcación condicional dinámica | Usar `state nombre <<choice>>` con guardas mutuamente excluyentes (`[condicion]`, `[else]`). |
| Acción al entrar/salir sin cambio externo | Usar comportamiento interno (`entry / ...`, `exit / ...`) o transición interna dentro del estado. |
| Estados independientes de una entidad | Separar diagramas por ciclo independiente (ej. `orden`, `pago`, `canje`, `cuenta_strikes`, `email_outbox`). |

## Execution Steps

1. Extrae estados exactos, enumeraciones, guardas y efectos desde `docs/alcance-harrys.md`, `docs/requisitos/requisitos-funcionales.md` y `docs/modelado-de-datos/modelo-datos.md`.
2. Consolida la tabla maestra de estados, eventos, guardas e invariantes en `docs/maquinas-de-estado.md` (documento rector único).
3. Redacta cada diagrama `.puml` en `docs/maquinas-de-estado/<nombre>.puml` con `skinparam linetype ortho`, `hide empty description`, `nodesep 60`, `ranksep 60` y direcciones explícitas en rejilla para eliminar diagonales y cruces.
4. Renderiza a SVG y PNG en `$env:TEMP\puml-out` usando `.agents/skills/plantuml-diagrama-clases/scripts/render_puml.ps1`.
5. Ejecuta `python .agents/skills/plantuml-maquinas-estado/scripts/check_state_ortho.py <archivo.svg>` para validar `0` segmentos diagonales y `0` cruces; además abre y revisa visualmente el PNG hasta confirmar legibilidad total.

## Output Contract

Entrega o actualiza:
1. Tabla normativa de estados/transiciones en `docs/maquinas-de-estado.md`.
2. Archivos `.puml` en `docs/maquinas-de-estado/*.puml` validados con `check_state_ortho.py` (`OK: ortogonal y sin cruces`) e inspección visual del PNG.

## References

- `.agents/skills/plantuml-maquinas-estado/scripts/check_state_ortho.py` — Verificador de segmentos 90° (cero diagonales) y cero cruces en SVG.
- `.agents/skills/plantuml-diagrama-clases/scripts/render_puml.ps1` — Script de renderizado local PlantUML.
- `docs/alcance-harrys.md` y `docs/modelado-de-datos/modelo-datos.md` — Fuentes de verdad de estados y reglas de negocio.
