# Informe de Revisión Adversarial e Impacto — PR #14 (`fix/e1-f2-auth-infra-hardening`)

## 1. Encabezado y Metadatos

| Campo | Valor |
| --- | --- |
| **Objetivo** | PR #14 (`fix/e1-f2-auth-infra-hardening` → `main`, estado `OPEN`, `MERGEABLE` / `CLEAN`) — Hardening post-revisión de PR #13 |
| **Repositorio** | `JMFabian240/HarryS` |
| **Base (`main`)** | `0fa5919931281bf94705132be5bc6422c133bad5` |
| **Head PR** | `2f1910720a0cdd742210b111ae3f9929b59133c0` (27 archivos de código/config/pruebas, `0` marcadores de conflicto) |
| **Fecha** | `2026-12-28` |
| **Informe previo relacionado (inmutable)** | [informe-revision-adversarial-pr13-2026-12-28.md](./informe-revision-adversarial-pr13-2026-12-28.md) |
| **Metodología** | Revisión adversarial dual ciega Judgment Day (`jd-judge-a` + `jd-judge-b`, Ronda 1) + verificación directa del orquestador |
| **Skill resuelta** | `.agents/skills/security-audit/SKILL.md` (`paths-injected`) |
| **Estado de CI (`run 52373997930`)** | `backend`: **SUCCESS** · `frontend`: **SUCCESS** |
| **Veredicto Ronda 1** | **`JUDGMENT: APPROVED ✅`** *(sin `CRITICAL` de consenso dual ni contradicciones; 2 hallazgos `suspect` severos recomendados para corrección antes de `T16`)* |

**Fuentes de verdad contrastadas:** [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md) (`PS-01`–`PS-52`, `S-01`, `S-19`, `S-26`), [arquitectura-harrys.md](../../arquitectura-harrys.md).

**Resumen de conteos (Ronda 1):**
- **`CRITICAL` confirmados por ambos jueces (`confirmed`):** 0.
- **`suspect` (severos mixtos `CRITICAL`/`WARNING` entre jueces):** 2 (`PR14-S1`, `PR14-S2`).
- **`WARNING` confirmados por ambos jueces (`info`):** 4 (`PR14-W1`–`PR14-W4`).
- **`WARNING` de un solo juez verificados (`info`):** 2 (`PR14-SW1`, `PR14-SW2`).
- **`SUGGESTION` (`info`):** 6.

---

## 2. Análisis de Impacto, Regresión y Conflictos

- **Estado de merge:** `MERGEABLE` / `CLEAN` contra `main` (`0fa5919`); `0` marcadores de conflicto (`<<<<<<<`, `=======`, `>>>>>>>`) en el diff de código.
- **CI en GitHub (`run 52373997930`):** `backend` (`SUCCESS`), `frontend` (`SUCCESS`).
- **Verificación de regresiones:** los fixes de PR #13 (`PR13-C1`, `PR13-C2`, `PR13-W2`, `PR13-W3`, `PR13-W5`, `PR13-SW1`, `PR13-SW3`, `PR13-SW4`) no rompieron contratos existentes ni la arquitectura ADP (`Harrys.Tests` 74/74 y `vitest` 103/103 en verde). El único defecto operativo **introducido por este PR** es `PR14-S1` (interacción entre `AllowedHosts` estricto y el `HEALTHCHECK` de `backend/Dockerfile`).

---

## 3. Hallazgos `suspect` (Mixtos `CRITICAL` / `WARNING` — Verificados por Ambos Jueces)

| ID | Ubicación | Consenso | Descripción observable y prueba |
| --- | --- | --- | --- |
| `PR14-S1` | `backend/src/Harrys.Api/Modules/Auth/Models/AuthOptions.cs:284-290`, `docker-compose.prod.yml:44`, `backend/Dockerfile:30-31`, `.env.example:23` | Judge A `CRITICAL` / Judge B `WARNING` (`introduced`) | La validación estricta de `AllowedHosts` junto con el ejemplo `.env.example` (`ALLOWED_HOSTS=harrys.example.edu.mx`) provoca que `HostFilteringMiddleware` rechace el `HEALTHCHECK` interno de Docker (`wget -qO- http://127.0.0.1:8080/api/v1/health`) con HTTP `400 Invalid Hostname`, dejando al contenedor `api` permanentemente `unhealthy` salvo que se incluya `127.0.0.1` en `ALLOWED_HOSTS` (o se exima `/api/v1/health`). |
| `PR14-S2` | `docker-compose.prod.yml:37-49`, `backend/src/Harrys.Api/Program.cs:96-102` | Judge A `CRITICAL` / Judge B `WARNING` (`pre-existing`, pendiente `T16`) | El servicio `api` en `docker-compose.prod.yml` no define `CONNECTION_STRINGS__DEFAULT` ni proveedores SMTP (`SMTP__PROVIDERS__*`), por lo que `Program.cs` lanza `InvalidOperationException` al iniciar en `Production`. |

---

## 4. Hallazgos `WARNING` Confirmados por Ambos Jueces (`info`)

