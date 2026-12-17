# Auditoría de Sincronización de Documentos (v4) — Harry'S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 16 de diciembre de 2026 |
| **Tipo** | Sincronización entre documentos rectores y archivos de desarrollo (solo lectura) |
| **Documentos auditados** | Alcance v2.12, Stack v1.7, Arquitectura v3.6, Política de Seguridad v1.2, reglas de agentes, `docker-compose.yml`, `Dockerfile.dev`, `database/dev-init/01-roles.sh`, `Directory.Packages.props` y el árbol de carpetas |
| **Auditoría previa** | [`auditoria-docs-harrys-2026-12-16-v3.md`](./auditoria-docs-harrys-2026-12-16-v3.md) |

## 1. Estado de hallazgos previos

D-01 a D-17 cerrados. Versiones cruzadas, historiales, `Directory.Packages.props`, `docker-compose.yml` frente al stack y la arquitectura, y rutas de la sección 9.1 de la política coinciden.

## 2. Hallazgos nuevos

| ID | Severidad | Ubicación | Hallazgo | Corrección propuesta |
| :---- | :---- | :---- | :---- | :---- |
| M-01 | Media | `database/dev-init/01-roles.sh` | Da `UPDATE` y `DELETE` por defecto a `harrys_app`, contra la inmutabilidad de `registro_auditoria` y `movimiento_inventario` (ADR-08). | Revocarlos sobre esas tablas en la migración y documentarlo. |
| M-02 | Media | Raíz y `.github/workflows/` | No existen `.env.example` ni `ci.yml`, que los documentos y el compose dan por existentes. | Crear `.env.example` (bloqueado para el asistente) y marcar `ci.yml` como por crear. |
| M-03 | Media | Arquitectura (automatización de CI) | Omite Trivy, auditoría de dependencias y verificación del compose de producción. | Agregarlas. |
| M-04 | Media | Arquitectura y Stack (comandos CLI) | Solo nombran `seed-base` y `seed-demo`, no `admin-bootstrap` ni `admin-reset-totp`. | Agregarlos. |
| M-05 | Media | Arquitectura (depuración física y revocación) | No reflejan la purga física de sesiones y dispositivos en la baja ARCO (PS-28). | Matizar ambos textos. |
| M-06 | Media | Política 9.1 vs. PS-12 | "5 códigos fallidos invalidan el *token*" no corresponde a un *token* de 256 bits por enlace. | Quitar la frase o definir el código corto de recuperación. |
| B-01 | Baja | Stack y Arquitectura (secretos) | Falta el certificado de Data Protection entre los *secrets*. | Agregarlo. |
| B-02 | Baja | Arquitectura (límites de Nginx) | Enumera cinco rutas; la política cubre más. | Decir "todo `/auth/` anónimo". |
| B-03 | Baja | Arquitectura (*endpoints*) | No hay fila para la subida de imágenes; el límite de 1 MB del resto de la API (PS-24) no aparece. | Agregar el *endpoint* y el límite. |
| B-04 | Baja | Arquitectura (variables de aplicación) | Falta `VITE_API_PROXY_TARGET`. | Agregarla. |
| B-05 | Baja | `docker-compose.yml` vs. Arquitectura | El `api` de desarrollo recibe la credencial de `harrys_owner`. | Aclarar la excepción de desarrollo. |
| B-06 | Baja | Árbol de la arquitectura | Faltan los `.dockerignore`; varios archivos aún no existen. | Agregarlos y marcar lo pendiente. |
| B-07 | Baja | Stack | Dice que se fijan versiones menores, pero las imágenes de desarrollo son flotantes. | Reformular o fijar. |
| B-08 | Baja | Stack 3.3 | Comentarios del `props` en español frente al archivo en inglés; `dotnet-ef` sin fila en la tabla 3.1. | Unificar y agregar la fila. |
| B-09 | Baja | `.agents/skills/AGENT.md`, `.agents/rules/organizacion-docs.md` | La guía de seguridad no menciona TOTP; falta el tipo `reportes/documentacion/`. | Agregarlos. |
| B-10 | Baja | Stack (Entrega 1) | No menciona los contenedores de desarrollo `api` y `frontend`, `age` ni Trivy. | Agregarlos. |

## 3. Veredicto

Sin hallazgos altos; quedan 6 medios y 10 bajos de sincronización con la infraestructura de desarrollo recién creada.
