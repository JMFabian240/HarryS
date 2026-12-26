# Coordinación de Skills del Proyecto — Harry´S (Web App + PWA)

Este documento define la jerarquía, precedencias y relaciones entre las *skills* instaladas bajo `.agents/skills/`, las reglas condicionales en `.agents/rules/` y las fuentes de verdad documentales de **Harry´S**.

---

## 1. Fuentes de Verdad Vinculadas a las Skills

Cada *skill* o regla implementa y respeta las fuentes de verdad oficiales del proyecto:

| Área | Fuentes de Verdad | Skill / Regla Encargada |
| :--- | :--- | :--- |
| **Alcance y Reglas de Negocio** | `docs/alcance-harrys.md` (v2.12 congelada: `RN-01`–`RN-27`, `CA-01`–`CA-09`, entregas 1–3 y exclusiones de sección 4) | Todas las *skills* deben respetarlo sin contradicciones |
| **Diseño Visual y UI/UX** | `DESIGN.md`, `.impeccable/design.json`, `docs/design/mockups/harrys-gipsy/05-admin-gipsy-claro.html`, `06-tienda-gipsy-claro.html`, `docs/alcance-harrys.md` | `impeccable` |
| **Ingeniería de Requisitos (`RF` / `RNF`)** | `docs/alcance-harrys.md` → `docs/requisitos/` | `ooad-generador-requisitos` |
| **Modelado Entidad-Relación (ER)** | `docs/alcance-harrys.md`, `docs/requisitos/`, `docs/arquitectura-harrys.md`, `docs/politica-seguridad-harrys.md` → `docs/modelado-de-datos/er/` | `er-drawio-iterativo` |
| **Contratos de API (REST / GraphQL / Eventos)** | `docs/alcance-harrys.md`, `docs/requisitos/`, `docs/arquitectura-harrys.md`, `docs/politica-seguridad-harrys.md` → `docs/api/` | `api-contract-design` |
| **Máquinas de Estado UML** | `docs/alcance-harrys.md` (`RN-25`), `docs/requisitos/`, `docs/modelado-de-datos/modelo-datos.md` → `docs/maquinas-de-estado.md` y `docs/maquinas-de-estado/` | `plantuml-maquinas-estado` |
| **Diagramas de Casos de Uso UML** | `docs/alcance-harrys.md`, `docs/requisitos/requisitos-funcionales.md` → `docs/diagramas-uml/casos-de-uso/` | `plantuml-casos-de-uso` |
| **Diagramas de Clases UML** | `docs/alcance-harrys.md`, `docs/arquitectura-harrys.md`, `docs/modelado-de-datos/modelo-datos.md` y `docs/maquinas-de-estado.md` → `docs/diagramas-uml/` | `plantuml-diagrama-clases` |
| **Diagramas de Robustez y Secuencia** | `docs/alcance-harrys.md`, `docs/design/mockups/harrys-gipsy/`, casos de uso (`NN_`), `docs/maquinas-de-estado.md` y `docs/api/` → `docs/diagramas-uml/` | `plantuml-diagrama-robustez`, `plantuml-diagrama-secuencia` |
| **Seguridad** | `docs/alcance-harrys.md` (`RN-01`, `RN-02`, `RN-27`, Sec. 3.7 `LFPDPPP`/ARCO) y `docs/politica-seguridad-harrys.md` (`PS-xx`, incluida la verificación en dos pasos por dispositivo) | `security-audit` |
| **Control de Versiones** | `AGENTS.md` (autorización humana estricta para commit/push) | `git-workflow` |
| **Auditorías** | `.agents/rules/auditorias-docs.md` → `docs/reportes/<tipo>/` | `auditorias-docs` (regla) |
| **Flujos de Trabajo** | `.agents/rules/workflow-docs.md` → `docs/workflow/` | `workflow-docs` (regla) |
| **Organización Documental** | `.agents/rules/organizacion-docs.md` → `docs/` | `organizacion-docs` (regla) |

---

## 2. Jerarquía y Límites entre Skills

Cuando dos o más guías coincidan sobre una misma pantalla, artefacto o flujo, aplica este orden de prioridad:

1. **Alcance y Reglas de Negocio (`docs/alcance-harrys.md`, Máxima prioridad):**
   - Ninguna vista, requerimiento, diagrama o prueba puede contradecir `RN-01`–`RN-27` ni introducir funcionalidades listadas en la **Sección 4 (Fuera del Alcance)** (por ejemplo: pagos en línea, códigos QR o de barras, correos promocionales, segundo factor en cada inicio de sesión desde un dispositivo verificado, push nativas, WhatsApp/SMS, OAuth, CFDI o múltiples administradores).
