# Informe de Revisión Adversarial (Judgment Day — Ronda 1): Contrato de API REST (`docs/api/`)

- **Fecha:** `2026-12-21`
- **Objetivo inmutable:** `docs/api/` (`38` archivos: `openapi.yaml`, `contrato-api.md`, `16` archivos en `paths/`, `20` archivos en `components/`)
- **Commit base:** `5c5b7cb` (`main`)
- **Manifest SHA-256:** `F68CC014A02233F80290B851F32C188D668FBB72D231CF53C7337893C1C636FC`
- **Ronda:** `1` (evaluación ciega dual inicial — `jd-judge-a` y `jd-judge-b`)
- **Skills resueltas:** `paths-injected` — `.agents/skills/api-contract-design/SKILL.md`, `.agents/skills/security-audit/SKILL.md`
- **Fuentes de verdad contrastadas:** [alcance-harrys.md](../../alcance-harrys.md), [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md), [arquitectura-harrys.md](../../arquitectura-harrys.md), [requisitos-funcionales.md](../../requisitos/requisitos-funcionales.md), [requisitos-no-funcionales.md](../../requisitos/requisitos-no-funcionales.md), [esquema-referencia-postgresql.sql](../../modelado-de-datos/esquema-referencia-postgresql.sql), [modelo-datos.md](../../modelado-de-datos/modelo-datos.md) y [maquinas-de-estado.md](../../maquinas-de-estado.md).
- **Veredicto preliminar (Ronda 1):** `PENDIENTE DE CORRECCIÓN` (`5` confirmados severos, `1` sospechoso, `0` contradicciones, `13` informativos)

---

## 1. Resumen Cuantitativo

| Categoría | Cantidad | Detalle |
| --- | ---: | --- |
| **Confirmados severos (`BLOCKER` / `CRITICAL`)** | **5** | `JD-API-01` a `JD-API-05` (coincidencia independiente de ambos jueces) |
| **Sospechosos (`SUSPECT`)** | **1** | `JD-API-S01` (Juez A: `CRITICAL`, Juez B: `WARNING`) |
| **Contradicciones entre jueces** | **0** | Ninguna |
| **Informativos (`WARNING` / `SUGGESTION`)** | **13** | `JD-API-W01` a `JD-API-W13` (no bloqueantes; recomendables para endurecer el contrato) |

### Aspectos Validados sin Hallazgos

Ambos jueces verificaron de forma independiente:
- Los `20` enums de [enums.yaml](../../api/components/schemas/enums.yaml) coinciden con los `CHECK` de PostgreSQL y `RN-04`.
- Todos los campos monetarios `*_centavos` utilizan `integer` (`int64`) sin punto flotante.
- Todos los DTOs de entrada declaran `additionalProperties: false`.
- `DiaSemanaHabil` restringe estrictamente de lunes a viernes (`1..5`).
- No existe ninguna funcionalidad excluida de la Sección 4 de [alcance-harrys.md](../../alcance-harrys.md) ni ruta HTTP para reiniciar TOTP del administrador (`RF-28` exclusivamente CLI).

---

## 2. Hallazgos Confirmados Severos (Bloqueantes)

