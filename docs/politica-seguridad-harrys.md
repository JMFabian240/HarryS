# Política de Seguridad — Harry'S (PWA)

| Campo | Detalle |
| ----- | ----- |
| **Proyecto** | Harry'S — Tienda Estudiantil Universitaria (Web App + PWA) |
| **Versión** | 1.2 (ver historial en la sección 12) |
| **Fecha** | 16 de diciembre de 2026 |
| **Alineada con** | Alcance v2.12 ([`alcance-harrys.md`](./alcance-harrys.md)), Stack v1.7 ([`stack-tecnologico-harrys.md`](./stack-tecnologico-harrys.md)), Arquitectura v3.6 ([`arquitectura-harrys.md`](./arquitectura-harrys.md)) |
| **Origen** | [Auditoría de seguridad del diseño 2026-12-16](./reportes/seguridad/auditoria-diseno-seguridad-2026-12-16.md) y re-auditorías [v2](./reportes/seguridad/auditoria-diseno-seguridad-2026-12-16-v2.md) y [v3](./reportes/seguridad/auditoria-diseno-seguridad-2026-12-16-v3.md) |

## 1. Propósito y Alcance

Esta política fija los **valores y reglas concretas** de seguridad de Harry'S. La arquitectura define los mecanismos (qué componente protege qué); esta política define sus parámetros. Si un valor aparece en ambos documentos, manda esta política.

* Cada control tiene un identificador `PS-xx`, la forma de verificarlo y el hallazgo de la auditoría que lo origina (`S-xx`).
* El plan de pruebas debe incluir al menos una prueba por cada control con verificación automatizable.
* Ningún control puede contradecir el alcance. En particular, se respetan la contraseña mínima de 8 caracteres (`RN-02`) y la exclusión de un segundo factor en cada inicio de sesión desde un dispositivo ya verificado y por SMS o WhatsApp (sección 4.3 del alcance).

## 2. Autenticación y Sesiones

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-01 | Cookie de sesión `__Host-harrys_session` con `HttpOnly`, `Secure`, `SameSite=Lax` y `Path=/`, sin atributo `Domain`. En `Production` la aplicación no arranca si `AUTH__COOKIE_SECURE` es falso. | Prueba de integración sobre las cabeceras `Set-Cookie` del login. | S-05, S-09 |
| PS-02 | Se emite un identificador de sesión nuevo en cada inicio de sesión y al cambiar de contraseña; el anterior queda inválido. | Prueba de integración: la cookie previa al login es rechazada después. | S-05 |
| PS-03 | Expiración de sesión de `CLIENTE`: 7 días de inactividad y 30 días absolutos. Expiración de `ADMIN`: 30 min de inactividad y 12 h absolutas. | Prueba con reloj falso (`TimeProvider`). | S-05 |
| PS-04 | Máximo 5 sesiones activas por `CLIENTE` y 2 por `ADMIN`; al exceder, se revoca la más antigua. Cerrar sesión revoca la sesión en `sesion_usuario`. | Prueba de integración. | S-05 |
| PS-05 | Argon2id con memoria de 19 MiB (`m = 19456`), 2 iteraciones (`t = 2`) y paralelismo 1 (`p = 1`). Si los parámetros cambian, el *hash* se recalcula en el siguiente login exitoso. | Prueba unitaria de los parámetros del *hasher*. | S-05 |
| PS-06 | Contraseña: mínimo 8 caracteres (`RN-02`), máximo 128, sin reglas de composición; se rechaza si está en la lista local de las 10 000 contraseñas más comunes o si es igual al usuario o al correo. | Pruebas unitarias del validador. | S-04 |
| PS-07 | Bloqueo por intentos fallidos, igual para todas las cuentas. Los fallos que llegan con la cookie de dispositivo verificado de esa cuenta cuentan por cuenta (5 en 15 min bloquean la cuenta 15 min). Los que llegan sin ella cuentan por par (IP, identificador normalizado), exista o no la cuenta (5 en 15 min bloquean esa IP para ese identificador durante 15 min). Así un tercero no puede dejar fuera a ningún usuario ni averiguar qué cuentas existen. Los bloqueos del `ADMIN` generan un aviso *in-app* que ve al entrar. | Pruebas de integración, incluido un ataque desde otra IP que no debe bloquear al titular. | S-03, N-04, N-A, N-C |
| PS-08 | El mensaje de login fallido es genérico. `CUENTA_NO_VERIFICADA` solo se devuelve después de validar la contraseña correcta. Si la cuenta no existe, se calcula Argon2id contra un *hash* ficticio para que el tiempo de respuesta no revele su existencia. Un identificador bloqueado responde con el mismo mensaje genérico y el mismo tiempo (siempre se calcula Argon2id). | Prueba de integración y medición de tiempos. | S-06 |