| ID | Ubicación | Consenso | Descripción |
| --- | --- | --- | --- |
| `PR14-W1` | `backend/src/Harrys.Api/Modules/Auth/Infrastructure/CsrfAndOriginMiddleware.cs:46-63` | Ambos jueces `WARNING` | La guarda previa en `OriginCheckMiddleware` solo valida presencia no vacía (sin exigir `csrfHeader.Count == 1`). Un cliente no autenticado que envíe valores ficticios no vacíos en `X-CSRF-TOKEN`, cookie antiforgery y una cookie de sesión de 16–256 chars aún atraviesa `SessionAuthenticationHandler` (consulta a PostgreSQL y posible slide de `expira_en`) antes del `403` en `CsrfAndOriginMiddleware` y antes de `UseRateLimiter()`. |
| `PR14-W2` | `backend/src/Harrys.Api/Modules/Notifications/Endpoints/AvisosEndpoints.cs:14-35` | Ambos jueces `WARNING` | `GET /api/v1/avisos` usa `.AllowAnonymous()` (omitiendo `UnrestrictedSessionRequirement`), pero cuando `ctx.User.Identity?.IsAuthenticated == true` consulta avisos personales/admin sin validar `harrys:totp_activo` (`PS-39`) ni `harrys:debe_cambiar_password` (`PS-14`). |
| `PR14-W3` | `backend/src/Harrys.Api/Modules/Auth/Models/AuthOptions.cs:260-311` | Ambos jueces `WARNING` | `AuthOptionsValidator.ValidateForEnvironment` no rechaza `AUTH__ALLOWED_ORIGINS` no vacío (ni HTTP) en entornos estrictos, contradiciendo la guía de `.env.example`. Si se copian los orígenes de dev (`http://localhost:5173,http://127.0.0.1:5173`), podrían eludir same-origin y `Sec-Fetch-Site` en producción. |
| `PR14-W4` | `docker-compose.prod.yml:79-81` | Ambos jueces `WARNING` | `harrys_net` no fija una subred IPAM mientras `NETWORK__TRUSTED_PROXIES` requiere IP/CIDR estático (`S-01`). Si Docker asigna otra subred, `ForwardedHeadersMiddleware` ignorará `X-Forwarded-For` y `X-Forwarded-Proto` de Nginx. |

---

## 5. Hallazgos `WARNING` de un Solo Juez (`info`)

| ID | Ubicación | Juez | Descripción |
| --- | --- | --- | --- |
| `PR14-SW1` | `docker-compose.prod.yml:4-77` | Judge A | Los servicios `postgres`, `api` y `nginx` no configuran rotación de logs (`max-size: 10m`, `max-file: 5`, `PS-27`, pendiente `T16`). |
| `PR14-SW2` | `.env.example:23` | Judge A | `ALLOWED_HOSTS` solo se mapea vía interpolación en `docker-compose.prod.yml`; fuera de Compose, ASP.NET Core lee `AllowedHosts` (case-insensitive) y conservaría `"*"` de `appsettings.json`. |

---

## 6. Sugerencias (`SUGGESTION` / `info`)

- `backend/tests/Harrys.Tests/Integration/TestCsrfClientHelper.cs:14-24` (ambos jueces): reenviar también el header `Cookie` existente hacia `GET /api/v1/auth/csrf` para pruebas futuras autenticadas por cookie.
- `backend/src/Harrys.Api/Program.cs:50-64` (Judge A): limpiar `KnownProxies`/`KnownIPNetworks` antes de agregar `NETWORK__TRUSTED_PROXIES` (`S-01`).
- `backend/src/Harrys.Api/Modules/Auth/Infrastructure/DataProtectionExtensions.cs:21-27` (Judge A): en Linux multiusuario sin `APP__KEYS_ROOT` escribible, aplicar `File.SetUnixFileMode(0700)` sobre `/tmp/harrys-dp-keys` podría lanzar `UnauthorizedAccessException` si otro usuario ya creó ese directorio.
- `backend/tests/Harrys.Tests/Unit/AuthInfrastructureUnitTests.cs:147-163` (Judge A): verificar el mensaje esperado en `Assert.Throws<InvalidOperationException>` para garantizar el orden de validación.
- `backend/src/Harrys.Api/Modules/Auth/Infrastructure/RateLimitingExtensions.cs:67-70` (Judge B): considerar unificar `AvisosLectura` con la cuota `ClienteLectura` (`politica-seguridad-harrys.md` §9.1) y verificar `ctx.User.Identity?.IsAuthenticated == true`.
- `backend/src/Harrys.Api/Modules/Auth/Services/DnsClientMxValidator.cs:18-19, 108-113` (Judge B): rechazar múltiples `@`, comprobar `".."` antes de `TrimEnd('.')` y no pasar la excepción cruda al log estructurado (`PS-26`).

---

## 7. Resumen de Veredicto (Judgment Day)

```yaml
target_identity: "JMFabian240/HarryS#14@2f1910720a0cdd742210b111ae3f9929b59133c0"
round: 1
confirmed: []
suspect:
  - PR14-S1
  - PR14-S2
contradictions: []
info:
  - PR14-W1
  - PR14-W2
  - PR14-W3
  - PR14-W4
  - PR14-SW1
  - PR14-SW2
  - "6 SUGGESTION items"
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: approved
skill_resolution: "paths-injected — .agents/skills/security-audit/SKILL.md"
```

**JUDGMENT: APPROVED ✅**
