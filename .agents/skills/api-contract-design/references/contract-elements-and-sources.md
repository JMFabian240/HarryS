# Elementos del Contrato de API, Prerrequisitos y Fuentes

Referencia normativa local de la skill `api-contract-design`.

## 1. Artefactos Requeridos Antes de Crear el Contrato

Antes de redactar el contrato de API, verifica estos 5 artefactos del proyecto. **Si falta alguno, créalo primero** antes de iniciar el Paso 2 del contrato, consultando al usuario únicamente las decisiones de negocio que no puedan inferirse del repositorio:

| Artefacto previo | Propósito antes del contrato | Ruta recomendada / Skill a delegar | Regla de creación |
| :--- | :--- | :--- | :--- |
| **1. Alcance y reglas de negocio** | Entidades de negocio, invariantes, límites y exclusiones explícitas (en Harry´S: `docs/alcance-harrys.md`). | `docs/alcance-<proyecto>.md` | Si falta, levantar alcance mínimo y exclusiones con el usuario antes de continuar. |
| **2. Requisitos (`RF` y `RNF`)** | Operaciones exactas, latencias, disponibilidad, concurrencia, paginación y cuotas (en Harry´S: `docs/requisitos/`). | `docs/requisitos/requisitos-funcionales.md` y `requisitos-no-funcionales.md` (delegar a `ooad-generador-requisitos`) | Derivar estrictamente del alcance y arquitectura sin mezclar `RF` y `RNF`. |
| **3. Arquitectura de software** | Paradigma (REST, GraphQL, Eventos), protocolos/brokers, caché, trazabilidad y multitenancy (en Harry´S: `docs/arquitectura-harrys.md`). | `docs/arquitectura-<proyecto>.md` | Definir capas, transporte y convenciones transversales antes de formalizar esquemas. |
| **4. Política de seguridad y RBAC** | Autenticación, matriz de roles/permisos, anti-IDOR, *rate limiting* y privacidad/cumplimiento (en Harry´S: `docs/politica-seguridad-harrys.md`). | `docs/politica-seguridad-<proyecto>.md` (apoyar en `security-audit`) | Fijar esquemas de credenciales, TTL, cuotas y controles verificables antes del contrato. |
| **5. Modelo de dominio / datos** | Entidades y relaciones conceptuales/lógicas desacopladas de tablas físicas de BD. | `docs/modelado-de-datos/modelo-datos.md` o `docs/diagramas-uml/` (delegar a `plantuml-diagrama-clases`) | Modelar agregados, estados y relaciones de negocio sin exponer claves físicas internas. |

## 2. Los 11 Elementos Obligatorios del Contrato

Los 8 elementos base se mantienen y se complementan con 3 elementos técnicos críticos derivados de la investigación:

1. **Puntos finales, operaciones o canales:**
   - **REST:** URIs estables orientadas a recursos con sustantivos plurales, jerarquías máximas `collection/item/collection`, métodos HTTP estándar (`GET`, `POST`, `PUT`, `PATCH`, `DELETE`, `HEAD`).
   - **GraphQL:** Grafo de tipos (`Query`, `Mutation`, `Subscription`), `graphql-http` e identificación global de objetos.
   - **Eventos:** `channels` (con `address`), `operations` (`action: send | receive`) y *protocol bindings* (Kafka, AMQP, MQTT).
