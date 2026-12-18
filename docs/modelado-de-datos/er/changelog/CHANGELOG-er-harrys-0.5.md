# Control de versiones del ER — Harry'S

| Versión | Fecha | Base | Cambios |
|---|---|---|---|
| 0.1 | 16/12/2026 | Alcance v2.12, RF, RNF, Política de Seguridad v1.2, Stack v1.7 | Primera versión: 37 entidades y 47 relaciones binarias. Sin atributos. |
| 0.2 | 16/12/2026 | + Arquitectura v3.6 | Alineado con las tablas de la arquitectura. Altas: Saldo_Puntos, Contador_Strikes, Movimiento_Fiado, Dia_Inhabil y Pausa_Emergencia (sustituyen a Evento_Operativo), relación "ventana original". Bajas: Reprogramacion (son atributos de orden y canje), Preparacion y Detalle_Entrada (son movimientos de inventario), Articulo_Inventario, Proveedor_Correo (configuración). Nombres igualados a las tablas. Decisión: no se guarda la lectura de avisos globales. |
| 0.3 | 17/12/2026 | ER v0.2 | Separación de Usuario, Cuenta_Acceso y Cliente; 38 entidades y 43 relaciones binarias. |
| 0.4 | 18/12/2026 | ER v0.3 | Altas de 4 relaciones binarias (`Cliente`–`Movimiento_Fiado`, sustitución en `Orden_Linea` y `Canje`, y `ventana original` en `Canje`). 38 entidades y 47 relaciones binarias. |
| 0.5 | 18/12/2026 | ER v0.4 + Revisión Adversarial (`JD-01`..`JD-09`) | Altas: `Credencial_TOTP` (`Cuenta_Acceso 1 — 0..1 Credencial_TOTP`, reubicando `Codigo_Recuperacion_TOTP`), `Excepcion_Limite_Fiado` (`Cliente 1 — 0..1 Excepcion_Limite_Fiado`) y relación `Email_Proveedor_Uso 0..1 — 0..N Email_Outbox`. Ajuste: `Orden 1 — 1 Pago`. Estandarización visual de todas las entidades a tamaño compacto (`160–190 × 60 px`) con 0 errores de validación geométrica. **40 entidades y 50 relaciones binarias.** |

## Criterios
- Solo relaciones binarias; cada muchos a muchos se resuelve con una entidad intermedia.
- Archivos: `harrys-er-vX.Y.drawio` en `docs/modelado-de-datos/er/` y versiones anteriores archivadas en `docs/modelado-de-datos/er/versiones/`. Nunca sobrescribir versiones previas.
- Entidades de tamaño uniforme compacto sin cruces, diagonales, líneas sueltas ni encimados (`er.validar()` = vacío).

## Decisiones y Notas Vigentes (v0.5)
1. **`Orden (1) — [cobra] — (1) Pago` (`JD-01`):** Cada orden posee un único registro de pago (`Pendiente → Pagado | Fiado → Pagado`), prohibiendo abonos parciales (`RN-20`, Sección 4.1).
2. **`Credencial_TOTP` (`JD-02`) y `Excepcion_Limite_Fiado` (`JD-03`):** Se extraen como entidades independientes para evitar una *God Table* en `Usuario`/`Cuenta_Acceso`, mantener 3FN y aislar las reglas de crédito del dominio `Fiado`.
3. **Desnormalizaciones deliberadas y frontera ADP (`JD-04`, `JD-05`):**
   - `Saldo_Puntos` y `Contador_Strikes` son derivados de sus movimientos; se conservan porque la arquitectura los define.
   - `Movimiento_Fiado` se enlaza con `Cliente` (`1` a `0..N`) para que el módulo `Fiado` consulte el adeudo sin leer tablas de `Orders` (ADP). Es seguro por ser un libro mayor inmutable escrito únicamente desde `Orders` en transacción ACID.
   - Las referencias hacia arriba desde libros mayores de módulos inferiores (`Movimiento_Fiado → Pago`, `Movimiento_Inventario → Orden_Linea / Canje`, `Movimiento_Strikes → Orden`, `Movimiento_Puntos → Orden`) se conservan en el ER conceptual y se materializan en EF Core como **IDs escalares sin propiedades de navegación** entre módulos para cumplir `NetArchTest.Rules`.
4. **`Email_Proveedor_Uso` (`JD-09`):** Enlazada a `Email_Outbox` (`0..1` a `0..N`, relación `contabiliza`) para dar integridad referencial y trazabilidad de cuota al proveedor que despachó cada correo (`RF-109`).
5. **`Sesion_2FA`:** Ratificada (`Cuenta_Acceso 1 — 0..N Sesion_2FA`) por `PS-44` al no usar Redis.
6. **Ciclo de baja ARCO (`PS-28`):** Se elimina físicamente `Cuenta_Acceso` y sus dependientes de seguridad (`Sesion_Usuario`, `Sesion_2FA`, `Dispositivo_Verificado`, `Codigo_Verificacion`, `Credencial_TOTP`, `Codigo_Recuperacion_TOTP`); `Evento_Seguridad` conserva historial sin PII (`0..1`); `Usuario` y `Cliente` se conservan anonimizados sin PII para preservar integridad contable y auditoría.

## Restricciones que las líneas no muestran
- `Movimiento_Inventario` pertenece a un producto, a un insumo o a un movimiento de orden/canje según el tipo de operación, nunca a `Producto` e `Insumo` simultáneamente.
- `Orden` incluye ventas directas; por eso `Cliente` y `Ventana_Entrega` son opcionales (`0..1`).
- `Configuracion_Sistema`, `Dia_Inhabil` y `Pausa_Emergencia` operan como entidades globales/calendario sin FK directa hacia órdenes o canjes.

## Diferencias del ER v0.5 con Arquitectura v3.6 (pendiente de sincronización al congelar el ER)
- `usuario` en Arquitectura v3.6 incrusta TOTP y `limite_fiado_override`: en el ER viven en `Credencial_TOTP` y `Excepcion_Limite_Fiado`.
- `Cuenta_Acceso`, `Cliente` y `Sesion_2FA` deben reflejarse en el módulo `Auth` de Arquitectura v3.6.
- `canje` incorpora `recompensa_entregada_id` y `ventana_original_id`; `movimiento_fiado` incorpora `cliente_id`.
- `email_outbox.proveedor` se normaliza con FK hacia `email_proveedor_uso`.
