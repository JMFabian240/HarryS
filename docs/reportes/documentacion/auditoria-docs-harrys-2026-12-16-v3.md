# Auditoría de Sincronización de Documentos (v3) — Harry'S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 16 de diciembre de 2026 |
| **Tipo** | Sincronización entre documentos rectores (solo lectura) |
| **Documentos auditados** | Alcance v2.11, Stack v1.6, Arquitectura v3.5, Política de Seguridad v1.1, `AGENTS.md`, `.agents/skills/AGENT.md`, `.agents/rules/organizacion-docs.md` |
| **Auditoría previa** | [`auditoria-docs-harrys-2026-12-16-v2.md`](./auditoria-docs-harrys-2026-12-16-v2.md) |

## 1. Consistente

Versiones cruzadas entre los cuatro documentos; cadena y cuotas de proveedores de correo; `Otp.NET 1.4.1` en tabla y `Directory.Packages.props`; cookie `__Host-harrys_device`; índice único parcial del `ADMIN`; importes en centavos en la API; sin restos de "sin OTP", versiones anteriores fuera de historiales ni nombres fuera de `kebab-case`.

## 2. Hallazgos

| ID | Severidad | Ubicación | Hallazgo | Corrección propuesta |
| :---- | :---- | :---- | :---- | :---- |
| D-01 | Alta | `.agents/skills/AGENT.md` (exclusiones) | Sigue listando "2FA por login" como excluido. | Cambiar a "segundo factor en cada inicio de sesión desde un dispositivo verificado". |
| D-02 | Media | Política PS-17 | Habla de aritmética en centavos con `checked`, pero el dominio usa `decimal` y convierte en la frontera de la API. | PS-17: conversión centavos↔`decimal` con `checked`, rechazando desbordamiento y valores no enteros. |
| D-03 | Media | Alcance (plan de entregas y roles) | La Entrega 1 y las descripciones de Cliente y Administrador no mencionan la verificación en dos pasos. | Agregarla a la Entrega 1 y a ambos roles. |
| D-04 | Media | Arquitectura (resumen de `/api/v1/auth/` y matriz RBAC) | Omiten segundo factor, TOTP, dispositivos y `TOTP_REQUERIDO`. | Agregarlos. |
| D-05 | Media | Arquitectura (tabla de módulos) | `Auth` no lista `dispositivo_verificado` ni `codigo_recuperacion_totp`; `Notifications` no lista `email_proveedor_uso`; `clave_idempotencia` no tiene módulo. | Agregarlas. |
| D-06 | Media | Arquitectura (despliegue, contenedores, respaldos) y Stack (contenedor `api`) | Falta el volumen `/app/keys` de Data Protection. | Agregar el volumen y su respaldo. |
| D-07 | Media | Stack y Arquitectura (respaldos) | No mencionan `age` ni remiten a la política para retención y prueba de restauración. | Agregar `age` y la referencia a PS-29. |
| D-08 | Media | Arquitectura (límites de Nginx) | No incluyen `/auth/segundo-factor/`. | Agregar la ruta. |
| D-09 | Media | Política PS-28 y PS-43 vs. Arquitectura | La política dice "eliminan" dispositivos; la arquitectura usa `revocado_en`. | Revocar con `revocado_en` y purgar físicamente en la baja ARCO. |
| D-10 | Baja | Stack y Política | No tienen sección de historial de cambios. | Agregarla. |
| D-11 | Baja | Política PS-42 | Omite `Path=/` y la ausencia de `Domain`, que exige el prefijo `__Host-`. | Agregarlos. |
| D-12 | Baja | Arquitectura (contingencia sin internet) | Dice que el código corto se consulta "o su correo", contra `RN-23`. | Quitar "(o su correo)". |
| D-13 | Baja | Stack (paquetes de la Entrega 1) | No incluye `Otp.NET`. | Agregarlo. |
| D-14 | Baja | Stack (rate limiting) | No menciona segundo factor ni canjes. | Agregarlos o remitir a la política. |
| D-15 | Baja | Política PS-33 vs. PS-35 | Login 10/min en la API y 5/min en Nginx sin aclarar cuál manda. | Aclarar que Nginx es la capa perimetral más estricta. |
| D-16 | Baja | Arquitectura vs. Política PS-25 | El límite de 3 MB por imagen solo está en la arquitectura. | Moverlo a la política o citarla. |
| D-17 | Baja | `AGENTS.md` y `.agents/skills/AGENT.md` (fila Seguridad) | No mencionan TOTP, dispositivos ni la política como fuente. | Agregarlos. |

## 3. Veredicto

Las versiones y los valores clave coinciden, pero la sincronización está incompleta: 1 hallazgo Alto y 8 Medios, principalmente por la verificación en dos pasos agregada en Alcance v2.11.
