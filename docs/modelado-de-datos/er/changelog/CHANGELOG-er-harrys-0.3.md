# Control de versiones del ER — Harry'S

| Versión | Fecha | Base | Cambios |
|---|---|---|---|
| 0.1 | 16/12/2026 | Alcance v2.12, RF, RNF, Política de Seguridad v1.2, Stack v1.7 | Primera versión: 37 entidades y 47 relaciones binarias. Sin atributos. |
| 0.2 | 16/12/2026 | + Arquitectura v3.6 | Alineado con las tablas de la arquitectura. Altas: Saldo_Puntos, Contador_Strikes, Movimiento_Fiado, Dia_Inhabil y Pausa_Emergencia (sustituyen a Evento_Operativo), relación "ventana original". Bajas: Reprogramacion (son atributos de orden y canje), Preparacion y Detalle_Entrada (son movimientos de inventario), Articulo_Inventario, Proveedor_Correo (configuración). Nombres igualados a las tablas. Decisión: no se guarda la lectura de avisos globales. |
| 0.3 | 16/12/2026 | v0.2 | Usuario se separa en Usuario, Cuenta_Acceso y Cliente (de 17 a 6 relaciones). Nuevas: Credencial_TOTP y Excepcion_Limite_Fiado. Movimiento_Puntos cuelga de Saldo_Puntos y Movimiento_Strikes de Contador_Strikes. |

## Criterios
- Solo relaciones binarias; cada muchos a muchos se resuelve con una entidad intermedia.
- Archivos: harrys-er-vX.Y.drawio. Cada iteración crea uno nuevo; los anteriores no se modifican.

## Notas y pendientes
1. Sesion_2FA: la política la guarda en el servidor, pero la arquitectura no la lista como tabla.
2. Saldo_Puntos y Contador_Strikes son datos derivados de sus movimientos; se conservan porque la arquitectura los define (desnormalización deliberada).
3. Movimiento_Fiado no se une directo a Usuario: se llega por Pago y Orden, para no crear una dependencia transitiva (3FN). Revisar, porque el módulo Fiado no debe leer tablas de Orders.
4. Aviso_InApp: la lectura solo se guarda en avisos personales (RF-104), como atributo.

## Restricciones que las líneas no muestran
- Movimiento_Inventario pertenece a un producto o a un insumo, nunca a ambos.
- Orden incluye las ventas directas; por eso el usuario y la ventana son opcionales.

## Diferencias del ER v0.3 con la Arquitectura v3.6 (documentos sin modificar)
- `usuario` guarda el TOTP (`totp_secreto_cifrado`, `totp_activo`, `totp_ultimo_paso`): en el ER es Credencial_TOTP.
- `usuario.limite_fiado_override`: en el ER es Excepcion_Limite_Fiado (sin fila = límite general; monto 0 = no puede fiar).
- Cuenta_Acceso y Cliente no existen como tablas en la arquitectura.
