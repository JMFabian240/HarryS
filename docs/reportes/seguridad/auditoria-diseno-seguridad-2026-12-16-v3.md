# Re-auditoría de Seguridad del Diseño (v3) — Harry'S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 16 de diciembre de 2026 |
| **Tipo** | Re-auditoría de diseño (solo lectura) tras cerrar N-01 a N-11 y definir límites por endpoint |
| **Documentos auditados** | Alcance v2.12, Stack v1.7, Arquitectura v3.6, Política de Seguridad v1.2 e infraestructura de desarrollo (`docker-compose.yml`, `Dockerfile.dev`, `database/dev-init/01-roles.sh`, `.gitignore`) |
| **Auditoría previa** | [`auditoria-diseno-seguridad-2026-12-16-v2.md`](./auditoria-diseno-seguridad-2026-12-16-v2.md) |

## 1. Estado de hallazgos previos

| Estado | Hallazgos |
| :---- | :---- |
| Cerrado | N-01, N-02, N-03, N-05, N-06, N-07, N-08, N-09, N-10, N-11 |
| Parcial | **N-04** (lo anula el límite por identificador de la sección 9.1, ver N-A); **S-06** (enumeración por bloqueo y por registro, ver N-B) |
| Diferido | S-25, al plan de pruebas |

## 2. Hallazgos nuevos o reabiertos

| ID | Severidad | Hallazgo | Corrección propuesta | Documento |
| :---- | :---- | :---- | :---- | :---- |
| N-A | Media | El límite de 10 intentos por minuto por identificador permite dejar sin login al `ADMIN` o a cualquier estudiante. | Particionar por (identificador, IP), contar solo fallos y eximir peticiones con cookie de dispositivo válida para esa cuenta. | Política (9.1, PS-07, PS-33) |
| N-B | Media | Enumeración de cuentas: solo las cuentas existentes se bloquean; el registro responde distinto si el correo, teléfono o usuario ya existen; reenvío, corrección y verificación de OTP no tienen respuesta uniforme. | Contar fallos por identificador exista o no, bloqueo indistinguible con Argon2id ficticio, registro con respuesta única ("si los datos son válidos, te enviamos un código") e informar el conflicto por correo; uniformidad en los demás flujos. | Política (PS-08, PS-13), Arquitectura |
| N-C | Media | El bloqueo de cuenta de PS-07 sirve para negar el acceso a cualquier estudiante. | Extender a todas las cuentas la regla del `ADMIN`: los fallos sin cookie de dispositivo de esa cuenta cuentan por (IP, cuenta). | Política (PS-07) |
| N-D | Media | 30 registros por hora por IP permiten agotar la cuota de correo P1 desde una IP; y un abusador en el Wi-Fi del campus agota el cupo para todos. | Techo global diario para correos de flujos anónimos y reserva para login y recuperación. | Política (9.1, PS-33, PS-34) |
| N-E | Media | Cambiar el correo y configurar o activar TOTP no exigen reautenticación: una sesión robada puede tomar la cuenta. | Exigir la contraseña actual, rechazar `configurar` con TOTP activo y avisar al correo anterior. | Arquitectura, Política |
| N-F | Baja | "Recordar este dispositivo" viene marcado por defecto, en contra de la advertencia de PS-42. | Desmarcado por defecto, o 30 días si no se marca. | Política, Arquitectura |
| N-G | Baja | Los avisos al `ADMIN` dependen de logs no consultables por la aplicación. | Contadores y eventos en base de datos. | Arquitectura |
| N-H | Baja | El `ADMIN` puede quedar con 8 caracteres tras el primer cambio de contraseña. | Mínimo de 16 para el `ADMIN` en todo cambio o restablecimiento. | Política |
| H-9 | Baja | Huecos menores: atomicidad de todos los códigos de un solo uso; atributos de la cookie de sesión parcial; `auth/login` no recibe el código de arranque; actor de los comandos CLI; motivo y reautenticación del `ADMIN` en reinicios; respaldo del certificado de Data Protection; `--include-transitive`; Mailpit sin STARTTLS solo en desarrollo; `AUTH__COOKIE_SECURE` obligatorio en producción; `.gitignore` sin `*.pfx`, `*.pem`, `*.key`; privilegios de `harrys_app` sobre tablas inmutables; credencial de `harrys_owner` en el `api` de desarrollo. | Notas en política, arquitectura e infraestructura. | Varios |

## 3. Contradicciones con el alcance

Ninguna. Aclarar en `RN-01` que el reinicio de TOTP también genera alerta.

## 4. Veredicto

Sin hallazgos altos. N-04 y S-06 quedan parciales y hay cinco hallazgos medios (N-A a N-E) que deben cerrarse antes de implementar login, registro y cambios de cuenta.