## 3. Registro, OTP y Recuperación de Contraseña

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-09 | OTP de registro de 6 dígitos generado con `RandomNumberGenerator`, guardado como *hash*, con expiración de 15 min. | Prueba unitaria. | S-02 |
| PS-10 | Tras 5 intentos fallidos, el OTP queda invalidado y el usuario debe pedir uno nuevo. | Prueba de integración. | S-02 |
| PS-11 | Reenvío de OTP con espera de 60 s y tope de 5 envíos por cuenta al día (contando correcciones de correo). | Prueba de integración. | S-02, S-21 |
| PS-12 | *Token* de recuperación de 256 bits (32 bytes de `RandomNumberGenerator`, codificado en Base64URL), guardado como *hash* SHA-256, de un solo uso, con expiración de 30 min. Emitir uno nuevo invalida los anteriores; usarlo revoca todas las sesiones de la cuenta. | Pruebas unitarias y de integración. | S-02 |
| PS-13 | Contrato observable anti-enumeración: (a) `POST auth/registro/` conserva `400 DOMINIO_CORREO_INVALIDO` y los demás errores públicos de forma/DNS-MX, además de `409 USUARIO_NO_DISPONIBLE`; superadas esas validaciones, responde `202` con el mismo cuerpo genérico ("si los datos son válidos, te enviamos un código") y tiempo equivalente. Si el correo ya existe, no crea otra cuenta ni OTP y encola el aviso al titular; si solo el teléfono ya existe, falla internamente sin encolar OTP ni aviso, con la misma respuesta y temporización. (b) Reenvío y corrección de OTP responden normalmente `200` con un mismo cuerpo genérico y tiempo equivalente exista o no cuenta/registro pendiente; la corrección conserva `400` para validación pública del nuevo correo. En `POST auth/verificar-otp/`, todos los casos no exitosos dentro del cupo de intentos (correo sin registro pendiente, cuenta ya verificada, código inválido o expirado) responden de forma indistinguible con el mismo `400` genérico y tiempo equivalente, sin obligar a ocultar una verificación exitosa con código válido y vigente, la cual responde `200` confirmando la activación de la cuenta (`correo_verificado: true`) sin iniciar sesión ni marcar el dispositivo como verificado. (c) Los límites públicos de PS-33, PS-34 y la sección 9.1 siempre prevalecen y devuelven `429` con `Retry-After`: cuarto registro por el mismo correo o teléfono en una hora, nueva solicitud dentro del *cooldown* de 60 s, sexto envío diario, solicitudes posteriores a los 5 fallos que agotaron el OTP, cuarto intento de recuperación por correo en una hora, topes por IP y techo global anónimo. Sus particiones se calculan con los identificadores normalizados de la petición y contadores reales o sombra, independientemente de que exista una cuenta, para producir el mismo estado, cuerpo y tiempo ante entradas equivalentes. Una supresión sensible interna —duplicado secreto, credenciales incorrectas, registro inexistente, cuota interna o mensaje no encolado— nunca cambia la conducta externa que corresponda al mismo límite público. (d) Los primeros 5 códigos OTP incorrectos en `POST auth/verificar-otp/` mantienen la respuesta uniforme `400` genérica con tiempo equivalente, avanzan el contador compartido de PS-10 y el quinto intento fallido invalida el OTP; después, el límite público agotado responde `429` con `Retry-After` de forma indistinguible para desafíos reales o sombra. Solo una prueba correcta y vigente activa la cuenta o corrige el correo; los fallos no cambian cuenta, sesiones, dispositivos ni perfil, aunque sí preservan los contadores OTP, de cuota y abuso. Verificar el OTP no crea sesión ni dispositivo verificado. (e) La recuperación de contraseña responde `200` con cuerpo genérico y tiempo equivalente exista o no la cuenta y solo encola el enlace/código si el correo existe; al exceder sus límites públicos responde el mismo `429` con `Retry-After`. Los correos se encolan durablemente y nunca se envían dentro de la petición. | Pruebas de integración que comparan estado, cuerpo y tiempos para cuentas reales y sombra; verifican `400`/`409` públicos, `202`/`200` genéricos, `200` en verificación exitosa con código válido y `400` genérico indistinguible en los primeros 5 fallos OTP, todos los `429`, aviso por correo duplicado, fallo genérico por teléfono, recuperación, ausencia de mutación sensible, contadores compartidos y login posterior con segundo factor. | S-06, N-B |
| PS-14 | La contraseña del `ADMIN` exige al menos 16 caracteres en `ADMIN_SEED__PASSWORD` y en todo cambio o restablecimiento posterior (los clientes mantienen el mínimo de 8 de `RN-02`). La cuenta sembrada queda con `debe_cambiar_password = true` y el *secret* se retira del despliegue tras el primer arranque. | Prueba de arranque con semilla débil (debe fallar) y cambio a una contraseña corta (debe fallar). | S-07, N-H |

