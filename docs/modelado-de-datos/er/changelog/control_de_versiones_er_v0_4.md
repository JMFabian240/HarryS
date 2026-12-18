# Control de versiones del ER — Harry'S

| Versión | Fecha | Base | Cambios |
|---|---|---|---|
| 0.1 | 16/12/2026 | Alcance v2.12, RF, RNF, Política de Seguridad v1.2, Stack v1.7 | Primera versión: 37 entidades y 47 relaciones binarias. Sin atributos. |
| 0.2 | 16/12/2026 | + Arquitectura v3.6 | Alineado con las tablas de la arquitectura. Altas: Saldo_Puntos, Contador_Strikes, Movimiento_Fiado, Dia_Inhabil y Pausa_Emergencia (sustituyen a Evento_Operativo), relación "ventana original". Bajas: Reprogramacion (son atributos de orden y canje), Preparacion y Detalle_Entrada (son movimientos de inventario), Articulo_Inventario, Proveedor_Correo (configuración). Nombres igualados a las tablas. Decisión: no se guarda la lectura de avisos globales. |
| 0.3 | 17/12/2026 | ER v0.2 | Separación de Usuario, Cuenta_Acceso y Cliente; 38 entidades y 43 relaciones binarias. |
| 0.4 | 18/12/2026 | ER v0.3 | Altas de 4 relaciones binarias: `Cliente`–`Movimiento_Fiado`, sustitución en `Orden_Linea` (`Producto`) y `Canje` (`Recompensa`), y `ventana original` en `Canje`. Ratificación de `Sesion_2FA` y `Contador_Strikes`, definición del ciclo ARCO y actualización del encabezado; 38 entidades y 47 relaciones binarias. |

## Criterios
- Solo relaciones binarias; cada muchos a muchos se resuelve con una entidad intermedia.
- Archivos: `harrys-er-vX.Y.drawio`. Cada iteración crea uno nuevo; los anteriores no se modifican.

## Notas y pendientes vigentes
1. `Sesion_2FA`: ratificada en el ER (`Cuenta_Acceso` 1 a 0..N) por `PS-44` al no usar Redis; falta listarla como tabla del módulo `Auth` en Arquitectura.
2. Desnormalizaciones deliberadas:
   - `Saldo_Puntos` y `Contador_Strikes` son datos derivados de sus movimientos; se conservan porque la arquitectura los define.
   - `Movimiento_Fiado` se enlaza directamente a `Cliente` además de `Pago` para respetar la frontera modular ADP (el módulo `Fiado` no debe leer tablas de `Orders`). Es seguro por ser un libro mayor inmutable escrito únicamente desde `Orders`.
3. `Aviso_InApp`: la lectura solo se guarda en avisos personales (`RF-104`), como atributo.

## Restricciones que las líneas no muestran
- `Movimiento_Inventario` pertenece a un producto o a un insumo, nunca a ambos.
- `Orden` incluye las ventas directas; por eso el cliente y la ventana son opcionales.

## v0.3 — Decisiones base (vigentes)
- `Usuario` conserva avisos, correo, auditoría e idempotencia; `Cuenta_Acceso` concentra seis relaciones de seguridad; `Cliente` concentra las relaciones comerciales.
- `Movimiento_Puntos` depende de `Saldo_Puntos`; `Movimiento_Strikes` de `Contador_Strikes`. Conservar las filas padre durante reinicios y anonimización; no borrar el historial.
- `Usuario` a `Cuenta_Acceso` y `Cliente`: `1` a `0..1`; cuenta obligatoria para identidades activas, perfil `Cliente` solo para rol cliente.
- `Orden` mantiene `Cliente` opcional para venta directa anónima.

## v0.4 — Decisiones y pendientes
- **Nuevas relaciones (+4):**
  - `Cliente (1) — [registra fiado] — (0..N) Movimiento_Fiado` (`Cliente` pasa a concentrar seis relaciones comerciales).
  - `Orden_Linea (0..N) — [entrega sustituto] — (0..1) Producto` (`RN-19`).
  - `Canje (0..N) — [entrega sustituto] — (0..1) Recompensa` (`RN-24`, mantiene 3FN dentro de `Loyalty`).
  - `Canje (0..N) — [ventana original] — (0..1) Ventana_Entrega` (`RN-06`, `RF-106`, simétrica con `Orden`).
- **Ratificaciones:**
  - `Contador_Strikes` conserva cardinalidad `1` a `0..1` con `Cliente` (fila única agregada para `Compras` y `Apartados/Pedidos`).
  - `Sesion_2FA` se conserva como entidad independiente de `Sesion_Usuario`.
- **Ciclo de baja ARCO (`PS-28`):**
  - Se elimina físicamente `Cuenta_Acceso` junto con sus dependientes de seguridad (`Sesion_Usuario`, `Sesion_2FA`, `Dispositivo_Verificado`, `Codigo_Verificacion`, `Codigo_Recuperacion_TOTP`). `Evento_Seguridad` conserva su historial sin PII con `cuenta_acceso_id = NULL`.
  - `Usuario` se conserva anonimizado (`baja-<id>`) para mantener integridad en `Registro_Auditoria` y `Solicitud_ARCO`.
  - `Cliente` se conserva sin PII junto con sus saldos, contadores e historial comercial/contable.
- **Metadatos:** encabezado del diagrama actualizado a `Versión 0.4 · 18/12/2026`.
- **Pendiente de sincronización en documentos rectores (cuando se congele el ER):**
  - Agregar `sesion_2fa` al módulo `Auth` en Arquitectura.
  - Agregar `cliente_id` en `movimiento_fiado`, y `recompensa_entregada_id` + `ventana_original_id` en `canje`.
  - Alinear nombres de FKs (`usuario_id` a `cuenta_acceso_id` / `cliente_id`), ciclo ARCO y jerarquía global de bloqueos `FOR UPDATE` en Arquitectura, RF/RNF y Política. No se modificaron aún los documentos rectores.