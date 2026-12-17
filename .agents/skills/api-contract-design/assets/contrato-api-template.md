# Contrato de API — [Nombre del Proyecto]

| Campo | Detalle |
| :--- | :--- |
| **Paradigma** | REST / GraphQL / Eventos (AsyncAPI) |
| **Especificación formal** | [`openapi.yaml`](./openapi.yaml) / [`schema.graphql`](./schema.graphql) / [`asyncapi.yaml`](./asyncapi.yaml) |
| **Versión del contrato** | `v1.0.0` |
| **Estado** | Borrador / Revisado (*contract-first*) / Congelado |
| **Artefactos base** | Alcance · Requisitos (`RF`/`RNF`) · Arquitectura · Política de Seguridad · Modelo de Dominio |

---

## 1. Ejemplos Orientados al Consumidor (Paso 1)

Incluye de 3 a 5 flujos reales completos (petición/respuesta o evento emitido/recibido) antes de detallar esquemas.

### Ejemplo 1: [Nombre del caso de uso]
```http
POST /api/v1/recurso HTTP/1.1
Content-Type: application/json
Idempotency-Key: 00000000-0000-4000-8000-000000000000
X-Request-ID: req-001
```
```json
{
  "campo_obligatorio": "valor"
}
```
Respuesta esperada (`201 Created`):
```json
{
  "id": "rec_123",
  "estado": "confirmado"
}
```

---

## 2. Resumen de Puntos Finales, Operaciones o Canales

| Recurso / Operación / Canal | Método / Acción | Entrada principal | Respuesta éxito | Errores posibles |
| :--- | :--- | :--- | :--- | :--- |
| `/api/v1/...` | `GET` / `POST` / `send` | Esquema / cabeceras | `200` / `201` / `202` | `400`, `401`, `403`, `409`, `429` |

---

## 3. Autenticación y Autorización

- **Mecanismo:** [Cookies `HttpOnly` + CSRF / OAuth2 / API Key / mTLS / JWT].
- **Obtención y rotación de credenciales:** [Proceso y TTL].
- **Autorización:** [Roles, ámbitos, reglas anti-IDOR, permisos de proyección de campos y multitenancy].

---

## 4. Convenciones Transversales (Idempotencia, Paginación, Caché y Trazabilidad)

- **Idempotencia:** [`PUT` idempotente; `Idempotency-Key` en `POST`/`PATCH` críticos con vigencia y conflicto `422`].
- **Operaciones asíncronas:** [`202 Accepted` + `Location` + `303 See Other` si aplica].
- **Paginación, filtrado y ordenamiento:** [Parámetros, valor por defecto, `max-limit` e impacto en caché].
- **Trazabilidad:** [`Correlation-ID` / `X-Request-ID`].
- **Formatos y tipos:** [Fechas ISO 8601, moneda sin punto flotante, `JSON Merge Patch` / `JSON Patch`].

---

## 5. Límites de Velocidad y Cuotas

| Grupo / Endpoint / Operación | Límite por cliente / cuenta | Límite por IP | Comportamiento al exceder | Visibilidad de consumo |
| :--- | :--- | :--- | :--- | :--- |
| `[Grupo]` | `[N / periodo]` | `[M / periodo]` | `429 Too Many Requests` + `Retry-After` | [Cabeceras o endpoint de estado] |

---

## 6. Catálogo de Errores

| Código estable (máquina) | Estado HTTP / Nivel | Explicación legible | Campo o condición causante |
| :--- | :--- | :--- | :--- |
| `recurso_no_encontrado` | `404` | El recurso solicitado no existe o no pertenece al solicitante. | `id` / control anti-IDOR |

---

## 7. Política de Versionado y Evolución

- **Estrategia:** [URI `/v1/...` | Header | Media Type | Evolución sin versiones (GraphQL) | SemVer AsyncAPI].
- **Cambios compatibles vs incompatibles:** [Qué cambios son aditivos y cuáles exigen nueva versión].
- **Obsolescencia y notificación:** [Plazo de soporte de versiones obsoletas, cabeceras `Deprecation`/`Sunset` o `@deprecated` y canales de aviso].

---

## 8. Expectativas de Nivel de Servicio (SLA / SLO)

| Indicador | Objetivo | Alcance / Condición | Soporte / Respuesta |
| :--- | :--- | :--- | :--- |
| Disponibilidad | `[ej. >= 99%]` | `[Ventana horaria]` | `[Nivel de soporte o monitoreo]` |
| Latencia (`p95`) | `[ej. < 250 ms]` | `[Operación]` | `[Métrica observada]` |

---

## 9. Verificación *Contract-First* (Paso 7 — Antes de Programar)

- [ ] Revisión en papel completada por un consumidor externo o ficticio sin dudas abiertas.
- [ ] Especificación formal validada sintácticamente sin errores.
- [ ] Trazabilidad verificada contra `RF`, `RNF`, política de seguridad y exclusiones de alcance.
- [ ] Ninguna tabla interna de base de datos queda expuesta en rutas ni esquemas.
