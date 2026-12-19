---
name: plantuml-casos-de-uso
description: "Trigger: caso de uso, casos de uso, use case, diagrama general de casos de uso, casos-de-uso. Crea diagramas de casos de uso UML 2.5.1 en dos niveles (general del sistema y específicos por módulo) en orden Actor -> Padre -> Hijo."
license: Apache-2.0
metadata:
  author: "harrys-team"
  version: "1.0"
---

## Activation Contract

Activa esta skill siempre que se cree, edite, revise o renderice un diagrama de casos de uso UML en `docs/diagramas-uml/casos-de-uso/` o cualquier `.puml` con actores y `usecase`.

## Hard Rules

- **Dos niveles obligatorios:**
  1. **General del sistema (`00_sistema_general.puml`):** abarca todo el sistema con casos de uso agrupadores/generales (ej. *Gestionar cuentas y acceso*, *Operar catálogo e inventario*, *Gestionar órdenes y cobros*). Normalmente **no** lleva `<<include>>`, `<<extend>>` ni generalizaciones salvo cuando sea estrictamente necesario (ej. herencia clara de actores).
  2. **Específicos por módulo (`NN_<modulo>.puml`):** desglosan cada módulo y **sí** aplican `<<include>>`, `<<extend>>` y generalización entre casos de uso.
- **Orden visual obligatorio (`Actor -> Caso de uso padre -> Caso de uso hijo`):** Usa `left to right direction`. Actores primarios fuera del borde a la izquierda; actores secundarios externos (ej. Proveedor SMTP, Reloj/Cron) a la derecha; casos de uso dentro de `rectangle "Sistema Harry'S"`.
- **Semántica exacta UML 2.5.1 sin invertir flechas:**
  - Asociación actor–caso de uso padre: `Actor -- UC_Padre` (línea sólida sin punta).
  - `<<include>>` (obligatorio, base → incluido): `UC_Padre ..> UC_Hijo : <<include>>` (sin `-right-`, porque bajo `left to right direction` el eje por defecto ya fluye de izquierda a derecha y `-right-` lo gira verticalmente).
  - `<<extend>>` (opcional/condicional, extensor → base): `UC_Padre <.. UC_Hijo : <<extend>>` (mantiene el hijo a la derecha respetando la flecha UML hacia el padre).
  - Generalización (hijo → padre): `UC_Padre <|-- UC_Hijo` (triángulo hueco apuntando al padre).
- **Legibilidad humana y mínimo de cruces:** Evita relaciones cruzadas salvo cuando sean inevitables por relaciones compartidas; agrupa casos afines cerca de su actor y evita conectar actores a casos hijos si ya se conectan vía el padre (en generalización) o `<<include>>`.
- **Fidelidad de alcance:** Prohibido inventar funcionalidades excluidas en la Sección 4 de `docs/alcance-harrys.md` (pagos en línea, QR/barras, OAuth, push nativas, WhatsApp/SMS, CFDI, multi-admin).

## Decision Gates

| Diagrama | Contenido permitido | Numeración |
| :--- | :--- | :--- |
| **General del sistema** | Actores + casos de uso agrupadores de todo el sistema; sin `include`/`extend` innecesarios. | `00_sistema_general.puml` |
| **Específico por módulo** | Casos de uso padre + casos hijos con `<<include>>`, `<<extend>>`, generalización y puntos de extensión. | `NN_<modulo>.puml` (`01`..`0N`, heredado por `RBNN_` y `SDNN_`) |

## Execution Steps

1. Mapea actores, casos agrupadores y casos específicos desde `docs/alcance-harrys.md` (`RN-01`–`RN-27`) y `docs/requisitos/requisitos-funcionales.md` (`RF-01`–`RF-118`).
2. Construye primero `docs/diagramas-uml/casos-de-uso/00_sistema_general.puml` verificando cobertura completa del alcance sin saturar el diagrama.
3. Construye los diagramas específicos `docs/diagramas-uml/casos-de-uso/NN_<modulo>.puml` manteniendo el orden horizontal `Actor -> Padre -> Hijo`, verbos en infinitivo orientados a resultado y evitando cruces.
4. Renderiza a SVG y PNG en `$env:TEMP\puml-out` usando `.agents/skills/plantuml-diagrama-clases/scripts/render_puml.ps1`.
5. Ejecuta `python .agents/skills/plantuml-casos-de-uso/scripts/check_usecases.py <archivo.svg>` para detectar cruces evitables y revisa visualmente cada PNG antes de entregar.

## Output Contract

Entrega exclusivamente los `.puml` en `docs/diagramas-uml/casos-de-uso/` (`00_sistema_general.puml` y `NN_<modulo>.puml`) verificados con `check_usecases.py` y revisión visual del PNG en `$env:TEMP\puml-out`.

## References

- `.agents/skills/plantuml-casos-de-uso/scripts/check_usecases.py` — Verificador de cruces evitables en SVG de casos de uso.
- `.agents/skills/plantuml-diagrama-clases/scripts/render_puml.ps1` — Script de renderizado local PlantUML.
- `docs/alcance-harrys.md` y `docs/requisitos/requisitos-funcionales.md` — Fuentes de verdad funcionales.
