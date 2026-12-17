# Auditoría de Seguridad del Diseño — Harry´S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 2026-12-16 |
| **Tipo** | Revisión de seguridad a nivel de diseño (modelo de amenazas), sin código fuente |
| **Artefactos auditados** | [`alcance-harrys.md`](../../alcance-harrys.md) v2.9, [`stack-tecnologico-harrys.md`](../../stack-tecnologico-harrys.md) v1.4, [`arquitectura-harrys.md`](../../arquitectura-harrys.md) v3.3 |
| **Auditoría previa** | Ninguna de seguridad |
| **Método** | Guía de la *skill* `security-audit` en modo guía (sin flujo completo de seis fases, porque no existe código). Fronteras de confianza: visitante, `CLIENTE`, `ADMIN` único, API, PostgreSQL, Nginx, caché de la PWA, cadena SMTP, subida de imágenes y despliegue Docker. Los hallazgos de severidad alta se verificaron contra el texto. |

## Resumen

El diseño cubre bien la base: sesiones en cookies `HttpOnly` con CSRF, Argon2id, RBAC con anti-IDOR, bloqueo pesimista, roles SQL separados, saneamiento de imágenes y cabeceras de seguridad nombradas. Se registran 26 hallazgos: 3 de severidad alta, 19 de severidad media y 4 de severidad baja. La mayoría son controles que el diseño no especifica y que deben fijarse en una política de seguridad antes de implementar.

## Hallazgos

### Severidad alta

| ID | Hallazgo | Evidencia | Control recomendado |
| -- | -------- | --------- | ------------------- |
| S-01 | No se define en qué proxy confía la API para `X-Forwarded-For`. Un cliente puede falsificar su IP y evadir el *rate limiting* por IP de login, OTP y recuperación. | No documentado (Nginx reenvía la cabecera). | Nginx sobrescribe `X-Forwarded-For` con `$remote_addr`; ASP.NET `ForwardedHeaders` acepta solo la IP del contenedor `nginx`. |
| S-02 | No se define qué ocurre al agotar los 5 intentos de OTP ni un tope de reenvíos por cuenta; un código nuevo reinicia los intentos. El token de recuperación no tiene entropía mínima documentada. | `arquitectura-harrys.md:474-475` | Invalidar el OTP tras 5 fallos, tope diario de reenvíos por correo, límite por cuenta además del de IP, token de recuperación de al menos 128 bits (CSPRNG) guardado como *hash*. |
| S-08 | El *service worker* guarda en caché respuestas autenticadas (`orders/activas/`, `canjes/activo/`) y no define qué pasa al cerrar sesión; en un dispositivo compartido otro usuario puede leerlas. `historial`, `resumen-puntos` y `perfil` no están excluidos explícitamente. | `arquitectura-harrys.md:368` | Purgar la caché de datos del usuario al cerrar sesión, al expirar la sesión y al cambiar de cuenta; excluir `historial`, `resumen-puntos`, `perfil` y `admin/*`; respetar `Cache-Control: private, no-store`. |

### Severidad media

