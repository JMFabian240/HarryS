# Reglas Globales y Orquestación del Proyecto — Harry´S

Este archivo define las reglas siempre activas para el repositorio **Harry´S** (tienda estudiantil universitaria Web App + PWA) y coordina el uso de `.agents/rules/` y `.agents/skills/`.

---

## 0. Mantenimiento de este Documento (Meta-Regla)

* **CRÍTICO - PROHIBIDO HACER APPEND:** Queda estrictamente prohibido agregar nuevas reglas al final de este archivo de forma desordenada o acumulativa.
* **Categorización Lógica:** Toda nueva regla o directiva introducida a este documento DEBE ser analizada y categorizada bajo la sección o pilar lógico correspondiente (del 0 al 5).

---

## 1. Fuentes de Verdad (Máxima Prioridad)

1. `docs/alcance-harrys.md` (v2.13 congelada) — Reglas de negocio (`RN-01` a `RN-27`), criterios de aceptación (`CA-01` a `CA-09`), plan de 3 entregas (**Entrega 1: Operar**, **Entrega 2: Ordenar**, **Entrega 3: Fidelizar**) y exclusiones estrictas de alcance (Sección 4).
2. `DESIGN.md`, `.impeccable/design.json`, `docs/design/mockups/harrys-gipsy/05-admin-gipsy-claro.html`, `docs/design/mockups/harrys-gipsy/06-tienda-gipsy-claro.html` y `docs/design/especificacion-pantallas.md` — Sistema de diseño normativo (Modo claro Gipsy Danger: lienzo hueso `#f4f0e5`, casco naval `#11263b`, placas `#0f2134`/`#060e18`, ámbar `#ffae55`, cian `#8ee8ff`, tintas AA sobre hueso) y especificación de pantallas/estados `v2.13`. El resto de variantes en `docs/design/mockups/` quedan como propuestas para futuros temas.
3. Artefactos derivados aprobados en `docs/`:
   - Requisitos: `docs/requisitos/requisitos-funcionales.md` (`RF-01`–`RF-122`) y `docs/requisitos/requisitos-no-funcionales.md` (`RNF-01`–`RNF-48`).
   - Arquitectura, stack y seguridad: `docs/arquitectura-harrys.md`, `docs/stack-tecnologico-harrys.md` y `docs/politica-seguridad-harrys.md` (`PS-01`–`PS-52`).
   - Modelado de datos: `docs/modelado-de-datos/modelo-datos.md`, `docs/modelado-de-datos/esquema-referencia-postgresql.sql`, `docs/modelado-de-datos/er/` y `docs/modelado-de-datos/mr/`.
   - Comportamiento y UML: `docs/maquinas-de-estado.md`, `docs/maquinas-de-estado/`, y `docs/diagramas-uml/` (`casos-de-uso/`, `clases/`, `robustez/`, `secuencia/`).
   - Contrato de API REST: `docs/api/openapi.yaml`, `docs/api/contrato-api.md`, `docs/api/paths/` y `docs/api/components/`.
   - Verificación: `docs/plan-pruebas.md`.

* **Sincronización obligatoria:** Ninguna vista, documento, diagrama, código o prueba puede contradecir estas fuentes. Si cambia una regla de negocio o diseño, debe actualizarse primero (o en el mismo cambio) la fuente de verdad y las *skills* impactadas.

---

## 2. Orquestación de Skills y Reglas

Consulta y aplica la guía correspondiente según el área de trabajo (ver detalle en `.agents/skills/AGENT.md`):