2. **Esquemas de solicitud / entrada:** Campos obligatorios y opcionales, tipos, validaciones, cabeceras (`Content-Type`, `Accept`, `Idempotency-Key`, trazabilidad, tenant), semántica `PATCH` (`JSON Merge Patch` RFC 7396 o `JSON Patch` RFC 6902) y `payload` de mensajes en eventos.
3. **Esquemas de respuesta / salida:** Formas de éxito y error, códigos HTTP exactos por operación (`200`, `201 + Location`, `202`, `204`, `206`, `400`, `404`, `405`, `406`, `409`, `415`, `429`), HATEOAS cuando aplique, nulabilidad en GraphQL y estructura de mensajes recibidos en eventos.
4. **Autenticación y autorización:** Esquemas soportados (API Keys, OAuth2/OIDC, mTLS, JWT o cookies `HttpOnly` + CSRF), obtención y rotación de credenciales, TTL, ámbitos y reglas de autorización en la lógica de negocio (incluyendo permisos sobre proyección de campos `fields` y aislamiento multi-tenant).
5. **Límites de velocidad, cuotas y protección DoS:** Límites por endpoint/operación y por cliente, respuesta `429 Too Many Requests` con `Retry-After`, visibilidad de consumo, tope superior de paginación (`max-limit`) y mitigación de consultas maliciosas/profundas en GraphQL.
6. **Catálogo de errores:** Identificador estable legible por máquina (ej. `stock_insuficiente`), explicación humana clara, campo o condición causante y formato uniforme (RFC 9457 `application/problem+json` o sobre estándar del proyecto; errores estructurados en `graphql-http`; manejo de fallos/DLQ en eventos).
7. **Política de versionado y evolución de esquemas:**
   - **REST:** Estrategia explícita (URI `/v1/...`, header, query string o media type) considerando caché y HATEOAS, definición de cambios aditivos vs *breaking changes* y ventana de obsolescencia (12 meses como referencia para APIs públicas comerciales).
   - **GraphQL:** Evolución continua del sistema de tipos sin versiones, mediante deprecación de campos.
   - **Eventos:** Versión de especificación (`asyncapi: 3.1.0`), versión del documento (`info.version`) y reglas de compatibilidad de payloads.
8. **Expectativas de nivel de servicio (SLA / SLO):** Objetivo de disponibilidad, latencias objetivo (`p95`/`p99`) y tiempos de soporte por nivel (o SLO operativo interno en sistemas internos/académicos).
9. **Idempotencia y operaciones asíncronas (agregado):** Garantía de idempotencia en `PUT` y uso de `Idempotency-Key` en operaciones mutables críticas (`POST`/`PATCH`); patrón `202 Accepted` + cabecera `Location` a endpoint de estado + `303 See Other` para tareas largas.
10. **Paginación, filtrado, ordenamiento, caché y trazabilidad (agregado):** Parámetros de paginación con valores por defecto y `max-limit`, proyección de campos (`fields`), impacto en caché HTTP/cliente (IDs globales en GraphQL) y propagación de `Correlation-ID` / `X-Request-ID`.
11. **Modularización y desacoplamiento de persistencia (agregado):** Capa de mapeo entre contrato y base de datos, y reutilización de esquemas compartidos mediante `$ref` en OpenAPI/AsyncAPI.

## 3. Síntesis de Fuentes Oficiales Consultadas

1. **Microsoft Learn — Azure Architecture Center (`Web API Design Best Practices`):** Aporta el enfoque *contract-first* con OpenAPI, diseño orientado a recursos y jerarquías simples, semántica de métodos HTTP e idempotencia (`PUT`), `JSON Patch`/`Merge Patch`, operaciones asíncronas (`202`/`303`), paginación con `max-limit`, proyección `fields`, trazabilidad (`Correlation-ID`), multitenancy, 5 estrategias de versionado y desacoplamiento del esquema de BD.
2. **GraphQL Foundation (`GraphQL Best Practices`):** Aporta el diseño basado en grafos (*Thinking in Graphs*), `graphql-http`, identificación global de objetos para caché en cliente, paginación consistente, delegación de autorización a la lógica de negocio, seguridad contra operaciones maliciosas y la regla clave de **evolucionar el sistema de tipos sin versiones**.
3. **AsyncAPI Initiative (`Introduction — AsyncAPI Document`):** Aporta la definición del documento AsyncAPI (`3.1.0` en YAML/JSON) como contrato entre emisores y receptores en arquitecturas orientadas a eventos, estructurado en `channels`, `operations`, `messages`/`payload`, referencias modulares `$ref` y *protocol bindings* específicos por broker (MQTT, AMQP, Kafka).