| ID | Hallazgo | Control recomendado |
| -- | -------- | ------------------- |
| S-03 | Sin bloqueo temporal por cuenta tras intentos fallidos de login, ni protección reforzada de la cuenta `ADMIN` (`alcance-harrys.md:240`, `arquitectura-harrys.md:477`). | Bloqueo progresivo por identificador y alerta al administrador; TOTP opcional solo para `ADMIN`. |
| S-04 | Contraseña mínima de 8 caracteres sin lista de contraseñas comunes (`arquitectura-harrys.md:473`). | Mínimo 10–12 caracteres, lista local de contraseñas comunes y rechazo de contraseñas iguales al usuario o correo. |
| S-05 | Parámetros de Argon2id, expiración de sesión y rotación del identificador de sesión al iniciar sesión no definidos (`stack-tecnologico-harrys.md:49`). | Argon2id con m ≥ 19 MiB, t ≥ 2, p = 1; sesión nueva en cada login; expiración absoluta y por inactividad, más estricta para `ADMIN`. |
| S-06 | Enumeración de cuentas en registro, login (`CUENTA_NO_VERIFICADA`), corrección de correo y reenvío de OTP (`arquitectura-harrys.md:425-430`). | Respuestas y tiempos uniformes; devolver `CUENTA_NO_VERIFICADA` solo tras contraseña correcta. |
| S-07 | No se exige cambio de contraseña en el primer login del administrador sembrado ni fortaleza del secreto de semilla. | Semilla con contraseña de 16+ caracteres, `debe_cambiar_password = true` y retiro del secreto tras el primer arranque. |
| S-09 | No se precisa la protección CSRF de login y registro ni la regla de que los `GET` no tengan efectos. | Token en todo método no seguro, `GET` idempotentes, cookie con prefijo `__Host-` y verificación de `Origin`. |
| S-11 | Faltan reglas explícitas contra asignación masiva: el servidor no debe confiar en `es_remate`, precios, totales, `usuario_id` ni `rol` enviados por el cliente. | DTOs de entrada explícitos, revalidación de `es_remate` contra la configuración de remate y aritmética de centavos con verificación de desbordamiento. |
| S-12 | `Idempotency-Key` sin ámbito por usuario y endpoint, sin *hash* del cuerpo ni caducidad (`arquitectura-harrys.md:395`). | Unicidad por usuario, endpoint y clave; *hash* del cuerpo; caducidad de 24 h. |
| S-13 | CSP mencionada sin directivas y sin prohibición de `v-html`; riesgo de XSS almacenado en el panel del administrador (`arquitectura-harrys.md:478`). | CSP estricta sin `unsafe-inline`, regla ESLint contra `v-html` y límites de longitud en texto libre. |
| S-14 | Subida de imágenes sin límite en Nginx, verificación de firma antes de decodificar ni límites de memoria de ImageSharp (`arquitectura-harrys.md:308`). | Endpoint solo `ADMIN`, `client_max_body_size`, límites de ImageSharp y volumen montado `noexec`. |
| S-16 | Logs sin prohibición de registrar datos personales, OTP o *tokens*, y fuera del alcance de la baja ARCO (`arquitectura-harrys.md:507`). | Lista blanca de campos, enmascarado de correo y teléfono, nunca registrar OTP, *tokens* ni cookies; retención de 30 días. |
| S-17 | La baja ARCO no detalla qué se anonimiza en `email_outbox`, sesiones, bitácora inmutable y respaldos (`alcance-harrys.md:68`). | Lista de campos a anonimizar por tabla, bitácora solo con identificadores seudónimos y retención acotada de respaldos. |
| S-18 | Respaldos cifrados sin algoritmo, custodia de la clave ni retención definidos (`arquitectura-harrys.md:502`). | `pg_dump` cifrado con clave pública (la privada fuera del servidor), retención definida y permisos restringidos. |
| S-19 | Secretos de base de datos y de 5 proveedores SMTP en variables de entorno, visibles con `docker inspect`. | Docker *secrets* o archivos montados de solo lectura; credenciales de `harrys_owner` solo en el proceso de migración; procedimiento de rotación. |
| S-20 | Cada proveedor de la cadena SMTP recibe OTP y enlaces de recuperación. Debe confirmarse que Mailtrap se usa en su modo de envío real y no en su *sandbox* de pruebas. | Confirmar el modo de envío de cada proveedor y exigir STARTTLS obligatorio con verificación de certificado. |
| S-21 | Un atacante puede agotar la cuota de correo con registros falsos; la reserva P1 no lo impide porque el abuso es de prioridad P1. | Tope global y por IP de solicitudes P1, alerta al 80 % de la cuota y, opcionalmente, CAPTCHA autoalojado en registro y recuperación. |
| S-22 | Configuración de Nginx incompleta: sin zonas de límite para endpoints costosos, `limit_conn`, tiempos de espera, `server_tokens off`, `Permissions-Policy` ni parámetros de HSTS. | Plantilla `nginx.conf` con esas directivas y verificación automática. |
| S-23 | Docker sin `read_only`, `cap_drop: ALL` ni `no-new-privileges`; no se prohíbe publicar puertos de `postgres` en producción; Docker publica puertos saltándose UFW. | `docker-compose.prod.yml` sin `ports:` en `postgres` y `api`, endurecimiento de capacidades y puertos de desarrollo solo en `127.0.0.1`. |
| S-26 | Sin política de autorización por defecto: un endpoint nuevo puede quedar sin `[Authorize]`. | `FallbackPolicy` autenticada, política `AdminOnly` por grupo de rutas y prueba que recorra todos los endpoints. |