| ID | Severidad | Ubicación principal | Hallazgo | Evidencia / Referencia |
| --- | --- | --- | --- | --- |
| `JD-API-01` | `BLOCKER` | [auth.yaml](../../api/paths/auth.yaml), [orders.yaml](../../api/paths/orders.yaml), [canjes.yaml](../../api/paths/canjes.yaml), [avisos.yaml](../../api/paths/avisos.yaml), [contrato-api.md](../../api/contrato-api.md) | **9 referencias `$ref` rotas a parámetros (`#/components/parameters/...`):** En OpenAPI 3.1.0 los punteros de solo fragmento resuelven contra el archivo actual y no contra `openapi.yaml` (que además solo declara `components.securitySchemes`). Deben apuntar a `../components/parameters/common.yaml#/...`. Además, [contrato-api.md](../../api/contrato-api.md) marca incorrectamente todos los `$ref` como verificados. | `auth.yaml:361-373`, `orders.yaml:10-12,70-76,93-99`, `canjes.yaml:30-33,128-131`, `avisos.yaml:27-29`, `openapi.yaml:240-249`, `contrato-api.md:380`. |
| `JD-API-02` | `BLOCKER` | `docs/api/components/schemas/*.yaml` (`8` archivos) | **13 referencias `$ref` rotas a esquemas (`#/components/schemas/...`):** Ningún archivo de esquemas tiene raíz `/components/schemas` ni `openapi.yaml` define `components.schemas`. Rompe validadores, *bundlers* y generadores OpenAPI 3.1. Deben usar `#/<Esquema>` (locales) o `./enums.yaml#/...` y `./common.yaml#/...` (archivos hermanos). | `auth.yaml:189`, `catalogo.yaml:33,86`, `orders.yaml:165`, `canjes.yaml:66,162`, `admin-inventario.yaml:424,537`, `admin-operacion.yaml:57,83,91-93`, `admin-reportes.yaml:138`, `admin-avisos.yaml:93`. |
| `JD-API-03` | `CRITICAL` | [admin-inventario.yaml](../../api/components/schemas/admin-inventario.yaml) (`L284-L308`) | **Incompatibilidad con `ck_producto_insumo_modo` y `NUMERIC(10,2)` en `ProductoInsumoVinculoItem`:** Exige `cantidad_por_unidad` obligatoria y no nula (`exclusiveMinimum: 0`) incluso cuando `modo_consumo = VARIABLE`, y tipa `rendimiento_estimado` como `integer` (`int32`). Contradice el `CHECK` XOR estricto y la precisión decimal del DDL, haciendo imposible representar vínculos por rendimiento. | `admin-inventario.yaml:284-308` vs `esquema-referencia-postgresql.sql:470-486` (`cantidad_por_unidad NUMERIC(10,3) NULL`, `rendimiento_estimado NUMERIC(10,2) NULL`, `ck_producto_insumo_modo`). |
| `JD-API-04` | `CRITICAL` | [admin-inventario.yaml](../../api/components/schemas/admin-inventario.yaml) (`L206-L282`, `L335-L350`, `L439-L571`) | **Cantidades fraccionables de insumos tipadas como `integer` (`int32`):** `umbral_stock_bajo`, `stock_fisico`, `EntradaSurtidoRequest.items[].cantidad`, `AjusteFisicoRequest.existencia_contada`, `BajaInventarioRequest.cantidad`, `MovimientoInventarioItem.cantidad_delta` y `AlertaStockItem.{stock_actual, umbral_stock_bajo}` usan `integer` en vez de `number`, impidiendo operar con insumos fraccionables (`NUMERIC(12,3)`). | `esquema-referencia-postgresql.sql:456-468,766-767`; `modelo-datos.md:18` (`Cantidades de insumos fraccionables usan NUMERIC(12,3)`). |
| `JD-API-05` | `CRITICAL` | [auth.yaml](../../api/components/schemas/auth.yaml), [admin-cuentas.yaml](../../api/paths/admin-cuentas.yaml), [admin-inventario.yaml](../../api/components/schemas/admin-inventario.yaml), [admin-horarios.yaml](../../api/components/schemas/admin-horarios.yaml) | **Longitudes máximas en OpenAPI exceden el DDL de PostgreSQL (error SQL `22001`):** `email`/`nuevo_email` permiten `maxLength: 254` frente a `VARCHAR(160)` (`cuenta_acceso.email`, `email_outbox.destinatario_email`); `insumo.unidad` permite `maxLength: 32` frente a `VARCHAR(24)` (`insumo.unidad_medida`); y `HorarioSemanaUpdateRequest.ventanas[].nombre` omite `maxLength: 60` frente a `ventana_entrega.nombre VARCHAR(60)`. | `auth.yaml:44-47,68-71,94-97,114-117,133-136,350-353,403-406`, `admin-cuentas.yaml:67-71`, `admin-inventario.yaml:216-245`, `admin-horarios.yaml:49-54` vs `esquema-referencia-postgresql.sql:33-38,258-276,456-460`. |

