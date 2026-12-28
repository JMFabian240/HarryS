# Informe de Revisión Adversarial e Impacto — PR #13 (`feat/e1-f2-auth-infra`) — Post-Merge

## 1. Encabezado y Metadatos

| Campo | Valor |
| --- | --- |
| **Objetivo** | PR #13 (`feat/e1-f2-auth-infra` → `main`, estado `MERGED`) — Entrega 1, Tarea T4 (`Auth infra`, `CSRF`, `RBAC`, `Rate Limiting`) |
| **Repositorio** | `JMFabian240/HarryS` |
| **Base (`main` previo)** | `1196025a54974c7f2be5b7d894f8ec88d938747e` |
| **Head PR** | `c8187d64488576a1fac5b9aa9123de89b03d2fa1` |
| **Merge Commit** | `0fa5919931281bf94705132be5bc6422c133bad5` (41 archivos, `+12947/-263`) |
| **Fecha** | `2026-12-28` |
| **Reporte complementario previo (inmutable)** | [reporte-impacto-conflictos-pr13-2026-12-28.md](./reporte-impacto-conflictos-pr13-2026-12-28.md) |
| **Metodología** | Revisión adversarial dual ciega Judgment Day (`jd-judge-a` + `jd-judge-b`, Ronda 1 post-merge) + verificación directa del orquestador |
| **Skill resuelta** | `.agents/skills/security-audit/SKILL.md` (`paths-injected`) |
| **Estado de CI (`run 52236253707` en `main`)** | `backend`: **PASS** · `frontend`: **PASS** |
| **Veredicto Ronda 1** | **`JUDGMENT: ESCALATED ⚠️`** |

**Fuentes de verdad contrastadas:** [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md) (`PS-01`–`PS-52`, `S-01`, `S-19`, `S-26`), [alcance-harrys.md](../../alcance-harrys.md), [auth.yaml](../../api/paths/auth.yaml).

**Resumen de conteos (Ronda 1):**
- **`CRITICAL` confirmados por ambos jueces:** 2 (`PR13-C1`, `PR13-C2`).
- **`WARNING` confirmados por ambos jueces (y mixtos):** 5 (`PR13-W1`–`PR13-W5`).
- **`WARNING` de un solo juez verificados:** 4 (`PR13-SW1`–`PR13-SW4`).
- **`SUGGESTION` (informativas):** 5.

---

## 2. Hallazgos `CRITICAL` Confirmados (Bloqueantes — Ambos Jueces)

| ID | Ubicación | Consenso | Descripción observable y prueba |
| --- | --- | --- | --- |
| `PR13-C1` | `backend/src/Harrys.Api/Modules/Auth/Models/AuthCookieNames.cs:5-8`, `AuthCookieService.cs:67-76`, `AuthServiceCollectionExtensions.cs:64-76` | Ambos jueces `CRITICAL` | Las 4 cookies (`__Host-harrys_session`, `__Host-harrys_2fa`, `__Host-harrys_device`, `__Host-harrys_csrf`) fijan incondicionalmente el prefijo `__Host-` incluso cuando `AUTH__COOKIE_SECURE=false` o sobre HTTP local (`CookieSecurePolicy.SameAsRequest`). Bajo RFC 6265bis §4.1.3.2, Chrome, Firefox y Safari rechazan silenciosamente cookies `__Host-*` sin atributo `Secure` o sobre `http://`, rompiendo `/api/v1/auth/csrf`, las mutaciones y la sesión en desarrollo local en navegador (las pruebas con `WebApplicationFactory` no emulan validación de navegador). |
| `PR13-C2` | `backend/src/Harrys.Api/Modules/Auth/Infrastructure/CsrfAndOriginMiddleware.cs:62-71`, `frontend/vite.config.ts:17-21`, `docker-compose.yml`, `.env.example` | Ambos jueces `CRITICAL` | `OriginCheckMiddleware` compara `Origin` contra `$"{request.Scheme}://{request.Host}"` y `options.AllowedOrigins`, pero el proxy de Vite usa `changeOrigin: true` (reescribiendo `Host` a `localhost:8080` o `api:8080` mientras el navegador envía `Origin: http://localhost:5173`), y ni `docker-compose.yml` ni `.env.example` definen `AUTH__ALLOWED_ORIGINS`. Toda petición mutante (`POST`/`PUT`/`PATCH`/`DELETE`) desde el frontend de desarrollo recibe deterministamente `403 ACCESO_DENEGADO` (`"Origen de solicitud no permitido."`). |