### Severidad baja

| ID | Hallazgo | Control recomendado |
| -- | -------- | ------------------- |
| S-10 | La jerarquía de bloqueos inicia en `usuario` para toda transacción crítica (`arquitectura-harrys.md:292`), lo que serializa canjes del mismo cliente; falta declarar explícitamente las operaciones de puntos, *strikes* y fiado como transacciones críticas y respaldar el invariante del saldo. | Declarar esas operaciones como críticas, restricción `CHECK` o libro mayor como fuente única, y pruebas de concurrencia. |
| S-15 | Falta prohibir ordenamiento o columnas dinámicas concatenadas en reportes Dapper y sanear cabeceras de correo contra CR/LF. | Lista blanca de ordenamiento y rechazo de CR/LF en campos de cabecera. |
| S-24 | Reintentos en bucle tras `409 OCUPADO_REINTENTAR` pueden saturar el *pool* de conexiones. | Límite de concurrencia por usuario, tamaño de *pool* y `statement_timeout`. |
| S-25 | Faltan pruebas de bordes horarios (cierre exacto, expiración y gracia). | Pruebas con reloj falso en los bordes. |

## Controles verificados como cubiertos

* Cookies `HttpOnly`, `Secure` en producción y `SameSite=Lax`; sin JWT en almacenamiento local ni CORS.
* CSRF con `IAntiforgery` y cabecera `X-CSRF-TOKEN`.
* Sesiones en PostgreSQL revocadas al restablecer o cambiar contraseña y al dar de baja por ARCO.
* Argon2id; OTP de 6 dígitos con 15 min, 5 intentos y espera de 60 s; recuperación de un solo uso con respuesta genérica.
* Anti-IDOR por `UsuarioId` con `404`; RBAC de dos roles; `ADMIN` único garantizado por índice.
* Bloqueo pesimista con jerarquía global; `Idempotency-Key` en órdenes y cobros; 1 canje activo por índice único parcial.
* Precios, COGS y puntos congelados en servidor; el cliente solo envía identificadores y cantidades.
* Roles SQL `harrys_owner`/`harrys_app`; bitácora y movimientos de inventario sin `UPDATE`/`DELETE` para la aplicación.
* Imágenes re-codificadas a WebP, sin EXIF, con nombre UUID y límites de tamaño; `/media` con `nosniff`.
* Consultas parametrizadas en EF Core y Dapper.
* *Rate limiting* en Nginx y ASP.NET Core; reserva P1 y expiración de OTP no enviados.
* TLS 1.2/1.3; contenedor `api` sin root; red aislada; Mailpit solo en desarrollo; `.env` fuera del repositorio.
* Modo offline de solo lectura sin cola de compras.

## Recomendaciones

1. Cerrar S-01, S-02 y S-08 en la arquitectura antes de implementar.
2. Crear una política de seguridad (`docs/politica-seguridad.md`) que fije los controles de severidad media y baja como requisitos verificables.
3. Derivar de esa política los requisitos no funcionales de seguridad y las pruebas del plan de pruebas.