2. **Diseño Visual y Experiencia (`impeccable`):**
   - Respeta el *brief* visual establecido en `DESIGN.md` y sus artboards base en `docs/design/mockups/harrys-gipsy/` (`05-admin-gipsy-claro.html` y `06-tienda-gipsy-claro.html`; Modo claro Gipsy Danger: lienzo hueso `#f4f0e5`, casco naval `#11263b`, placas `#0f2134`/`#060e18`, ámbar `#ffae55`, cian `#8ee8ff`).
   - **Límites de dominio:** `impeccable` no puede alterar las etiquetas obligatorias de estado de tienda (**Abierta**, **Fuera de horario (Solo pedidos)**, **Cerrada / Modo consulta**), el aviso de modo offline (*"Actualizado el [fecha y hora]"*), los avisos de cancelación y gracia de 5 min previos a confirmar, el aviso de privacidad (`LFPDPPP`), ni sacrificar legibilidad operativa desde `360px` o contraste WCAG AA.
3. **Ingeniería de Requisitos (`ooad-generador-requisitos`):**
   - Genera documentos independientes en `./docs/requisitos/requisitos-funcionales.md` (`RF`) y `./docs/requisitos/requisitos-no-funcionales.md` (`RNF` bajo ISO/IEC 25010), aplicando desambiguación previa si el usuario no especificó el modo.
4. **Modelado Entidad-Relación (`er-drawio-iterativo`):**
   - Crea y evoluciona el diagrama ER (notación Chen) en `docs/modelado-de-datos/er/` (versión vigente en `docs/modelado-de-datos/er/`, anteriores en `versiones/`, plan de correcciones en `plan-correcciones/` y changelog en `changelog/`), solo entidades y relaciones binarias ortogonales sin cruces validadas con `er.validar()` y vista previa PNG, sin modificar los documentos rectores.
5. **Contratos de API (`api-contract-design`):**
   - Aplica flujo *contract-first* en 7 pasos tras verificar artefactos previos, generando la especificación formal (`openapi.yaml`, `schema.graphql` o `asyncapi.yaml`) y el documento complementario (`docs/api/contrato-api.md`) con los 11 elementos obligatorios.
6. **Diagramas UML y de Análisis (`plantuml-maquinas-estado`, `plantuml-casos-de-uso`, `plantuml-diagrama-clases`, `plantuml-diagrama-robustez`, `plantuml-diagrama-secuencia`):**
   - Máquinas de Estado en `docs/maquinas-de-estado.md` y `docs/maquinas-de-estado/*.puml` (UML 2.5.1, `trigger [guard] / effect`, solo líneas rectas o a 90° verificadas con `check_state_ortho.py`).
   - Casos de Uso en `docs/diagramas-uml/casos-de-uso/` en dos niveles: `00_sistema_general.puml` (agrupadores sin `include`/`extend` innecesarios) y `NN_<modulo>.puml` (con `<<include>>`, `<<extend>>` y generalización en orden `Actor -> Padre -> Hijo`), verificados con `check_usecases.py`.
   - Clases en `docs/diagramas-uml/diagrama-clases-<tema>.puml` (UML 2.5.1, cero cruces verificados con `render_puml.ps1 -Format svg -Check`).
   - Robustez ICONIX en `docs/diagramas-uml/robustez/RBNN_<tema>.puml` (reglas sustantivo–verbo verificadas con `check_robustness.py`).
   - Secuencia UML 2.5.1 en `docs/diagramas-uml/secuencia/SDNN_<tema>.puml` (`autonumber`, guardas, región `critical` atómica y correo asíncrono no bloqueante verificados con `check_sequence.py`).
   - Ningún diagrama puede inventar entidades ni incluir funcionalidades excluidas en la Sección 4 de `docs/alcance-harrys.md`.
7. **Seguridad (`security-audit`):**
   - Aplica en modo guía por defecto (hashing seguro, validación DNS/MX y OTP de registro, verificación en dos pasos por dispositivo con TOTP, controles `PS-xx` de `docs/politica-seguridad-harrys.md`, *rate limiting* para login y cuota de correo, autorización de administrador único en servidor, privacidad `LFPDPPP`/ARCO y cero exposición de credenciales SMTP/API); el flujo completo de auditoría solo corre bajo solicitud explícita y respeta `.agents/rules/auditorias-docs.md` si genera reportes en `docs/reportes/seguridad/`.
8. **Control de Versiones (`git-workflow`):**
   - Aplica Conventional Commits, commits atómicos y ramas descriptivas (`feature/`, `fix/`, `docs/`, `refactor/`).
   - **PROHIBICIÓN ESTRICTA DE COMMITS AUTOMÁTICOS:** El asistente tiene terminantemente prohibido ejecutar `git commit` o `git push` sin autorización previa y explícita del usuario.
9. **Reglas Documentales (`.agents/rules/`):**
   - Toda auditoría nueva sigue inmutabilidad *append-only* en `docs/reportes/<tipo>/` (`auditorias-docs.md`).
   - Todo documento nuevo en `docs/` sigue la taxonomía temática de `organizacion-docs.md`.
   - Planes, checklists, tareas *ODD Large* y walkthroughs formales se vinculan por `Flujo ID` en `docs/workflow/` (`workflow-docs.md`).
