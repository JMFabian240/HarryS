# Auditoría de Artefactos de Documentación — Harry´S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 2026-12-16 |
| **Tipo** | Auditoría de documentación (consistencia y cobertura) |
| **Artefactos auditados** | [`alcance-harrys.md`](../../alcance-harrys.md) v2.7, [`stack-tecnologico-harrys.md`](../../stack-tecnologico-harrys.md) v1.2, [`arquitectura-harrys.md`](../../arquitectura-harrys.md) v3.1 |
| **Contexto normativo** | `AGENTS.md`, `.agents/rules/organizacion-docs.md` |
| **Auditoría previa** | Ninguna |
| **Método** | Lectura completa de los tres documentos y verificación de cada hallazgo contra el texto. Se excluyen preferencias de redacción. |

## Resumen

No se encontraron contradicciones de severidad alta ni violaciones de las exclusiones de la Sección 4 del alcance o de las reglas de `AGENTS.md`. Se registran 7 hallazgos de severidad media y 7 de severidad baja.

## Hallazgos

### Severidad media

| ID | Hallazgo | Evidencia |
| -- | -------- | --------- |
| M-01 | Los endpoints de días inhábiles y pausa de emergencia se asignan a dos módulos distintos. | `arquitectura-harrys.md:403` los ubica en `/api/v1/admin/horarios/`; `arquitectura-harrys.md:454` los define como `POST admin/orders/dias-inhabiles/` y `POST admin/orders/pausa-emergencia/`. |
| M-02 | `RN-18` (rehabilitación de *strikes*) carece de soporte arquitectónico más allá de los campos de progreso. No se describen: 3 ventas directas liquidadas desbloquean Compras, 3 compras liquidadas desbloquean Apartados/Pedidos, la venta directa suma a ambos contadores en paralelo y el fiado no cuenta hasta liquidarse. `RN-17` y `RN-18` no se citan en la arquitectura. | `alcance-harrys.md:136-140` frente a `arquitectura-harrys.md:283` (solo `progreso_rehab_compras` y `progreso_rehab_apartados`). |
| M-03 | `RN-01` exige depurar el correo de confirmación ARCO una vez enviado; la arquitectura y el stack solo describen depuración por plazo configurado o a 30 días. | `alcance-harrys.md:69`; `arquitectura-harrys.md:277`; `stack-tecnologico-harrys.md:71`. |
| M-04 | (Posible) No hay estrategia ante el agotamiento de la cuota diaria de Brevo (300 correos/día): sin prioridad por tipo de correo ni reenvío manual; un OTP o comprobante puede quedar `FALLIDO` tras los reintentos. | `arquitectura-harrys.md:373`, `arquitectura-harrys.md:469`, `stack-tecnologico-harrys.md:65`. |
| M-05 | (Posible) El administrador único no tiene garantía a nivel de datos: el rol `ADMIN` es un valor de columna sin restricción de unicidad, a diferencia del canje activo, que sí usa índice único parcial. | `alcance-harrys.md:15`, `alcance-harrys.md:273`; `arquitectura-harrys.md:274`, `arquitectura-harrys.md:285`, `arquitectura-harrys.md:685`. |
| M-06 | (Posible) `AGENTS.md` prohíbe aritmética de punto flotante en importes, pero ningún documento define cómo se representan los importes en el frontend (los decimales JSON se interpretan como `number` en JavaScript). | `arquitectura-harrys.md:390`; `stack-tecnologico-harrys.md:121`. |
| M-07 | Referencias a documentos inexistentes o ambiguos: `arquitectura.md` como arquitectura de referencia, "Metodología ICONIX, ERD" en el árbol de `docs/`, "Propuesta 7" sin documento fuente. Además, `organizacion-docs.md` nombra `maquinas-de-estado` y `modelado-datos` como subcarpetas y como documentos raíz (`maquinas-de-estado.md`, `modelo-datos.md`). | `arquitectura-harrys.md:573`, `arquitectura-harrys.md:755`, `arquitectura-harrys.md:771`; `stack-tecnologico-harrys.md:8`; `.agents/rules/organizacion-docs.md`. |

### Severidad baja