## 3.1 Verificación en Dos Pasos por Dispositivo

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-38 | TOTP según RFC 6238: 6 dígitos, paso de 30 s, SHA-1 (compatibilidad con apps autenticadoras), tolerancia de ±1 paso; un código ya usado se rechaza mediante una actualización atómica (`UPDATE ... WHERE totp_ultimo_paso < @paso`), que también impide usar el mismo código en dos peticiones simultáneas. Una cuenta con TOTP activo solo acepta TOTP o código de recuperación, nunca código por correo. El secreto de 160 bits se genera con `RandomNumberGenerator` y se guarda cifrado con Data Protection. | Pruebas unitarias con reloj falso y prueba de concurrencia. | `RN-01`, N-07 |
| PS-39 | El `ADMIN` no puede operar sin TOTP activo y no puede desactivarlo. Mientras no tenga TOTP activo, su inicio de sesión exige además un **código de arranque** de un solo uso emitido en el servidor con `admin-bootstrap` (12 caracteres de un alfabeto sin ambigüedades, guardado como *hash*, expiración de 15 min); con esa sesión solo puede configurar y activar TOTP. Activar el TOTP del `ADMIN` genera un aviso *in-app* y una alerta por correo. | Prueba de integración: el login del `ADMIN` sin TOTP y sin código de arranque falla. | `RN-01`, N-01 |
| PS-40 | Al activar TOTP se entregan 10 códigos de recuperación de un solo uso (10 caracteres alfanuméricos), mostrados una vez y guardados como *hash* Argon2id. Usar uno lo invalida. | Pruebas de integración. | `RN-01` |
| PS-41 | Código de dispositivo por correo (clientes sin TOTP): 6 dígitos, *hash*, expiración de 10 min, prioridad P1; 5 intentos fallidos invalidan el desafío y el inicio de sesión debe repetirse. | Prueba de integración. | `RN-01`, `RN-27` |
| PS-42 | Cookie de dispositivo `__Host-harrys_device` con `HttpOnly`, `Secure`, `SameSite=Lax`, `Path=/` y sin `Domain`; *token* de 256 bits guardado como *hash* SHA-256 y válido solo para el `usuario_id` con el que se creó. Validez: 180 días para `CLIENTE` y 30 días para `ADMIN`, renovada con el uso hasta un máximo absoluto de 365 días. La opción "recordar este dispositivo" viene marcada por defecto, porque `RN-01` define el dispositivo verificado como comportamiento normal, y muestra junto a la casilla la advertencia de desmarcarla en equipos públicos; sin marcarla, el dispositivo no queda verificado (riesgo residual aceptado, N-F). | Prueba de integración sobre `Set-Cookie`. | `RN-01` |
| PS-43 | Cambiar o restablecer la contraseña, desactivar TOTP, la baja ARCO, el reinicio de TOTP y la revocación manual revocan (`revocado_en`) los dispositivos verificados afectados (la baja ARCO además los purga, PS-28); el siguiente inicio de sesión vuelve a pedir el segundo factor. | Prueba de integración. | `RN-01` |
| PS-44 | Sesión parcial del segundo factor: guardada en el servidor, ligada a la cuenta y a la cookie `__Host-harrys_2fa` (`HttpOnly`, `Secure`, `SameSite=Strict`, `Path=/`), de un solo uso y con expiración de 10 min. Admite 5 códigos fallidos (TOTP, correo, recuperación o arranque) entre todas las sesiones parciales de la cuenta; después se invalida y el fallo cuenta para el bloqueo de PS-07. El contador se reinicia al completar el segundo factor o a las 24 h. Al completar el segundo factor se emite un identificador de sesión nuevo (PS-02). Además: 60 intentos por minuto por IP y 5 desafíos de correo por cuenta al día (comparte el tope de PS-11). | Pruebas de integración. | `RN-01`, N-02 |
| PS-45 | Las llaves de Data Protection se guardan en el volumen `/app/keys` con permisos exclusivos del usuario del contenedor `api`, se cifran en disco con un certificado propio (`ProtectKeysWithCertificate`, montado como *secret*), se respaldan aparte de la base de datos con su propia clave de `age` y rotan cada 90 días (comportamiento por defecto). Su restauración forma parte de la prueba mensual de PS-29. El certificado se guarda fuera del servidor junto con la clave privada de `age`, porque sin él las llaves respaldadas no se pueden descifrar. | Revisión del despliegue y prueba de restauración. | `RN-01`, N-09 |
| PS-46 | Recuperación y restablecimientos manuales: el TOTP del `ADMIN` se reinicia exclusivamente con `admin-reset-totp` en el servidor, nunca por HTTP; el comando registra al usuario del sistema operativo, revoca sesiones y dispositivos, borra códigos de recuperación y obliga a un nuevo arranque. El TOTP de un cliente solo puede reiniciarlo el `ADMIN` después de verificar presencialmente la identidad, capturar un motivo obligatorio y confirmar con su propio TOTP; el restablecimiento manual de contraseña exige las mismas tres pruebas. Al completarse, ambas acciones del panel se registran en `registro_auditoria`; el reinicio TOTP revoca sesiones y dispositivos y borra códigos de recuperación, mientras que el restablecimiento de contraseña revoca sesiones y dispositivos y marca `debe_cambiar_password`. Si falla la identidad, el motivo, el TOTP del `ADMIN`, la autorización o la validación del objetivo, la operación se rechaza sin modificar contraseña, TOTP, códigos de recuperación, sesiones ni dispositivos y sin registrar un falso éxito; el intento fallido conserva su trazabilidad de seguridad sin datos personales según PS-47. Ni en éxito ni en rechazo se registra el código TOTP ingresado en `registro_auditoria`, `evento_seguridad` ni *logs*. | Pruebas de integración de éxito, revocaciones, auditoría sin registrar el código TOTP y cada error sin mutación; prueba que no existe ruta HTTP para reiniciar el TOTP del `ADMIN`. | N-05 |
| PS-47 | Eventos de seguridad registrados en `evento_seguridad` (fuente de contadores y avisos) y en los logs, sin datos personales: login fallido, fallo de segundo factor, dispositivo verificado o revocado, TOTP activado, desactivado o reiniciado, uso de código de recuperación o de arranque y bloqueo de cuenta. El usuario recibe aviso *in-app* por dispositivo nuevo y alerta por correo (P1) por cambios de TOTP y uso de códigos de recuperación; el `ADMIN` recibe aviso *in-app* ante 10 o más fallos de segundo factor de una cuenta en una hora. | Prueba que captura logs y avisos del flujo. | N-03 |
| PS-51 | Reautenticación en cambios sensibles: cambiar el correo y configurar o activar TOTP exigen la contraseña actual; configurar TOTP se rechaza si ya hay uno activo; un cambio de correo envía una alerta al correo anterior. | Pruebas de integración. | N-E |
| PS-52 | Todo código o *token* de un solo uso (OTP, recuperación, arranque, código de dispositivo por correo y códigos de recuperación de TOTP) se consume con una actualización atómica (`UPDATE ... WHERE usado_en IS NULL`), para que dos peticiones simultáneas no lo usen dos veces. | Prueba de concurrencia. | H-9 |