---

## 3. Hallazgos `WARNING` Confirmados por Ambos Jueces (y Mixtos)

| ID | Ubicación | Consenso | Descripción |
| --- | --- | --- | --- |
| `PR13-W1` | `docker-compose.prod.yml:37-46`, `AuthOptions.cs:207-223`, `.env.example`, `task-entrega-1-operar-2026-12-26.md:50` | Ambos jueces `WARNING` | Las validaciones obligatorias de arranque en `Production` (`NETWORK__TRUSTED_PROXIES`, `DATA_PROTECTION__CERT_PATH` y certificado `.pfx`) hacen crashear el contenedor `api` de `docker-compose.prod.yml` al arrancar; `.env.example` no las documenta y el recordatorio T16 en `task-entrega-1-operar-2026-12-26.md` omite `DATA_PROTECTION__CERT_PATH` y `DATA_PROTECTION__CERT_PASSWORD_FILE`. |
| `PR13-W2` | `backend/src/Harrys.Api/Modules/Auth/Infrastructure/RestrictedSessionAuthorizationHandler.cs:21-36` | Ambos jueces `WARNING` | Falla abierto (*fail-open*) cuando faltan los claims `harrys:totp_activo` o `harrys:debe_cambiar_password` (para acomodar los `TestAuthHandler` de pruebas), debilitando la postura fail-closed (`S-26`, `PS-39`, `PS-14`). |
| `PR13-W3` | `backend/src/Harrys.Api/Modules/Notifications/Endpoints/AvisosEndpoints.cs:34-35` | Ambos jueces `WARNING` | `GET /api/v1/avisos` aplica `PublicoLectura` (`300/min` por IP) incluso para usuarios autenticados que consultan avisos personales, divergiendo de `politica-seguridad-harrys.md` §9.1 (`120/min` por cuenta, `PS-33` para evitar falsos positivos en NAT de Wi-Fi universitario). |
| `PR13-W4` | `CsrfAndOriginMiddleware.cs:62-66`, `appsettings.json:2`, `nginx/nginx.conf` | Judge A `WARNING` / Judge B `SUGGESTION` | `expectedOrigin` deriva de `request.Host` mientras `AllowedHosts` sigue en `"*"` y nginx reenvía `Host $host` bajo `server_name _` (pendiente de T16). |
| `PR13-W5` | `backend/src/Harrys.Api/Cli/CliCommandRunner.cs:492-501` | Judge B `WARNING` / Judge A `SUGGESTION` (`pre-existing`) | `admin-reset-totp` mantiene el `TODO` de T4 usando SHA-256 sin sal ni clave para `identificador_hash` e `ip_hash` en `evento_seguridad` en vez de HMAC-SHA256 con clave de servidor (`PS-47`). |

---

## 4. Hallazgos `WARNING` de un Solo Juez (Verificados)