| ID | Hallazgo | Evidencia |
| -- | -------- | --------- |
| B-01 | La arquitectura solo cita por ID `CA-01`, `CA-08` y `CA-09`; `CA-02` a `CA-07` aparecen solo en el rango genérico. Tampoco cita `RN-02`, `04`, `05`, `07`, `08`, `12`, `14`, `16`, `17`, `18` y `24`, aunque todas salvo `RN-18` están cubiertas funcionalmente. | `arquitectura-harrys.md:606`. |
| B-02 | La política de reintentos del outbox define 3 intervalos para 5 intentos; no se especifica la espera de los intentos 4 y 5. | `arquitectura-harrys.md:373`. |
| B-03 | El alcance pide un código corto único; la arquitectura lo garantiza solo entre los activos del ciclo, lo que puede colisionar en búsquedas históricas. | `alcance-harrys.md:154`; `arquitectura-harrys.md:369`. |
| B-04 | El encabezado anuncia "cambios respecto a la v2.0", pero el registro mezcla los cambios de la v3.1 con la narrativa de la v3.0 (cita "Stack v1.1" y `FOR UPDATE NOWAIT`, ya reemplazados). | `arquitectura-harrys.md:5`, `arquitectura-harrys.md:743-773`. |
| B-05 | El árbol del repositorio omite `design/`, `.agents/` y `AGENTS.md`, y nombra la raíz `harrys/`. | `arquitectura-harrys.md:509-578`. |
| B-06 | (Posible) Sintaxis de diagramas dependiente de versión: relaciones entre paquetes en PlantUML (`DOM --> PG`, `CORE --> PG`) y `\n` literal en etiquetas Mermaid (preferible `<br/>`). | `arquitectura-harrys.md:28-40`, `arquitectura-harrys.md:145-146`. |
| B-07 | Erratas en el stack: punto sobrante en "`NetArchTest`., `BackgroundService`"; la versión `10.0.x` convive con versiones fijadas `10.0.0`. | `stack-tecnologico-harrys.md:45`, `stack-tecnologico-harrys.md:87`, `stack-tecnologico-harrys.md:199`. |

## Verificado y consistente

* Brevo SMTP (`smtp-relay.brevo.com:587`, STARTTLS, 300 correos/día) coincide entre stack y arquitectura.
* Versiones de .NET 10, EF Core 10, PostgreSQL 18, Vue 3.5, Vite 8, Tailwind 4, Nginx 1.28-alpine, node:24-alpine y Mailpit v1.34.0 coinciden entre stack y arquitectura.
* Topología de 3 contenedores, red, volúmenes y puertos coinciden.
* Roles SQL `harrys_owner`/`harrys_app`, `lock_timeout`, `SKIP LOCKED`, outbox y sesiones en PostgreSQL son coherentes.
* Zona horaria `America/Mexico_City` con persistencia UTC; importes en `decimal`/`NUMERIC(10,2)` y formato `Intl.NumberFormat` MXN.
* Baseline de 360 px y modo offline limitado a catálogo y códigos cortos activos con la leyenda "Actualizado el [fecha y hora]".
* Sin pasarelas en línea, QR o códigos de barras, OAuth, push nativas, WhatsApp/SMS ni CFDI; solo roles `CLIENTE` y `ADMIN`.
* Estados de orden, canje y pago coinciden con `RN-25`; los valores numéricos de ventanas, cortes, cancelación, expiración, depuración, *strikes*, límites y puntos coinciden con el alcance.
* Los nombres de archivo de `docs/` y sus referencias cumplen `kebab-case`.

## Recomendaciones

1. Unificar en un solo módulo los endpoints de días inhábiles y pausa de emergencia (M-01).
2. Documentar en la arquitectura el algoritmo de rehabilitación de `RN-18` y citar `RN-17`/`RN-18` (M-02).
3. Alinear la depuración del correo ARCO con `RN-01` (M-03).
4. Definir la representación de importes en el frontend (por ejemplo, centavos enteros o cadenas decimales) (M-06).
5. Decidir si el administrador único se garantiza con una restricción de base de datos (M-05) y si se necesita una política ante el agotamiento de cuota de correo (M-04).
6. Resolver las referencias inexistentes y la ambigüedad subcarpeta/documento raíz en `organizacion-docs.md` (M-07).