## 4. Autorización, CSRF y Validación de Entrada

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-15 | Todo método no seguro (`POST`, `PUT`, `PATCH`, `DELETE`) exige *token* antiforgery, incluidos login y registro. Ningún `GET` modifica estado. La API rechaza peticiones cuyo `Origin` no sea el propio dominio. | Prueba de integración sin *token* y con `Origin` ajeno. | S-09 |
| PS-16 | Los *endpoints* reciben DTOs de entrada explícitos; nunca se enlazan entidades. El servidor ignora o rechaza `usuario_id`, `rol`, precios, totales y puntos enviados por el cliente, y revalida `es_remate` contra la configuración de remate vigente. | Pruebas de integración con campos extra. | S-11 |
| PS-17 | La conversión entre centavos (`long`) y `decimal` en la frontera de la API usa contexto `checked` y rechaza desbordamientos, negativos donde no proceden y valores con más de dos decimales. | Prueba unitaria con valores límite. | S-11 |
| PS-18 | El ordenamiento y los filtros de reportes (Dapper) usan listas blancas; nunca se concatenan nombres de columna desde la petición. | Revisión de código y prueba con valores no permitidos. | S-15 |
| PS-19 | Los campos usados en cabeceras de correo (nombre, asunto, destinatario) rechazan `CR` y `LF`; las plantillas de correo son fijas y codifican HTML. | Prueba unitaria. | S-15 |
| PS-20 | Límites de longitud en todo texto libre (nombres de producto, avisos, motivos, nombres de usuario) definidos en los validadores. | Pruebas unitarias de validadores. | S-13 |
| PS-48 | Las redirecciones tras el login solo aceptan rutas relativas internas que empiezan con `/` y no con `//`; cualquier otro destino redirige al inicio. | Pruebas unitarias del enrutador. | N-10 |

