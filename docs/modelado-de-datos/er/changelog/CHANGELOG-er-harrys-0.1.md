# Control de versiones del ER — Harry'S

| Versión | Fecha | Base | Cambios |
|---|---|---|---|
| 0.1 | 16/12/2026 | Alcance v2.12, RF, RNF, Política de Seguridad v1.2, Stack v1.7 | Primera versión: 37 entidades y 47 relaciones binarias. Sin atributos. |

## Criterios
- Solo relaciones binarias; cada muchos a muchos se resuelve con una entidad intermedia.
- Archivos: harrys-er-vX.Y.drawio. Cada iteración crea uno nuevo; los anteriores no se modifican.

## Pendientes por confirmar
1. Aviso: ¿se guarda qué usuarios leyeron un aviso global? Si es así, falta la entidad Lectura_Aviso.
2. Proveedor_Correo: el stack configura los proveedores por variables de entorno. ¿Deben ser tabla o solo se guarda el uso de cuota?
3. Contrastar con la Arquitectura v3.6 (no se compartió).

## Restricciones que las líneas no muestran
- Reprogramacion pertenece a una orden o a un canje, nunca a ambos.
- Articulo_Inventario es producto o insumo, nunca ambos.
- Orden incluye las ventas directas; por eso el usuario y la ventana son opcionales.