| ID | Ubicación | Juez | Descripción |
| --- | --- | --- | --- |
| `PR13-SW1` | `backend/src/Harrys.Api/Program.cs:47-48`, `DataProtectionExtensions.cs:49-74` | Judge A | Las validaciones estrictas de Auth, proxies y Data Protection se condicionan a `builder.Environment.IsProduction()` (*fail-open* en `Staging` o nombres mal escritos como `Prod`), en contraste con la validación SMTP de la línea 42 (`!IsDevelopment() && !IsEnvironment("Testing")`), cayendo silenciosamente a `/tmp/harrys-dp-keys` sin cifrado ni verificación `HasPrivateKey`. |
| `PR13-SW2` | `backend/src/Harrys.Api/Program.cs:168-172`, `SessionAuthenticationHandler.cs:33-40` | Judge A | Al correr `UseAuthentication()` antes de `CsrfAndOriginMiddleware` y `UseRateLimiter()`, un cliente no-navegador sin `Origin`/`Sec-Fetch-Site` ni `X-CSRF-TOKEN` que envíe cualquier cookie `__Host-harrys_session` no vacía dispara una consulta a PostgreSQL (y desliza `expira_en` si es válida) en cada mutación antes del `403`, evadiendo `RateLimiter`. |
| `PR13-SW3` | `backend/src/Harrys.Api/Modules/Auth/Services/DnsClientMxValidator.cs:68-82, 108-126` | Judge A | No captura `ArgumentException` de `DnsClient.LookupClient.QueryAsync` (`DnsString.Parse`) y `ExtractAsciiDomain` no rechaza puntos iniciales/consecutivos, etiquetas >63 bytes, espacios internos o literales IP entre corchetes (`IdnMapping` con `UseStd3AsciiRules = false`), pudiendo devolver HTTP `500` en vez de `false` (`400 DOMINIO_CORREO_INVALIDO`). |
| `PR13-SW4` | `backend/src/Harrys.Api/Common/Security/common-passwords-10k.txt:1-10200` | Judge B | El diccionario embebido es un producto cartesiano sintético de ~120 palabras base × ~80 sufijos fijos (incluyendo múltiples entradas `< 8` caracteres inalcanzables tras `ClienteMinLength=8`) y omite contraseñas filtradas reales comunes (`PS-06`). |

---

## 5. Sugerencias (`SUGGESTION` / Informativas)

- `backend/src/Harrys.Api/Common/Security/PasswordPolicyValidator.cs:34-47` (ambos jueces): comparar `password.Trim()` contra `username`/`email` (consistente con `CommonPasswordsCatalog.Contains`).
- `backend/src/Harrys.Api/Modules/Auth/Infrastructure/DataProtectionExtensions.cs:21-22` y `AuthOptions.cs:148-179` (ambos jueces): aplicar permisos POSIX `0700` sobre `/app/keys` en Linux (`PS-45`) y rechazar CIDRs abiertos `0.0.0.0/0` / `::/0` en `ParseTrustedProxies`.
- `backend/src/Harrys.Api/Modules/Auth/Infrastructure/RateLimitingExtensions.cs:29-39, 81-97` (ambos jueces): evitar `Retry-After: 60` ante rechazos transitorios de `ConcurrencyLimiter` (sin `MetadataName.RetryAfter`).
- `backend/src/Harrys.Api/Common/Security/TokenCryptoHelper.cs:37-39` (Judge B): usar `UTF-8` o validar caracteres hexadecimales en `FixedTimeEqualsHex` en vez de `Encoding.ASCII.GetBytes` (colisiona caracteres no-ASCII a `'?'`).
- `backend/tests/Harrys.Tests/Integration/TestCsrfClientHelper.cs:43-44` (Judge B): preservar/fusionar cookies existentes en vez de borrar el header `Cookie` completo.

---

## 6. Resumen de Veredicto (Judgment Day)

```yaml
target_identity: "JMFabian240/HarryS#13@0fa5919931281bf94705132be5bc6422c133bad5"
round: 1
confirmed:
  - PR13-C1
  - PR13-C2
suspect:
  - PR13-SW1
  - PR13-SW2
  - PR13-SW3
  - PR13-SW4
contradictions: []
info:
  - PR13-W1
  - PR13-W2
  - PR13-W3
  - PR13-W4
  - PR13-W5
  - "5 SUGGESTION items"
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: escalated
skill_resolution: "paths-injected — .agents/skills/security-audit/SKILL.md"
```

**JUDGMENT: ESCALATED ⚠️**