## 5. Frontend, CSP y Caché de la PWA

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-21 | CSP de la PWA: `default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; font-src 'self'; connect-src 'self'; worker-src 'self'; manifest-src 'self'; object-src 'none'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'`, sin `unsafe-inline` ni `unsafe-eval`. | Prueba E2E que verifica la cabecera y la ausencia de violaciones en consola. | S-13 |
| PS-22 | Prohibido `v-html` (regla ESLint `vue/no-v-html` como error). | ESLint en CI. | S-13 |
| PS-23 | La caché privada del *service worker* se elimina al cerrar sesión, al expirar la sesión y al cambiar de cuenta; las respuestas autenticadas llevan `Cache-Control: private, no-store` (detalle en la arquitectura, S-08). | Prueba E2E: tras cerrar sesión, Cache Storage no contiene datos del usuario. | S-08 |

## 6. Imágenes de Productos

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-24 | Solo `ADMIN` puede subir imágenes. Nginx limita el cuerpo a 4 MB en la ruta de subida y a 1 MB en el resto de la API. | Prueba de integración y de configuración de Nginx. | S-14 |
| PS-25 | El archivo pesa como máximo 3 MB en la aplicación (Nginx admite 4 MB por el sobrecosto de la petición). Se verifica la firma del archivo (JPEG, PNG o WebP) antes de decodificar; ImageSharp limita la imagen a 4096 × 4096 píxeles y un solo cuadro; el nombre original se descarta y se guarda con UUID; el volumen se monta `noexec`. | Pruebas de integración con archivos malformados y sobredimensionados. | S-14 |

