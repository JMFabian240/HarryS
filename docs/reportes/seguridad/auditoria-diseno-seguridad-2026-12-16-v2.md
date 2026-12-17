# Re-auditoría de Seguridad del Diseño — Harry'S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 16 de diciembre de 2026 |
| **Tipo** | Re-auditoría de diseño (solo lectura), posterior a la verificación en dos pasos por dispositivo |
| **Documentos auditados** | Alcance v2.11, Stack v1.6, Arquitectura v3.5, Política de Seguridad v1.1 |
| **Auditoría previa** | [`auditoria-diseno-seguridad-2026-12-16.md`](./auditoria-diseno-seguridad-2026-12-16.md) |

## 1. Estado de los hallazgos previos (S-01 a S-26)

| Estado | Hallazgos |
| :---- | :---- |
| Cerrado | S-01, S-02, S-03, S-04, S-05, S-07, S-08, S-09, S-10, S-11, S-12, S-13, S-14, S-15, S-16, S-17, S-18, S-19, S-20, S-21, S-22, S-23, S-24, S-26 |
| Parcial | **S-06**: los mensajes ya son uniformes (PS-08, PS-13), pero no el tiempo de respuesta. Un usuario inexistente no calcula Argon2id y se distingue por latencia. |
| Diferido | **S-25**: bordes horarios, al plan de pruebas (política, sección 10). |

## 2. Hallazgos nuevos

| ID | Severidad | Hallazgo | Evidencia | Corrección propuesta | Documento |
| :---- | :---- | :---- | :---- | :---- | :---- |
| N-01 | Alta | Toma del `ADMIN` antes de configurar TOTP: con solo la contraseña semilla, quien entre primero registra su propio TOTP y se queda con los códigos de recuperación; el dueño no puede desactivarlo. | `arquitectura-harrys.md` (endpoint `auth/totp/*`), PS-14, PS-39 | Token de arranque de un solo uso para el primer acceso del `ADMIN` sin TOTP; alerta al configurar TOTP. | Arquitectura, Política |
| N-02 | Media | El segundo factor solo se limita por IP; la sesión parcial no tiene TTL, vinculación ni tope de fallos para TOTP y códigos de recuperación. | PS-41, PS-44; endpoint `auth/segundo-factor/` | Máximo 5 fallos por sesión parcial y por cuenta (cuentan para PS-07); sesión parcial de un solo uso con TTL de 10 min; ID de sesión nuevo al completar. | Política, Arquitectura |
| N-03 | Media | No hay registro ni avisos de eventos de autenticación (dispositivo nuevo, cambios de TOTP, fallos repetidos). | PS-26; `registro_auditoria` | Lista de eventos de seguridad registrados sin datos personales; aviso al usuario por dispositivo nuevo o cambio de TOTP. | Política |
| N-04 | Media | Bloqueo repetido del `ADMIN` por terceros: 5 fallos cada 15 min niegan el acceso de forma sostenida. | PS-07 | No contar contra el bloqueo los fallos sin cookie de dispositivo del `ADMIN`, o bloquear por par IP + cuenta. | Política |
| N-05 | Media | Sin procedimiento para recuperar un TOTP perdido (dispositivo y códigos), ni para el `ADMIN` único ni para clientes. | `auth/totp/desactivar/`; `RN-01` | Reinicio del TOTP del `ADMIN` por CLI en el servidor y del cliente por el `ADMIN` con verificación presencial, ambos auditados. | Alcance, Arquitectura |
| N-06 | Baja | La cookie de dispositivo debe validarse contra su `usuario_id`; renovación sin tope absoluto; equipos públicos. | PS-42 | Token válido solo para su usuario; tope absoluto; aviso de no recordar equipos públicos. | Política |
| N-07 | Baja | Reutilización concurrente de TOTP y degradación a código por correo para cuentas con TOTP activo. | PS-38 | Actualización atómica de `totp_ultimo_paso`; con TOTP activo, aceptar solo TOTP o código de recuperación. | Política |
| N-08 | Baja | Códigos y enlaces de un solo uso quedan en `email_outbox` hasta 30 días. | PS-26, PS-28 | Borrar el cuerpo de los correos P1 con código al confirmarse el envío. | Política |
| N-09 | Baja | Las llaves de Data Protection viajan en el mismo respaldo que los secretos TOTP cifrados. | PS-45, PS-29 | Respaldar las llaves por separado o protegerlas con certificado propio. | Política |
| N-10 | Baja | Faltan escaneo de imágenes Docker, regla contra redirecciones abiertas y auditoría del restablecimiento de contraseña y reinicio de TOTP por el `ADMIN`. | Stack (CI), arquitectura (`registro_auditoria`) | Escáner de imágenes en CI; solo rutas relativas internas en redirecciones; ampliar la auditoría. | Stack, Política, Arquitectura |
| N-11 | Baja | `read_only` de contenedores "donde es posible", sin verificación. | Arquitectura, endurecimiento de contenedores | Fijar qué contenedores son `read_only` y verificarlo en CI. | Arquitectura |

## 3. Contradicciones con el alcance

Ninguna. Se respetan `RN-02` (mínimo de 8 caracteres) y las exclusiones de la sección 4 (sin QR, SMS, WhatsApp, OAuth ni push; administrador único).

## 4. Veredicto

Los hallazgos S-01 a S-26 están cubiertos salvo S-06 (parcial) y S-25 (diferido). El diseño de dos pasos introduce un hallazgo **Alto (N-01)** y cuatro **Medios (N-02 a N-05)** que deben cerrarse antes de iniciar la implementación.
