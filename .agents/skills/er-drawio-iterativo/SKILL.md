---
name: er-drawio-iterativo
description: Crea y evoluciona el diagrama Entidad-Relación (notación Chen) en draw.io a partir de alcance, requisitos, arquitectura y política de seguridad. Solo entidades y relaciones binarias, líneas rectas o a 90°, cardinalidades visibles y control de versiones por iteración. Úsala cuando se pida un ER, su rediseño o un cambio de versión.
---

# ER en draw.io, iterativo y versionado

## Insumos (leer completos, no de memoria)
1. `alcance` (reglas de negocio RN), requisitos funcionales y **arquitectura** (sus tablas fijan los nombres de las entidades).
2. Política de seguridad y stack: entidades de acceso, auditoría y motor de BD.
3. Si falta la arquitectura, pedirla: cambia las entidades.
4. Archivos grandes: leer con `offset`/`limit`.

## Reglas del diagrama (las fija el usuario)
- Entidades: rectángulos **azules** (`#dae8fc`). Relaciones: rombos **verdes** (`#d5e8d4`).
- Solo relaciones **binarias**. Prohibidas las ternarias: toda N:M o ternaria se resuelve con una entidad intermedia.
- Cada relación muestra cardinalidad junto a cada entidad: `1`, `0..1`, `0..N`, `1..N`.
- Líneas solo rectas u ortogonales (90°). Diagonales solo si es estrictamente necesario.
- Sin cruces, sin líneas que atraviesen entidades, sin entidades encimadas.
- Solo entidades y relaciones; **sin atributos** hasta que el usuario los pida.
- Normalización hasta 3FN, y 4FN si hace falta. Una relación redundante por dependencia transitiva se evita, o se documenta como desnormalización deliberada.
- **No modificar los documentos del usuario**: las diferencias se anotan en el changelog.

## Método
1. **Entidades**: tablas de la arquitectura + las que RF/RN exigen y la arquitectura omite − las que sobran (atributos o derivadas de movimientos).
2. **Relaciones binarias con cardinalidad**, desde las RN (límites, exclusividades, opcionales).
3. **Orden**: una entidad rectora por dominio (p. ej. cuenta, cliente, orden, producto), satélites alineados en columnas, relaciones horizontales o verticales; si no se puede recto, 1–2 codos con puntos de paso.
4. **Generar con `er_drawio.py`** (ver `ejemplo_spec.py` en esta misma carpeta de skill): `ent()`, `hor()`, `ver()` y `rel()` con puntos de paso.
5. **Validar** con `er.validar()` antes de entregar: sin DIAGONAL, SUELTA, CRUCE, ENCIMA ni ATRAVIESA. Debe devolver vacío.
6. **Revisar la vista previa** (`er.vista_previa()`) abriendo el PNG; corregir líneas sueltas o encimados hasta que quede limpio.
7. **Contrastar con la arquitectura**: nombres iguales a las tablas; listar altas, bajas y diferencias.

## Control de versiones y estructura de carpetas (`docs/modelado-de-datos/er/`)
- **Versión vigente:** cada nueva versión del diagrama (`<proyecto>-er-vX.Y.drawio`) se guarda directamente en `docs/modelado-de-datos/er/`. Nunca sobrescribir una versión anterior.
- **Histórico de versiones:** al generar una versión nueva, la versión previa se archiva en `docs/modelado-de-datos/er/versiones/<proyecto>-er-vX.Y.drawio`.
- **Plan de correcciones:** antes o al realizar cada modificación del ER, se crea su plan de correcciones en `docs/modelado-de-datos/er/plan-correcciones/plan-correcciones-er-vX.Y.md` (con los cambios a aplicar y criterios de verificación).
- **Changelog:** al crear cada nueva versión, el registro de cambios se guarda y actualiza en `docs/modelado-de-datos/er/changelog/changelog-er-<proyecto>.md` con tabla (versión, fecha, base, cambios) y secciones: criterios, pendientes, restricciones que las líneas no muestran (exclusividad entre relaciones, p. ej. "pertenece a un producto o a un insumo, nunca a ambos") y diferencias con los documentos.
- Subir versión menor por cada cambio pedido. Entregar el `.drawio` vigente, su plan de correcciones y el changelog actualizados juntos.

## Criterios de diseño aprendidos (Harry'S)
- Entidad central con demasiadas relaciones: separarla en identidad (`Usuario`), acceso (`Cuenta_Acceso`) y rol de negocio (`Cliente`) con relaciones 1:1; auditoría, correos, avisos e idempotencia quedan en `Usuario`.
- Datos incrustados en la tabla central (TOTP, límite de fiado) pasan a entidades propias (`Credencial_TOTP`, `Excepcion_Limite_Fiado`) para no tocar la arquitectura.
- Los historiales cuelgan de su saldo o contador (`Movimiento_Puntos` de `Saldo_Puntos`), no del usuario.
- Un dato que ningún requisito pide (p. ej. lectura de avisos globales) no se modela.
- Indicar siempre qué es desnormalización deliberada (`Saldo_Puntos`, `Contador_Strikes` son derivables).
- Configuración externa (proveedores de correo) no es entidad; solo se modela su registro de uso.

## Entrega
Respuesta corta: qué cambió, qué queda por confirmar y las diferencias con los documentos. Preguntar antes de agregar atributos.