## 7. Datos Personales, Logs, Baja ARCO y Respaldos

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-26 | Los logs registran solo identificadores internos. Correos y teléfonos se enmascaran; nunca se registran contraseñas, OTP, *tokens*, cookies, `Idempotency-Key` ni cuerpos de petición. Los errores SMTP se registran sin destinatario. | Prueba que captura logs de un flujo de registro y busca datos sensibles. | S-16 |
| PS-27 | Retención de logs de 30 días (rotación de Docker `10m` × 5 más depuración del destino). | Revisión de configuración. | S-16 |
| PS-28 | Al aprobar una baja ARCO: se anonimizan sin PII los registros de `usuario` y `cliente` (conservando el identificador interno y nombre de usuario anonimizado `baja-<id>` para integridad contable); se eliminan físicamente `cuenta_acceso` (junto con correo, teléfono y *hash* de contraseña), `credencial_totp`, `codigo_recuperacion_totp`, `sesion_2fa`, `sesion_usuario`, `dispositivo_verificado` (incluidos los ya revocados) y `codigo_verificacion`, y se depuran el contenido y destinatario de sus correos en `email_outbox`. `evento_seguridad` conserva únicamente historial sin PII (`0..1`) y `registro_auditoria` ya guarda solo identificadores internos sin modificarse. | Prueba de integración que verifica cada tabla tras la baja. | S-17 |
| PS-29 | Respaldos con `pg_dump --format=custom` cifrados con `age` usando una clave pública; la clave privada se guarda fuera del servidor. Retención de 30 días, permisos `600` y prueba de restauración mensual. Al restaurar un respaldo anterior a una baja ARCO, la baja se vuelve a aplicar antes de reanudar la operación (`RN-01`). | Procedimiento documentado y registro de la prueba mensual. | S-17, S-18 |
| PS-49 | El cuerpo de los correos con códigos o enlaces de un solo uso (P1) se borra de `email_outbox` en cuanto el proveedor confirma el envío o el correo pasa a `EXPIRADO` o `FALLIDO`. | Prueba de integración. | N-08 |

## 8. Secretos, Proveedores de Correo y Cadena de Suministro

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-30 | Los secretos de producción se montan como *secrets* de Docker en `/run/secrets/` con permisos de solo lectura; el archivo `.env` del servidor tiene permisos `600`. Se rotan de inmediato ante sospecha de filtración y al menos una vez al año. | Revisión del despliegue. | S-19 |
| PS-31 | El envío SMTP exige STARTTLS (`SecureSocketOptions.StartTls`, nunca negociación oportunista) con validación de certificado. Mailtrap se usa en su producto de envío real, no en su *sandbox* de pruebas. Única excepción: en `Development`, el proveedor local Mailpit sin STARTTLS; la aplicación no arranca en `Production` si algún proveedor tiene `USE_STARTTLS=false`. | Prueba de configuración del adaptador y revisión de la cuenta. | S-20 |
| PS-32 | Los enlaces de recuperación contienen solo el *token*, nunca datos personales. | Prueba unitaria de la plantilla. | S-20 |
| PS-50 | CI analiza las imágenes Docker con `Trivy` y falla ante vulnerabilidades altas o críticas con corrección disponible; las dependencias se auditan con `dotnet list package --vulnerable --include-transitive` y `npm audit`. | CI. | N-10 |