---

## 3. Hallazgos Sospechosos (`SUSPECT`)

| ID | Juez A | Juez B | Ubicación | Hallazgo |
| --- | --- | --- | --- | --- |
| `JD-API-S01` | `CRITICAL` | `WARNING` | [admin-cuentas.yaml](../../api/paths/admin-cuentas.yaml) (`L1-L44`), [auth.yaml](../../api/components/schemas/auth.yaml) (`L192-L214`) | `GET /api/v1/admin/cuentas` reutiliza `UsuarioResumen`, omitiendo `email`, `strikes_compras`, `strikes_apartados_pedidos`, `bloqueo_compras`, `bloqueo_apartados_pedidos`, `activo`, `verificacion_expira_en` e IDs diferenciados (`cuenta_id`, `usuario_id`, `cliente_id`, cuyas secuencias `IDENTITY` son independientes). Impide al panel admin mostrar strikes/bloqueos, corregir correos pendientes (`RF-25`) y obtener el `cliente_id` requerido por `ventas-directas` y `fiados`. |

---

## 4. Hallazgos Informativos (`WARNING` / `SUGGESTION`)

| ID | Origen | Severidad | Ubicación | Resumen |
| --- | --- | --- | --- | --- |
| `JD-API-W01` | Ambos | `WARNING` | [admin-fiados.yaml](../../api/paths/admin-fiados.yaml), [admin-orders.yaml](../../api/paths/admin-orders.yaml) | `GET /api/v1/admin/fiados` (`AdeudoFiadoResumen`) y `GET /api/v1/admin/orders/buscar` (`OrdenClienteItem`, `CanjeDetalle`) omiten identidad del cliente (`cliente_id`, `nombre`, `username`). |
| `JD-API-W02` | Ambos | `WARNING` | [admin-operacion.yaml](../../api/components/schemas/admin-operacion.yaml) (`L1-L35`) | `EditarOrdenPreCobroRequest` omite `sustituye_es_remate` (o `orden_linea_id`), generando ambigüedad cuando una orden combina línea Regular y Remate del mismo producto (`RN-13`/`RF-62`). |
| `JD-API-W03` | Ambos | `WARNING` | [auth.yaml](../../api/paths/auth.yaml), [contrato-api.md](../../api/contrato-api.md), `paths/*.yaml` | `DELETE /api/v1/auth/registro/cancelar` (Argon2id sin sesión) falta en la matriz de rate-limiting y omite `429` (`PS-33`); omisiones sistemáticas de `429`, `403` (CSRF/`CAMBIO_PASSWORD_REQUERIDO`/`TOTP_REQUERIDO`), `400` en auth, `409` en `DELETE .../remate`, `413`/`415` en `PUT .../imagen` y `Cache-Control: private, no-store` (`PS-23`). |
| `JD-API-W04` | Ambos | `WARNING` | [admin-configuracion.yaml](../../api/paths/admin-configuracion.yaml), [admin-configuracion.yaml (schema)](../../api/components/schemas/admin-configuracion.yaml) | `ConfiguracionSistemaDto` omite `referencia_instruccion` (expuesta en `DatosBancariosResponse`), usa `titular_cuenta` vs `titular`, no declara `required` para `GET` y `PATCH` declara `application/json` en lugar de `application/merge-patch+json`. |
| `JD-API-W05` | Ambos | `WARNING` | [contrato-api.md](../../api/contrato-api.md) (`L342-L347`) | Código de error `BAJA_ARCO_BLOQUEADA` diverge de `BAJA_BLOQUEADA` en [arquitectura-harrys.md](../../arquitectura-harrys.md) §5.1. |
| `JD-API-W06` | Juez A | `WARNING` | [admin-horarios.yaml](../../api/paths/admin-horarios.yaml) (`L1-L24`) | `GET /api/v1/admin/horarios` devuelve `EstadoTiendaResponse`/`VentanaPublica`, omitiendo `corte_minutos_previo`, `cupo_maximo` y `activa` necesarios para editar y reenviar `PUT /api/v1/admin/horarios/semana`. |
| `JD-API-W07` | Juez A | `WARNING` | [admin-inventario.yaml](../../api/paths/admin-inventario.yaml) (`L328-L355`) | `PUT /api/v1/admin/inventario/productos/{productoId}/insumos` carece de `GET` complementario para leer los vínculos actuales antes del reemplazo idempotente (`RF-51`). |
| `JD-API-W08` | Juez B | `WARNING` | [admin-recompensas.yaml](../../api/paths/admin-recompensas.yaml) (`L115-L149`) | `POST /api/v1/admin/recompensas/canjes/{canjeId}/sustituir` no explicita si transiciona `estado_canje` a `ENTREGADO` (`SM02`) o lo mantiene en `CONFIRMADO`. |
| `JD-API-W09` | Juez B | `WARNING` | [orders.yaml](../../api/components/schemas/orders.yaml) (`L69-L94`) | `OrdenLineaResumen` omite `promocion_aplicada`, subtotal por línea y `producto_entregado_id`. |
| `JD-API-W10` | Juez B | `WARNING` | [contrato-api.md](../../api/contrato-api.md) (`L258-L259`) | *(Pre-existente)* Falta explicitar la precedencia entre `PS-39` (`403 TOTP_REQUERIDO`) y `PS-14` (`403 CAMBIO_PASSWORD_REQUERIDO`) durante el arranque inicial del ADMIN sembrado para evitar *deadlock*. |
| `JD-API-W11` | Juez B | `WARNING` | [avisos.yaml](../../api/paths/avisos.yaml) (`L1-L16`) | `GET /api/v1/avisos` declara `security: []` en vez de autenticación opcional (`[{}, {CookieSession: []}]`) pese a devolver avisos personales a clientes autenticados. |
| `JD-API-W12` | Juez B | `WARNING` | [auth.yaml](../../api/paths/auth.yaml) (`L465-L487`) | `POST /api/v1/auth/cambiar-correo` no especifica respuesta ante `nuevo_email` duplicado (`200` anti-enumeración vs `409`). Nota pre-existente en DDL (fuera de `docs/api/`): `ck_codigo_verif_proposito` omite `CAMBIO_CORREO` y `canje` omite `cantidad`. |
| `JD-API-W13` | Ambos | `SUGGESTION` | Varios en `docs/api/` | Higiene menor: evitar nombres físicos de tablas/columnas en descripciones, separar esquema de respuesta para `dias-inhabiles`, incluir remate activo en `ProductoAdminItem`, hacer `limite_fiado_centavos` explícito (`required` nullable), `oneOf` XOR en `producto_id`/`insumo_id` de movimientos, `proveedor_nota`/`entrada_id` en entradas, encabezado `Location` en `201` y `409` en `totp/activar`. |

---

## 5. Bloque de Veredicto (Ronda 1)

```yaml
target_identity: F68CC014A02233F80290B851F32C188D668FBB72D231CF53C7337893C1C636FC
round: 1
confirmed: [JD-API-01, JD-API-02, JD-API-03, JD-API-04, JD-API-05]
suspect: [JD-API-S01]
contradictions: []
info: [JD-API-W01, JD-API-W02, JD-API-W03, JD-API-W04, JD-API-W05, JD-API-W06, JD-API-W07, JD-API-W08, JD-API-W09, JD-API-W10, JD-API-W11, JD-API-W12, JD-API-W13]
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: escalated
skill_resolution: paths-injected (.agents/skills/api-contract-design/SKILL.md, .agents/skills/security-audit/SKILL.md)
```

**Estado actual:** `JUDGMENT: ESCALATED ⚠️` (Ronda 1 — requiere autorización humana para aplicar correcciones de Ronda 1 y ejecutar re-juicio acotado).
