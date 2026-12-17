---
name: api-contract-design
description: "Trigger: contrato de API, API contract, OpenAPI, AsyncAPI, GraphQL SDL, diseñar API. Diseña contratos contract-first para APIs REST, GraphQL o de eventos."
license: Apache-2.0
metadata:
  author: "harrys-team"
  version: "1.0"
---

## Activation Contract

Activa esta skill cuando el usuario solicite diseñar, redactar, auditar o versionar un contrato de API (REST, GraphQL o dirigido por eventos), generar una especificación OpenAPI/AsyncAPI/GraphQL SDL o definir entregables previos a la implementación de endpoints, operaciones o canales.

## Hard Rules

- Aplica siempre enfoque **contract-first**: diseña y valida el contrato completo antes de generar código de servidor o cliente.
- Verifica los 5 artefactos previos obligatorios; si falta alguno, créalo primero (delegando a la skill especializada cuando exista y consultando al usuario los datos de negocio no inferibles) antes de redactar el contrato.
- Nunca expongas tablas físicas ni esquemas internos de base de datos directamente en el contrato; modela entidades y operaciones de negocio.
- Exige nombres semánticos (sin abreviaturas crípticas), identificadores de error estables legibles por máquina y separación entre especificación formal y documentación humana.
- En el repositorio Harry´S, respeta `docs/alcance-harrys.md` (Sección 4: exclusiones) y `docs/politica-seguridad-harrys.md`; guarda los contratos en `docs/api/` con nombres en `kebab-case`.

## Decision Gates

| Paradigma | Especificación Formal | Unidad de Contrato | Estrategia de Evolución / Versionado |
| :--- | :--- | :--- | :--- |
| **REST (HTTP)** | OpenAPI `3.1` (o `3.0`) YAML/JSON | Recursos (sustantivos plurales), métodos HTTP, cabeceras y códigos de estado | Versionado explícito (URI `/v1/...`, header o media type) + política de obsolescencia |
| **GraphQL** | GraphQL SDL + `graphql-http` | Grafo de tipos (`Query`, `Mutation`, `Subscription`), IDs globales y nulabilidad | Evolución continua del esquema **sin versiones**, usando deprecación de campos |
| **Eventos** | AsyncAPI `3.1` YAML/JSON | `channels`, `operations` (`send`/`receive`), `messages` (`payload`) y *protocol bindings* (Kafka, AMQP, MQTT) | Versión de especificación (`asyncapi`) + versión del contrato (`info.version`) y compatibilidad de payloads |
| **Híbrido** | Combinación de los anteriores | Un archivo formal por paradigma + un documento humano unificado | Aplica la política propia de cada paradigma sin mezclar convenciones |

## Execution Steps

1. **Validar y crear prerrequisitos faltantes:** Comprueba los 5 artefactos previos (alcance, `RF`/`RNF`, arquitectura, seguridad/RBAC y modelo de dominio). Si falta alguno, créalo y valídalo primero según la matriz de `references/contract-elements-and-sources.md` antes de pasar al paso 2; luego selecciona el paradigma en *Decision Gates*.
2. **Empezar por el consumidor:** Redacta de 3 a 5 llamadas o flujos reales (petición + respuesta esperada o evento emitido/consumido) que validen la ergonomía antes de formalizar el esquema.
3. **Redactar la especificación formal:** Genera el archivo legible por máquina (`openapi.yaml`, `schema.graphql` o `asyncapi.yaml`) con rutas/operaciones/canales, esquemas de entrada y salida, validaciones, paginación con tope máximo, idempotencia (`PUT` / `Idempotency-Key`), operaciones asíncronas (`202` + `Location` + `303`), trazabilidad (`Correlation-ID`/`X-Request-ID`) y bloques de seguridad.
4. **Documentar autenticación y autorización por separado:** Explica en el documento humano cómo obtener/rotar credenciales, TTL de tokens/sesiones, ámbitos y reglas de autorización en lógica de negocio (incluyendo proyección de campos y multitenancy si aplica).
5. **Definir catálogo de errores, límites y cuotas:** Asigna a cada operación sus códigos de error estables legibles por máquina, explicación humana y condición causante (RFC 9457 o sobre uniforme del proyecto), más cuotas, topes `max-limit`, `429 Too Many Requests` con `Retry-After` y visibilidad de uso.
6. **Redactar política de versionado/evolución y SLA/SLO:** Define estrategia de cambios aditivos vs incompatibles, ventana de obsolescencia (o evolución sin versiones en GraphQL) y objetivos verificables de disponibilidad, latencia, caché y soporte (SLA comercial o SLO interno).
7. **Revisión *contract-first* previa a programar:** Ejecuta un recorrido en papel desde la perspectiva de un consumidor externo/ficticio y valida sintaxis y trazabilidad contra `RF`/`RNF`/seguridad; corrige toda ambigüedad antes de autorizar código.

## Output Contract

Entrega los artefactos previos creados (si faltaban en el Paso 1) y siempre dos artefactos complementarios del contrato bajo `docs/api/` (salvo que el usuario pida solo chat):
1. **Especificación formal:** `docs/api/openapi.yaml`, `docs/api/schema.graphql` y/o `docs/api/asyncapi.yaml`.
2. **Documento complementario humano:** `docs/api/contrato-api.md` basado en `assets/contrato-api-template.md`, cubriendo los 11 elementos obligatorios y la lista de verificación del Paso 7.

## References

- `references/contract-elements-and-sources.md` — Detalle de los 11 elementos del contrato, artefactos previos obligatorios y síntesis de las 3 fuentes oficiales.
- `assets/contrato-api-template.md` — Plantilla lista para redactar `docs/api/contrato-api.md`.