## 9. Límites, Abuso y Disponibilidad

| ID | Control | Verificación | Origen |
| :---- | :---- | :---- | :---- |
| PS-33 | ASP.NET Core `RateLimiter` aplica los límites de la sección 9.1, particionados por cuenta (o por identificador, correo o teléfono en rutas sin sesión) como control principal y por IP real solo como tope contra abuso. Al exceder: `429` con `Retry-After`. | Pruebas de integración por grupo de endpoints, incluida una prueba con muchas cuentas desde la misma IP. | S-21 |
| PS-34 | Techo diario de correos de flujos anónimos (OTP de registro, reenvíos y correcciones): 40 % de la capacidad diaria de la cadena. Al alcanzarlo, esos flujos responden `429` hasta el reinicio de cuota y el resto de la capacidad queda para códigos de dispositivo, recuperación, alertas y P2. El panel del `ADMIN` muestra un aviso *in-app* al llegar al techo y cuando la cadena alcanza el 80 % de su capacidad diaria. | Prueba de integración de los contadores. | S-21, N-D |
| PS-35 | Nginx: `server_tokens off`; zonas `limit_req` por IP para autenticación (120 por minuto, ráfaga 30), API general (50 por segundo, ráfaga 100) y subida de imágenes (2 por segundo); `limit_conn` de 100 por IP. Son topes contra inundaciones, altos a propósito porque muchos estudiantes comparten la IP pública del campus (sección 9.1); `client_header_timeout`, `client_body_timeout` y `send_timeout` de 10 s; `keepalive_timeout` de 15 s. | Prueba de configuración (`nginx -t`) y revisión. | S-22 |
| PS-36 | TLS 1.2 y 1.3 con la configuración *intermediate* de Mozilla, OCSP *stapling*, `Strict-Transport-Security: max-age=31536000; includeSubDomains` y `Permissions-Policy: camera=(), microphone=(), geolocation=()`. | Verificación externa del dominio al desplegar. | S-22 |
| PS-37 | Limitador de concurrencia de 1 petición simultánea por usuario en `POST orders/` y `POST canjes/`; `MaxPoolSize` de Npgsql en 50; `statement_timeout` de 10 s e `idle_in_transaction_session_timeout` de 30 s para `harrys_app`. | Prueba de concurrencia. | S-24 |

### 9.1 Límites por Grupo de Endpoints

**Criterio:** muchos estudiantes salen a internet con la misma IP pública del Wi-Fi del campus (NAT). Por eso el control principal se aplica **por cuenta** o, en rutas sin sesión, por claves derivadas de los identificadores, correos, teléfonos o desafíos normalizados de la petición; se mantienen contadores sombra aunque no exista cuenta o registro. El límite **por IP** queda alto, solo como freno contra ataques masivos. Todos los valores son configurables; al exceder cualquiera, la respuesta es `429` con `Retry-After`, con cuerpo y tiempo equivalentes para claves reales y sombra.

