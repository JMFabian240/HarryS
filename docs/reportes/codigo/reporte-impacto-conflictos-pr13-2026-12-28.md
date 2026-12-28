# Reporte de Impacto y Conflictos Post-Merge — PR #13 (`feat/e1-f2-auth-infra`)

## 1. Encabezado y Metadatos

| Campo | Valor |
| --- | --- |
| **Objetivo** | Revisión de conflictos e impacto post-merge del último PR mergeado — PR #13 (`feat/e1-f2-auth-infra` → `main`) — Entrega 1, Tarea T4 (`Auth infra`, `CSRF`, `RBAC`, `Rate Limiting`) |
| **Repositorio** | `JMFabian240/HarryS` |
| **Merge Commit** | `0fa5919931281bf94705132be5bc6422c133bad5` (`2026-12-28T06:02:54Z`) |
| **Commit Padre (`main` previo)** | `1196025a54974c7f2be5b7d894f8ec88d938747e` |
| **Alcance del Merge** | 41 archivos (`+12947/-263`) |
| **Fecha del Reporte** | `2026-12-28` |
| **Estado de Git** | Merge limpio, cero marcadores de conflicto (`<<<<<<<`/`=======`/`>>>>>>>`) en `origin/main`, cero PRs abiertos con solapamiento |
| **Estado de CI en `main`** | `run 52236253707`: `backend` **PASS** · `frontend` **PASS** (`success`) |

**Fuentes de verdad de referencia:** [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md) (`PS-01`–`PS-08`, `PS-14`, `PS-15`, `PS-23`, `PS-30`, `PS-33`, `PS-37`, `PS-39`, `PS-42`, `PS-45`), [stack-tecnologico-harrys.md](../../stack-tecnologico-harrys.md).

---

## 2. Conflictos Funcionales / de Configuración Detectados (2 Reales)

### Conflicto 1 — Bloqueante en arranque de Producción (`docker-compose.prod.yml` / `.env.example` vs. `AuthOptionsValidator`)

- **Ubicación:** `backend/src/Harrys.Api/Program.cs:48`, `backend/src/Harrys.Api/Modules/Auth/Models/AuthOptions.cs:210-231`, `docker-compose.prod.yml:26-49`, `.env.example`.
- **Detalle:** En `Program.cs:48`, se invoca `AuthOptionsValidator.ValidateForEnvironment(authOptions, builder.Environment.IsProduction())`, el cual en entorno `Production` lanza `InvalidOperationException` si:
  1. Falta `NETWORK__TRUSTED_PROXIES` (al menos una IP o red CIDR válida; `AuthOptions.cs:210-214`).
  2. Falta `DATA_PROTECTION__CERT_PATH` apuntando a un archivo PKCS#12 (`.pfx`) existente con clave privada (`AuthOptions.cs:222-231`).
- **Impacto:** `docker-compose.prod.yml:26-49` fija `ASPNETCORE_ENVIRONMENT: Production`, pero no declara `NETWORK__TRUSTED_PROXIES` ni `DATA_PROTECTION__CERT_PATH` (ni monta el archivo `.pfx` o su secreto de contraseña). Además, `.env.example` no documenta estas variables. Con la configuración actual en `main`, el contenedor `api` de producción fallará al arrancar.

### Conflicto 2 — Bloqueante en desarrollo HTTP local (Prefijo `__Host-` vs. `AUTH__COOKIE_SECURE=false`)

- **Ubicación:** `backend/src/Harrys.Api/Modules/Auth/Models/AuthCookieNames.cs:5-8`, `backend/src/Harrys.Api/Modules/Auth/Services/AuthCookieService.cs`, `backend/src/Harrys.Api/Modules/Auth/Infrastructure/AuthServiceCollectionExtensions.cs:67`, `.env.example:19`.
- **Detalle:** `AuthCookieNames.cs:5-8` fija de forma incondicional el prefijo `__Host-` en las cuatro cookies:
  - `__Host-harrys_session`
  - `__Host-harrys_2fa`
  - `__Host-harrys_device`
  - `__Host-harrys_csrf`
- **Impacto:** En desarrollo local HTTP (`http://localhost:5173` → `http://localhost:8080`, con `AUTH__COOKIE_SECURE=false` según `.env.example:19`), las cookies se emiten sin atributo `Secure` (`CookieSecurePolicy.SameAsRequest` / `Secure = false`). Según RFC 6265bis, los navegadores rechazan silenciosamente toda cookie con prefijo `__Host-` que no incluya el atributo `Secure`. Esto rompe el flujo de `GET /api/v1/auth/csrf`, las mutaciones (`POST`/`PATCH`/`DELETE`) y la sesión en navegador sobre HTTP local (las pruebas con `WebApplicationFactory` no detectan este fallo porque no aplican restricciones de navegador).

---

## 3. Cambios de Comportamiento Relevantes vs. `main` Previo (2 Intencionales / de Diseño)

- **Rutas inexistentes sin sesión (`AuthServiceCollectionExtensions.cs:44-47`, `CommonInfrastructureTests.cs:141-147`):** La `FallbackPolicy` (`S-26` fail-closed) cambió `GET /api/v1/<ruta-inexistente>` sin autenticación de `404 RECURSO_NO_ENCONTRADO` a `401 SESION_REQUERIDA`.
- **Precedencia CSRF antes de `UseAuthorization()` (`Program.cs:168-172`, `CsrfAndOriginMiddleware.cs:107-146`):** Una petición mutante hacia un endpoint existente sin sesión ni cabecera `X-CSRF-TOKEN` devuelve `403 ACCESO_DENEGADO` (`"Token CSRF inválido o ausente."`) en lugar de `401 SESION_REQUERIDA`. Es compatible con `frontend/src/shared/api/client.ts` (que siempre solicita `/api/v1/auth/csrf` antes de mutar), pero impacta a clientes externos o pruebas que omitan el token CSRF.

---

## 4. Verificaciones Adicionales sin Conflicto

- **`Argon2idPasswordHasher.cs`:** Mantiene exactamente los parámetros PHC `m=19456,t=2,p=1`, conservando compatibilidad con hashes generados previamente en CLI/T2.
- **`CliCommandRunner.cs` y `Program.cs:37-40`:** Integró `PasswordPolicyValidator` (diccionario común de 10 000 contraseñas `PS-06`) y mantiene la omisión de `SmtpOptions` y `AuthOptions` para comandos CLI (`!isCliCommand`).
- **Endpoints migrados:** `ConfiguracionEndpoints.cs`, `AvisosEndpoints.cs` y `AdminAvisosEndpoints.cs` migraron a policies `AdminOnly`/`ClienteOnly` + `RateLimiting`, y `AdminNoStoreMiddleware.cs` extendió `Cache-Control: private, no-store` a todas las rutas autenticadas bajo `/api/v1`.
