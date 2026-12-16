# Re-auditoría de Artefactos de Documentación — Harry´S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 2026-12-16 |
| **Tipo** | Re-auditoría de documentación (consistencia tras cambios) |
| **Artefactos auditados** | [`alcance-harrys.md`](../../alcance-harrys.md) v2.8, [`stack-tecnologico-harrys.md`](../../stack-tecnologico-harrys.md) v1.3, [`arquitectura-harrys.md`](../../arquitectura-harrys.md) v3.2 |
| **Auditoría previa** | [`auditoria-docs-harrys-2026-12-16.md`](./auditoria-docs-harrys-2026-12-16.md) (alcance v2.7, stack v1.2, arquitectura v3.1) |
| **Método** | Lectura de los tres documentos y del diff desde la auditoría previa; verificación de los 11 cambios aplicados y pase general. Cada hallazgo se verificó contra el texto. |

## Resumen

Los cambios aplicados tras la auditoría previa son consistentes entre sí, salvo 4 hallazgos: 1 de severidad alta, 2 de severidad media y 1 de severidad baja. No se encontraron anclas rotas, violaciones de las exclusiones del alcance ni contradicciones nuevas fuera de los hallazgos listados.

## Hallazgos

| ID | Severidad | Hallazgo | Evidencia |
| -- | --------- | -------- | --------- |
| H-01 | Alta | El endpoint `POST orders/` todavía encola un comprobante por correo, lo que contradice el retiro de comprobantes por correo. | `arquitectura-harrys.md:442` ("encola comprobante") frente a `alcance-harrys.md:183`, `alcance-harrys.md:281` y `arquitectura-harrys.md:376`. |
| H-02 | Media | Varios importes de la API no siguen la convención de enteros en centavos con sufijo `_centavos`. | Convención en `arquitectura-harrys.md:396`; campo `total` en `arquitectura-harrys.md:181` y `:442`; "límite MXN" en `:453`; "monto en MXN o nulo" en `:458`. |
| H-03 | Media | La capacidad "650 sin dominio propio" del ADR-11 no cuadra con el stack: sin Resend, la cadena suma 750 correos/día. 650 solo resulta si Mailgun también exige dominio propio, lo que el documento no indica. | `arquitectura-harrys.md:771` frente a `stack-tecnologico-harrys.md:168`. |
| H-04 | Baja | El título de `RN-23` conserva "Respaldo por Nombre y Correo", aunque el cuerpo ya define el respaldo por nombre o usuario. | `alcance-harrys.md:154`. |

## Cambios verificados

| Cambio | Resultado |
| ------ | --------- |
| Retiro de comprobantes por correo | H-01; el resto es consistente. |
| ADR-11: prioridades, cadena de proveedores y límites | Consistente salvo H-03 (cuotas, variables `SMTP__PROVIDERS__N__*`, `EXPIRADO` y `email_proveedor_uso` coinciden). |
| Importes en centavos enteros | H-02. |
| Administrador único (`ux_usuario_admin_unico`) | Consistente. |
| Rehabilitación de *strikes* (`RN-18`) | Consistente con `alcance-harrys.md:136-140`. |
| Depuración del correo de confirmación ARCO | Consistente. |
| Endpoints de días inhábiles y pausa en `/admin/horarios/` | Consistente, sin restos en `admin/orders/`. |
| Código corto único en todo el histórico | Consistente. |
| Calendario de reintentos | Consistente. |
| Tabla de trazabilidad | Todas las ubicaciones citadas existen y los títulos coinciden con el alcance. |
| Versiones, raíz `HarryS/` y versiones NuGet | Consistentes. |

## Recomendaciones

1. Eliminar "y encola comprobante" de `POST orders/` (H-01).
2. Renombrar `total` a `total_centavos` y expresar el límite de fiado en centavos (H-02).
3. Corregir la capacidad sin dominio propio a 750 correos/día, o documentar por qué Mailgun también requiere dominio propio (H-03).
4. Ajustar el título de `RN-23` a "Respaldo por Nombre y Usuario" (H-04).