| Grupo | Endpoints | Límite principal (por cuenta o identificador) | Tope por IP (anti-abuso) |
| :---- | :---- | :---- | :---- |
| Inicio de sesión | `POST auth/login/` | Solo cuentan fallos: 5 en 15 min por par (IP, identificador) sin cookie de dispositivo de esa cuenta, o por cuenta con ella (PS-07) | 60 por minuto |
| Segundo factor | `POST auth/segundo-factor/` | 5 fallos por cuenta (PS-44) | 60 por minuto |
| Registro | `POST auth/registro/` | 3 por hora por correo normalizado y 3 por hora por teléfono normalizado, existan o no; techo diario de correos de flujos anónimos (PS-34) | 60 por hora |
| Verificación de OTP | `POST auth/verificar-otp/` | 5 fallos por código/desafío real o sombra (PS-10); las solicitudes posteriores responden `429` | 60 por minuto |
| Reenvío y corrección de OTP | `POST auth/registro/reenviar-otp/`, `POST auth/registro/corregir-correo/` | 60 s entre solicitudes y 5 envíos por registro reclamado o clave sombra al día (PS-11); el *cooldown* y el sexto intento responden `429` | 60 por hora |
| Recuperación de contraseña | `POST auth/recuperar-password/`, `POST auth/restablecer-password/` | 3 solicitudes por hora por correo normalizado, exista o no la cuenta; *token* de 256 bits y de un solo uso (PS-12) | 30 por hora |
| Lectura pública | Catálogo, remate, horarios, estado de la tienda (`GET`) | Sin límite por cuenta (respuestas cacheables) | 300 por minuto |
| Lectura del cliente | Perfil, órdenes activas, historial, puntos, canjes, avisos, dispositivos (`GET`) | 120 por minuto por cuenta | — |
| Operaciones del cliente | `POST orders/`, `POST canjes/`, cancelaciones | 1 simultánea (PS-37) y 20 por minuto por cuenta | — |
| Cambios de cuenta | Contraseña, correo, TOTP, dispositivos, solicitud ARCO | 10 por hora por cuenta | — |
| Administración | `admin/*` | 600 por minuto por cuenta (venta directa y cobros rápidos en mostrador) | — |
| Subida de imágenes | `PUT admin/inventario/productos/{id}/imagen/` | 30 por minuto por cuenta | Nginx, PS-35 |

Nginx (PS-35) actúa antes que la API con topes por IP aún más amplios, para cortar inundaciones sin tocar el uso normal del campus. El techo diario de PS-34 protege la cuota de correo aunque muchos registros lleguen desde la misma IP, sin bloquear al resto del campus.

## 10. Relación con el Plan de Pruebas

* El plan de pruebas traza cada control `PS-xx` con verificación automatizable a una o más pruebas.
* El hallazgo S-25 (bordes horarios de ventanas, gracia y expiración) se cubre en el plan de pruebas con reloj falso, no en esta política.
* Los hallazgos de arquitectura (S-01, S-08, S-10, S-12, S-19, S-23, S-26, y N-01, N-05 y N-11 de la re-auditoría) se verifican contra la sección de seguridad de la arquitectura.

## 11. Mantenimiento

Esta política se versiona igual que el resto de los documentos rectores. Cambiar un valor exige actualizar la versión, revisar que no contradiga el alcance ni la arquitectura y ajustar las pruebas afectadas.

## 12. Historial de Cambios

* **1.2:** cierra los hallazgos N-01 a N-11 de la re-auditoría (código de arranque del `ADMIN`, sesión parcial, eventos de seguridad, bloqueo del `ADMIN`, reinicio de TOTP, cookie de dispositivo, reuso de TOTP, depuración de correos con códigos, llaves de Data Protection, redirecciones y escaneo de imágenes) y completa S-06 con tiempos uniformes. Cierra la re-auditoría v3: bloqueo por (IP, identificador) para todas las cuentas (N-A, N-C), respuestas uniformes de registro y OTP (N-B), techo de correos anónimos (N-D), reautenticación en cambios sensibles (PS-51, N-E), riesgo aceptado de "recordar dispositivo" (N-F), `evento_seguridad` (N-G), 16 caracteres para el `ADMIN` (N-H) y consumo atómico de códigos (PS-52). Agrega la sección 9.1 con límites por grupo de endpoints: control principal por cuenta y topes por IP altos por la IP compartida del campus. La sincronización contractual del mismo corte documental precisa PS-13 (estados, cuerpo, tiempos, *cooldown*, no mutación y activación sin sesión) y PS-46 (pruebas administrativas, revocaciones, auditoría, errores sin mutación y recuperación del `ADMIN` solo en servidor), sin cambiar sus valores numéricos ni crear una política de producto nueva.
* **1.1:** verificación en dos pasos por dispositivo (sección 3.1).
* **1.0:** versión inicial a partir de la auditoría de seguridad del diseño.