* **Ingeniería de Requisitos:** `ooad-generador-requisitos` (generación estructurada de `RF` atómicos y `RNF` bajo ISO/IEC 25010 en `docs/requisitos/`).
* **Modelado Entidad-Relación (ER):** `er-drawio-iterativo` (creación y evolución versionada del diagrama ER en notación Chen en `docs/modelado-de-datos/er/` —con `versiones/`, `plan-correcciones/` y `changelog/`—, relaciones binarias ortogonales sin cruces validadas con `er_drawio.py`).
* **Contratos de API:** `api-contract-design` (diseño *contract-first* de contratos REST/OpenAPI, GraphQL SDL o Eventos/AsyncAPI en `docs/api/`, con especificación formal y documento humano complementario).
* **Máquinas de Estado UML:** `plantuml-maquinas-estado` (UML 2.5.1 en `docs/maquinas-de-estado.md` y `docs/maquinas-de-estado/*.puml`, solo líneas rectas o a 90° verificadas con `check_state_ortho.py`).
* **Diagramas de Casos de Uso UML:** `plantuml-casos-de-uso` (UML 2.5.1 en `docs/diagramas-uml/casos-de-uso/` en dos niveles: `00_sistema_general.puml` y específicos `NN_<modulo>.puml` en orden `Actor -> Padre -> Hijo`, verificados con `check_usecases.py`).
* **Diagramas de Clases UML:** `plantuml-diagrama-clases` (PlantUML en `docs/diagramas-uml/`, UML 2.5.1, cero cruces verificados con `scripts/render_puml.ps1` y `scripts/check_crossings.py`).
* **Diagramas de Robustez y Secuencia:** `plantuml-diagrama-robustez` (ICONIX en `docs/diagramas-uml/robustez/`, `check_robustness.py`) y `plantuml-diagrama-secuencia` (UML 2.5.1 en `docs/diagramas-uml/secuencia/`, `check_sequence.py`), alineados a `docs/alcance-harrys.md`.
* **Diseño Visual y UI/UX:** `impeccable` (diseño, auditoría, crítica y pulido de vistas web/PWA respetando `docs/design/mockups/harrys-gipsy/` y los límites funcionales de `docs/alcance-harrys.md`).
* **Seguridad:** `security-audit` como guía continua (hashing de contraseñas, OTP de registro, verificación en dos pasos por dispositivo con TOTP, controles `PS-xx` de `docs/politica-seguridad-harrys.md`, *rate limiting*, autorización de administrador único, `LFPDPPP`/ARCO y manejo seguro de credenciales SMTP/API); ejecutar auditoría completa solo cuando se solicite explícitamente.
* **Control de Versiones:** `git-workflow` (Conventional Commits, commits atómicos y flujo por ramas) y regla condicional `.agents/rules/worktrees-y-ramas.md` (criterio rama vs. `git worktree` en `C:\Users\josem\Desktop\harrys-wt\`, archivos calientes y limpieza).
* **Revisiones, Informes y Auditorías:** Reglas condicionales `.agents/rules/auditorias-docs.md` y `.agents/rules/organizacion-docs.md` (reportes e informes bajo `docs/reportes/<tipo>/`; auditorías formales inmutables *append-only* únicamente cuando el usuario las solicite explícitamente).
* **Organización de Documentación (`docs/`):** Regla condicional `.agents/rules/organizacion-docs.md` (documentos rectores únicos en raíz de `docs/`, agrupación temática en subcarpetas).
* **Registro de Flujos de Trabajo:** Regla condicional `.agents/rules/workflow-docs.md` (planes, checklists, tareas *ODD Large* y walkthroughs vinculados por `Flujo ID` bajo `docs/workflow/`).

---

## 3. Reglas Operativas Siempre Activas

* **Autorización humana estricta para commits y push:** El asistente tiene terminantemente prohibido ejecutar `git commit` o `git push` de manera automática o autónoma bajo ninguna circunstancia. Cada operación de commit y push debe ser consultada y autorizada explícitamente por el usuario antes de ser ejecutada.
* **Prohibiciones de Modificación y Dependencias:**
  - Prohibido instalar paquetes o dependencias sin previa consulta y autorización explícita del usuario.
  - Prohibido eliminar archivos existentes o alterar la estructura de carpetas sin confirmación del usuario.
* **Revisión Acotada por Módulo Antes de Codificar (Contexto Mínimo):** Antes de escribir o modificar código fuente de un módulo, revisar **exclusivamente** los artefactos fuente de verdad correspondientes a ese módulo (usando la tabla de mapeo de `docs/plan-pruebas.md` §7: `RN-xx`/`RF-xx`/`PS-xx` aplicables, `docs/api/paths/<modulo>.yaml` y `components/schemas/<modulo>.yaml`, tablas pertinentes en `esquema-referencia-postgresql.sql`, diagramas `SM`/`RB`/`SD` del módulo y sus casos en `docs/plan-pruebas.md`), evitando leer artefactos de módulos ajenos. Apoyarse en **Engram** (`mem_context`/`mem_search`) para recuperar decisiones previas del módulo y, cuando exista código fuente, en **CodeGraph** (`codegraph_explore`) para inspeccionar símbolos, dependencias y *call graphs* del módulo sin inflar el contexto.
* **Verificación Previa Obligatoria:** Antes de solicitar autorización para cualquier commit cuando exista código fuente, verificar que pasen los chequeos estáticos (tipado, linting, formato) y las pruebas aplicables del proyecto.
* **Entregables Obligatorios de Revisiones (`docs/reportes/`):** Cada vez que el usuario solicite una revisión (técnica, adversarial, documental, de código, diseño o modelado), generar y guardar obligatoriamente un **reporte** o **informe** —eligiendo el más adecuado según el tipo de revisión— dentro de `docs/reportes/<tipo>/` (según `.agents/rules/organizacion-docs.md` y `.agents/rules/auditorias-docs.md`). Generar una **auditoría** formal únicamente cuando el usuario la solicite de forma explícita.
* **Secretos y Privacidad (`LFPDPPP`):** Prohibido commitear archivos `.env`, credenciales SMTP/API, llaves privadas o respaldos con datos personales; usar únicamente plantillas `.env.example` con *placeholders*.
* **Tiempo, Moneda y Formateo:** Evaluar toda regla temporal (ventanas de entrega L–V, cortes, expiración 1–2 h post-cierre, depuración 24–48 h, reversas del mismo día) en zona horaria oficial **`America/Mexico_City`**. Formatear moneda en `MXN` con `Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })` (en frontend) y evitar aritmética en punto flotante para importes monetarios, costos promedio ponderados o COGS.
* **Responsive Baseline, PWA y Accesibilidad:** Toda vista debe operar fluidamente desde **`360px`** sin desbordamiento horizontal, cumplir WCAG AA (contraste mínimo 4.5:1) y preservar en modo offline solo la consulta de catálogo y códigos cortos activos con la leyenda *"Actualizado el [fecha y hora]"*.
* **Fidelidad a Reglas de Negocio y Exclusiones:** No implementar ni prometer funcionalidades excluidas en la Sección 4 de `docs/alcance-harrys.md` (pasarelas de pago en línea, QR/códigos de barras, correos masivos, OAuth, push nativas, WhatsApp/SMS, CFDI, múltiples administradores).

---

## 4. Convenciones Base de Implementación y Calidad

* **Claridad y Tipado Estricto:** Cuando el proyecto incorpore código fuente (backend/frontend), exigir tipado estricto (sin `any` ni supresiones silenciosas), nombres consistentes (`PascalCase` para componentes/clases, `camelCase` para funciones/variables, `kebab-case` para rutas y documentos en `docs/`) y separación limpia entre lógica de dominio, persistencia e interfaz.
* **Integridad de Concurrencia y Transacciones:** Toda operación de reserva, venta directa, cancelación, expiración o liquidación que afecte stock o saldos debe ejecutarse dentro de transacciones atómicas para garantizar 0% de sobreventa (`CA-01`).
* **Manejo de Excepciones No Silencioso:** Prohibido usar bloques `catch` vacíos o suprimir errores. Los fallos del proveedor de correo transaccional deben registrarse de forma asíncrona y no bloquear cobros ni operaciones presenciales (`RN-27`).
* **Estandarización de Deuda Técnica (`TODO`):** Registrar compromisos técnicos temporales con el formato `// TODO: [YYYY-MM-DD] [Causa] - [Acción a futuro]`.

---

## 5. Delegación por ACP

- Cuando haya que generar ideas o comparar alternativas para Harry´S, pedile a `agy` por `acpx` que proponga hasta tres opciones.
- Cuando haya que elegir entre esas opciones, pasale la respuesta de `agy` a `claude` por `acpx` y pedile una recomendación justificada.
- Si la pregunta es simple o ya hay una decisión tomada, respondé directamente. No llames a ambos agentes por rutina.
- Para estas consultas, usá `--deny-all`. No les delegues cambios de archivos. Si una llamada falla, avisá cuál falló; no inventes su respuesta.
