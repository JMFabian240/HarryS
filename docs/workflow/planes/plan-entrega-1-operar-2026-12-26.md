> **Flujo ID:** `entrega-1-operar-2026-12-26` | **Estado:** `En progreso`  
> **Artefactos vinculados:** [Plan](../planes/plan-entrega-1-operar-2026-12-26.md) · [Checklist](../checklists/checklist-entrega-1-operar-2026-12-26.md) · [Task Large](../tasks-large/task-entrega-1-operar-2026-12-26.md) · Walkthrough *(pendiente al cierre en `../walkthroughs/walkthrough-entrega-1-operar-2026-12-26.md`)*

# Plan de Implementación — Entrega 1: Operar (Harry´S)

Plan ejecutable de extremo a extremo para construir la **Entrega 1: Operar** (operación presencial, seguridad, catálogo/inventario, ventas directas, reportes base y despliegue endurecido) sobre el *scaffold* actual del repositorio, respetando el alcance congelado `v2.13`, el principio de dependencias acíclicas (ADP) y las puertas de calidad de CI/CD.

---

## 1. Resumen Ejecutivo y Alcance

### 1.1 Qué entrega la Fase 1 (Entrega 1: Operar)

1. **Identidad, Seguridad y Privacidad (`Auth`, `admin-cuentas`):** registro con usuario/correo/teléfono únicos, validación DNS/MX + OTP de registro (reenvío, corrección de correo y cancelación antes de activar), depuración automática de cuentas pendientes a las 24–48 h, aviso de privacidad `LFPDPPP` y flujo ARCO; 2FA por dispositivo (TOTP obligatorio para `ADMIN` con `admin-bootstrap`/`admin-reset-totp`; TOTP opcional o código por correo para `CLIENTE`); autorrecuperación, cambio de contraseña/correo y restablecimiento manual administrativo con verificación presencial, motivo y TOTP propio.
2. **Correo Transaccional Base (`Notifications`, `OutboxWorker`):** envío asíncrono no bloqueante (`RN-27`) para OTP de registro, código de dispositivo nuevo, recuperación/cambio de clave, alertas de seguridad/TOTP y confirmación ARCO, con cascada de proveedores SMTP, purga inmediata P1 y retención de 30 días.
3. **Catálogo Público, Inventario y Costeo (`Inventory`, `Schedule` base):** categorías, productos comerciales con imágenes WebP saneadas, insumos vinculados y consumibles menores sin COGS, entradas `PAQUETE`/`MIX` con costo promedio ponderado exacto en centavos, productos del día (lógica interna sin insignia pública), ajustes físicos, bajas por merma/autoconsumo, alertas de stock bajo, configuración global con restablecimiento de fábrica y horarios base lunes–viernes para estado de tienda.
4. **Venta Directa Presencial (`Orders` base):** registro de ventas presenciales de contado (`EFECTIVO`, `TARJETA_TERMINAL`, `TRANSFERENCIA`) con cuenta verificada o público general sin cuenta, sin tope de 5 unidades, con congelamiento de precios/COGS, idempotencia y anulación el mismo día (`America/Mexico_City`).
5. **Auditoría, Finanzas Base y Despliegue (`Auditoria`, `Reports`, Frontend, Nginx/Docker/CI):** bitácora inmutable (`registro_auditoria`), resumen diario por método de pago, ganancias base ($\text{Total recaudado} - \text{COGS}$ y rubro aparte de **Pérdida por merma**), rotación, UI en modo claro Gipsy Danger (`360px` WCAG AA) y endurecimiento productivo.

### 1.2 Explícitamente Fuera de Entrega 1

- **Reservado para Entrega 2 (Ordenar):** carrito y órdenes anticipadas (`Compra`, `Apartado`, `Pedido`), pedidos bajo demanda (`cupo_demanda_dia`), corte por ventana, edición previa al cobro, sustitución, entrega por lote, reprogramación de cliente (`REEMPLAZADA`), calendario de días inhábiles (`dia_inhabil`), pausa de emergencia (`pausa_emergencia`), expiración automática post-cierre, rescate de expiradas, *strikes*/rehabilitación y PWA offline con Workbox (`vite-plugin-pwa`).
- **Reservado para Entrega 3 (Fidelizar):** fiado (límites, excepciones, liquidaciones, condonaciones, reversas), puntos/sobrantes/saldo negativo, catálogo y canjes de recompensas, módulo de **remate**, rubros financieros de recompensas e incobrables y suite E2E Playwright.
- **Exclusiones permanentes (`alcance-harrys.md` §4):** pasarelas de pago en línea, QR/códigos de barras, OAuth, push nativo, WhatsApp/SMS, CFDI, correos masivos/comprobantes por correo, múltiples administradores, corte de caja/gastos operativos, recetas por gramaje, exportación Excel/PDF y apertura en sábado o domingo.

---

## 2. Fuentes de Verdad y Baseline Actual del Repositorio

### 2.1 Artefactos Rectores

| Área | Documentos de Referencia |
| :--- | :--- |
| Alcance y Reglas | [`docs/alcance-harrys.md`](../../alcance-harrys.md) (`v2.13`: `RN-01`, `RN-02`, `RN-04`, `RN-05`, `RN-09`–`RN-12`, `RN-14`, `RN-15` parcial, `RN-19`, `RN-23`, `RN-25` parcial, `RN-26`, `RN-27`; `CA-02`, `CA-05` parcial, `CA-08` parcial) |
| Requisitos | [`docs/requisitos/requisitos-funcionales.md`](../../requisitos/requisitos-funcionales.md) (`RF-01`–`RF-33`, `RF-38`–`RF-40`, `RF-42`–`RF-54`, `RF-58`–`RF-61`, `RF-68`–`RF-70`, `RF-107`–`RF-118`, `RF-122`) y [`docs/requisitos/requisitos-no-funcionales.md`](../../requisitos/requisitos-no-funcionales.md) (`RNF-01`, `RNF-02`, `RNF-04`–`RNF-10`, `RNF-12`–`RNF-19`, `RNF-21`–`RNF-43`, `RNF-45`–`RNF-48`) |
| Arquitectura y Stack | [`docs/arquitectura-harrys.md`](../../arquitectura-harrys.md) (`v3.7`) y [`docs/stack-tecnologico-harrys.md`](../../stack-tecnologico-harrys.md) (`v1.7`) |
| Seguridad | [`docs/politica-seguridad-harrys.md`](../../politica-seguridad-harrys.md) (`PS-01`–`PS-19`, `PS-21` base, `PS-22`, `PS-24`–`PS-52`) |
| Datos y Contrato API | [`docs/modelado-de-datos/esquema-referencia-postgresql.sql`](../../modelado-de-datos/esquema-referencia-postgresql.sql), [`docs/modelado-de-datos/modelo-datos.md`](../../modelado-de-datos/modelo-datos.md), [`docs/api/contrato-api.md`](../../api/contrato-api.md) y `docs/api/paths/*.yaml` |
| UI y Pruebas | [`DESIGN.md`](../../../DESIGN.md), [`docs/design/especificacion-pantallas.md`](../../design/especificacion-pantallas.md), [`docs/plan-pruebas.md`](../../plan-pruebas.md) (`§6`–`§7`) y diagramas `RB01`–`RB07`, `SD01a`–`SD07`, `SM01`–`SM06` |

### 2.2 Estado Real del *Scaffold* (Punto de Partida)

| Componente | Estado Actual Verificado | Brechas a Resolver en E1 |
| :--- | :--- | :--- |
| `backend/` | `.NET 10`, paquetes NuGet fijados en `Directory.Packages.props` + `packages.lock.json`, `Program.cs` con Serilog, `TimeProvider.System`, `GlobalExceptionHandler` y `/api/v1/health`; 1 `SmokeTests.cs`. | Todos los módulos (`Common`, `Data`, `BackgroundWorkers`, `Modules/*`) y carpetas de pruebas (`Architecture`, `Concurrency`, `Integration`) solo tienen `.gitkeep`. |
| `frontend/` | Vue `3.5.47`, TS `6.0`, Pinia `4.1`, Vue Router `5.7`, Tailwind `4.3.5`, Vitest `5.1`, proxy Vite `/api/v1` y `/media`; 1 `smoke.test.ts`. | `style.css` sin tokens Gipsy Claro, `App.vue` placeholder, `features/*` y `shared/*` solo con `.gitkeep`. |
| `database/` | `dev-init/01-roles.sh` ya crea `harrys_owner` y `harrys_app` con `statement_timeout=10s` e `idle_in_transaction_session_timeout=30s`. | Falta migración EF Core + `REVOKE UPDATE, DELETE` a `harrys_app` sobre `registro_auditoria` y `movimiento_inventario`. |
| `nginx/` | `nginx.conf` base funcional. | Faltan directivas CSP (`base-uri 'none'`, `worker-src 'self'`, `manifest-src 'self'`, `object-src 'none'`), `Permissions-Policy`, perfil TLS/HSTS (`PS-35`/`PS-36`) y ajustar `burst=30`/`100`. |
| `docker-compose*.yml` | `dev` completo (`postgres:18`, `mailpit`, perfil `app`); `prod` endurecido (`read_only`, `cap_drop: ALL`). | En `prod` faltan `/run/secrets/*` (`PS-30`), certificado Data Protection `/app/keys` (`PS-45`), montaje `noexec` en `/app/media` (`PS-25`) y `mem_limit` (`RNF-47`). |
| `.github/workflows/ci.yml` | Ejecuta format, build, test, lint, typecheck, audit. | Faltan servicio `postgres:18-alpine` para pruebas de integración, `docker build` y escaneo `Trivy` (`PS-50`). |

---

## 3. Decisiones Técnicas de Frontera (E1 vs. E2/E3)

| Frontera | Decisión para Entrega 1 | Justificación |
| :--- | :--- | :--- |
| **Migración EF Core inicial** | Crear en la migración inicial las **28 tablas de E1** (dejando columnas nulables sin FK externa para `movimiento_inventario.canje_id` y `orden_linea.remate_config_id` hasta E3, y columnas `stock_remate*` en `producto` con valor por defecto `0`). | Evita implementar entidades muertas de E2/E3 sin romper la compatibilidad con [`esquema-referencia-postgresql.sql`](../../modelado-de-datos/esquema-referencia-postgresql.sql) ni forzar migraciones destructivas en E3. |
| **ARCO en E1 vs. E3** | Implementar el flujo completo de solicitudes y resolución ARCO en `Auth` usando la interfaz extensible `IRestriccionBajaArco` (`arquitectura-harrys.md`). | Cumple `alcance-harrys.md` en E1 y permite que E2 (`Orders`, `Strikes`) y E3 (`Fiado`, `Loyalty`) registren sus validadores sin modificar `Auth` (`CA-06`). |
| **Remate** | Mantener **fuera de E1** (catálogo y venta directa operan solo con stock regular, `es_remate = false`). | `alcance-harrys.md` (fuente de verdad #1) asigna el módulo de remate a Entrega 3. |
| **Horarios L–V** | Incluir en E1 `horario_dia`, `ventana_entrega`, `GET/PUT /admin/horarios` y evaluación de `estado-tienda` (`Abierta` / `Fuera de horario` / `Cerrada`, bloqueo sáb/dom). | `GET /catalogo/estado-tienda` depende de estos datos desde E1; en E2 se añaden `dia_inhabil`, `pausa_emergencia` y cortes de ventana. |
| **Venta directa y cobros** | Permitir solo `tipo_cobro = CONTADO` (`EFECTIVO`, `TARJETA_TERMINAL`, `TRANSFERENCIA`) y anulación el mismo día (`America/Mexico_City`). | Fiado, puntos y rehabilitación de *strikes* se acoplan en E2/E3 sobre el mismo servicio sin romper el contrato `POST /admin/ventas-directas`. |
| **Reportes financieros** | Implementar `diario`, `periodo` (recaudado, COGS, ganancia neta base y pérdida por merma aparte), `rotacion` y `auditoria` vía Dapper con allowlist (`PS-18`). | Los rubros de recompensas e incobrables devuelven `0` en E1 y se completan en E3 en la misma consulta. |

---

## 4. Secuencia de Implementación por Fases (Orden ADP)

> **Regla de contexto acotado (`AGENTS.md` §3):** Antes de codificar cada unidad `T#`, consultar únicamente los artefactos de su módulo listados en [`docs/plan-pruebas.md`](../../plan-pruebas.md) §7 y en la tabla siguiente. Cada unidad se diseña para un *work-unit commit* revisable (~400 líneas autoradas con sus pruebas).

| Fase | ID | Módulo / Superficie | Alcance Técnico Principal | Artefactos de Consulta Acotada | Riesgo ODD |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **F0** | `T1` | `Common` + `Data` (EF Core) | `DineroCentavos` (`checked`), `ZonaHorariaMx` (`TimeProvider`), `ProblemDetails`, `IdempotencyMiddleware`, `HarrysDbContext`, configuraciones Fluent API de 28 tablas E1, migración inicial + `REVOKE UPDATE, DELETE` a `harrys_app`. | `esquema-referencia-postgresql.sql`, `arquitectura-harrys.md`, `PS-17`, `PS-37` | Alto (1, 4) |
| **F0** | `T2` | `Auditoria` + `Configuracion` + CLI + `NetArchTest` | `IAuditoriaService` inmutable; `GET/PATCH /admin/configuracion` y `POST /admin/configuracion/restablecer` (`RF-30..33,39,122`); comandos CLI `seed-base`, `seed-demo`, `admin-bootstrap`, `admin-reset-totp`; pruebas `NetArchTest` (ADP) y `DATA-02`. | `paths/admin-configuracion.yaml`, `RB02`, `SD02`, `plan-pruebas.md` | Alto (1, 2) |
| **F1** | `T3` | `Notifications` + `OutboxWorker` | `IEmailSender` (`MailKit`, anti-CR/LF `PS-19`, STARTTLS prod `PS-31`), cuota/cascada `email_proveedor_uso` (alerta 80% `PS-34`), `email_outbox`, `aviso_in_app` (`GET /avisos`, `GET /admin/avisos/outbox`), `OutboxWorker` (`SKIP LOCKED`, purga P1 y 30 d `RF-107..111`), prueba `CONC-05`. | `paths/avisos.yaml`, `paths/admin-avisos.yaml`, `RB06`, `SD06`, `SM06`, `PS-19,31,34,49` | Alto (4) |
| **F2** | `T4` | `Auth` (Infraestructura & Hardening) | `Argon2id` (`19 MiB/t=2/p=1`) + tiempo constante `PS-08` + diccionario 10k contraseñas; Data Protection cifrado `/app/keys` (`PS-45`); `IDnsMxValidator` (`DnsClient`); cookies `__Host-*` (`PS-01..04`); `GET /csrf` + `Origin` (`PS-15`); `FallbackPolicy`/`AdminOnly` (`PS-16`); `RateLimiter` (`PS-33`). | `politica-seguridad-harrys.md` (`PS-01..16,33,45`), `paths/auth.yaml` | Alto (2) |
| **F2** | `T5` | `Auth` (Registro, OTP y Depuración) | `GET /aviso-privacidad`, `POST /registro`, `POST /verificar-otp`, `POST /registro/reenviar-otp`, `POST /registro/corregir-correo`, `DELETE /registro/cancelar`; anti-enumeración `PS-13`, consumo atómico `PS-52`, `CleanupPendientesWorker` (24–48 h); prueba integración `CA-02`. | `paths/auth.yaml`, `RB01`, `SD01a`, `SD01b`, `SM04`, `RF-01..08`, `PS-09..13,52` | Alto (2, 4) |
| **F2** | `T6` | `Auth` (Login, 2FA TOTP/Dispositivos y Perfil) | `POST /login`, `POST /segundo-factor`, `POST /logout`, `POST /totp/{configurar,activar,desactivar}`, `GET/DELETE /dispositivos`, `recuperar/restablecer/cambiar-password`, `cambiar/confirmar-correo`, `GET /perfil`; `evento_seguridad` + alerta ≥10 fallos 2FA/h (`PS-47`), pruebas `CONC-04` y `CA-08` (dispositivo). | `paths/auth.yaml`, `RB01`, `SD01a`, `SD01b`, `SM04`, `RF-09..23`, `PS-38..45,47,51` | Alto (2, 4) |
| **F2** | `T7` | `Auth` (`admin-cuentas` + ARCO) | `GET /admin/cuentas`, `PATCH /{id}/corregir-correo`, `DELETE /{id}/pendiente`, `POST /{id}/restablecer-password`, `POST /{id}/reiniciar-totp` (identidad presencial + motivo + TOTP admin `PS-46`), `POST /arco/solicitar`, `GET /admin/cuentas/arco`, `POST /admin/cuentas/arco/{solicitudId}/resolver` con `IRestriccionBajaArco` y purga física (`PS-28`). | `paths/admin-cuentas.yaml`, `RB01`, `SD01b`, `RF-24..29`, `PS-28,46` | Alto (1, 2) |
| **F3** | `T8` | `Schedule` (Horarios Base L–V) | `horario_dia` (`1..5`), `ventana_entrega`, `GET /admin/horarios`, `PUT /admin/horarios/semana`, servicio `IEstadoTiendaService` (`Abierta`/`Fuera de horario`/`Cerrada`, bloqueo sáb/dom `RN-04`, `RN-05`, `RF-38`), pruebas `TIME-01`. | `paths/admin-horarios.yaml`, `RB02`, `SD02`, `RN-04`, `RN-05` | Medio (ninguno crítico) |
| **F4** | `T9` | `Inventory` (Catálogo Público, Productos e Imágenes) | `GET /catalogo`, `GET /catalogo/estado-tienda`, `GET /catalogo/datos-bancarios`; CRUD `/admin/inventario/categorias` y `/productos`; `PUT /productos/{id}/imagen` con `ImageSharp` (≤3 MB, ≤4096×4096, WebP sin EXIF, UUID `PS-24..25`). | `paths/catalogo.yaml`, `paths/admin-inventario.yaml`, `RB03`, `SD03`, `RF-40,42..47` | Alto (2) |
| **F4** | `T10` | `Inventory` (Insumos, Costeo, Preparaciones y Movimientos) | CRUD `insumos`, `GET/PUT /productos/{id}/insumos` (XOR), `POST /entradas` (`PAQUETE`/`MIX` con costo promedio ponderado `DATA-01`), `POST /preparaciones` (productos del día), `POST /ajustes`, `POST /bajas` (merma/autoconsumo), `GET /alertas-stock`, `GET /movimientos`. | `paths/admin-inventario.yaml`, `RB03`, `SD03`, `RN-09..14`, `RF-48..54,58..61` | Alto (1, 4) |
| **F5** | `T11` | `Orders` Base (Ventas Directas Presenciales) | `orden`, `orden_linea`, `pago`, generador Base32 6 chars (`RN-23`); `POST /admin/ventas-directas` (`Idempotency-Key`, lock `producto (id ASC) FOR UPDATE`, `lock_timeout=2s`, solo `CONTADO`, congelamiento precio/COGS); `POST /admin/ventas-directas/{ordenId}/anular` (mismo día MX; `409 FUERA_DE_VENTANA_MISMO_DIA` día siguiente); pruebas `CONC-03`, `CA-05` (E1), `CA-08` (fallo SMTP). | `paths/admin-ventas-directas.yaml`, `RB04`, `SD04`, `SD05a`, `SM01`, `SM03`, `RN-15,19,23,25`, `RF-68,70` | Alto (1, 4) |
| **F6** | `T12` | `Reports` (Dapper Base + Bitácora) | `GET /admin/reportes/diario`, `GET /admin/reportes/periodo` (recaudado, COGS, ganancia neta base y pérdida por merma aparte), `GET /admin/reportes/rotacion` y `GET /admin/reportes/auditoria` con allowlist Dapper (`PS-18`). | `paths/admin-reportes.yaml`, `RB07`, `SD07`, `RN-26`, `RF-112..118`, `PS-18` | Alto (2) |
| **F7** | `T13` | `frontend/` Base + Sistema de Diseño Gipsy Claro | Tokens `@theme` en `src/app/style.css` (`DESIGN.md`), fuentes, primitivas UI (`BaseButton`, `ArmorPlate`, `StatusTag`, `SearchInput`, `PowerMeter`, `AppShell`), `shared/api/client.ts` (`fetch` + CSRF + `ProblemDetails`), formato `MXN`, stores Pinia, router con *lazy-loading* `/admin/*` y `vue/no-v-html`. | `DESIGN.md`, `.impeccable/design.json`, `especificacion-pantallas.md`, `PS-22` | Medio (ninguno crítico) |
| **F7** | `T14` | `frontend/` Vistas Tienda y Cuenta E1 | `/` (Catálogo público `T1`/`M1`, filtros, búsqueda, estado tienda, punto fijo, datos bancarios), `/login`, `/registro` (OTP + reenvío + corregir + cancelar), `/verificar-2fa`, recuperación de clave y `/cuenta` (perfil, TOTP, dispositivos, cambio clave/correo, aviso privacidad + ARCO) + `Vitest` (`FE-02`, `FE-04`). | `especificacion-pantallas.md`, `docs/design/mockups/harrys-gipsy/06-tienda-gipsy-claro.html` | Medio (ninguno crítico) |
| **F8** | `T15` | `frontend/` Panel Administrativo E1 | Chunk diferido `/admin/*`: `/admin/venta-directa` (`A2`/`AM3` + descarte local `RF-69` + anulación mismo día), `/admin/inventario` (`A3` sin remate), `/admin/horarios`, `/admin/configuracion` (incl. restablecer fábrica), `/admin/cuentas` (pendientes, reset clave/TOTP con TOTP admin, ARCO), `/admin/finanzas` y monitor `email_outbox` + `Vitest`. | `especificacion-pantallas.md`, `docs/design/mockups/harrys-gipsy/05-admin-gipsy-claro.html` | Medio (ninguno crítico) |
| **F9** | `T16` | Endurecimiento Nginx/Docker/CI y Cierre E1 | `nginx/nginx.conf` (CSP base + `Permissions-Policy` + TLS/HSTS + `burst=30`/`100`), `docker-compose.prod.yml` (`/run/secrets/*`, `/app/keys`, `noexec` `/app/media`, `mem_limit`), `.github/workflows/ci.yml` (`postgres:18-alpine`, `docker build`, `Trivy`), validación integral E1 y creación del `walkthrough-entrega-1-operar-2026-12-26.md`. | `politica-seguridad-harrys.md` (`PS-21,25,30,35,36,45,50`), `plan-pruebas.md` §6 | Alto (2, 5) |

---

## 5. Especificación de Ejecución: Secuencial y `git worktree`

Conforme a [`.agents/rules/worktrees-y-ramas.md`](../../../.agents/rules/worktrees-y-ramas.md), la Entrega 1 se organiza en **dos carriles de ejecución** que convergen en el cierre (`T16`), evitando colisiones sobre archivos calientes (`HarrysDbContext`, `Migrations/`, `Program.cs`, `frontend/src/app/`, *lockfiles*, `docker-compose*.yml`, `.github/workflows/ci.yml`) y puertos de Docker.

### 5.1 Qué partes van en Secuencial (Repositorio Principal)

Se ejecutan **estrictamente en secuencia** dentro de `C:\Users\josem\Desktop\Harry´S` (una unidad a la vez, nunca en paralelo entre sí):

| Unidad | Rama Sugerida | Por qué es obligatoriamente secuencial |
| :--- | :--- | :--- |
| **`T1`** (`Common` + `Data` + Migración) | `feat/e1-f0-data-base` | Dueño exclusivo de `HarrysDbContext`, `Data/Migrations/`, `ModelSnapshot` y permisos SQL de `harrys_app`. |
| **`T2`** (`Auditoria` + `Configuracion` + CLI + `NetArchTest`) | `feat/e1-f0-base-cli` | Modifica `Program.cs` (CLI + DI base) y depende directamente de `T1`. |
| **`T3`** (`Notifications` + `OutboxWorker`) | `feat/e1-f1-notifications` | Registra *worker* y servicios en `Program.cs`; pruebas `CONC-05` requieren PostgreSQL 18 en Docker. |
| **`T4` → `T5` → `T6` → `T7`** (`Auth` + `admin-cuentas` + ARCO) | `feat/e1-f2-auth-infra`, `feat/e1-f2-auth-registro`, `feat/e1-f2-auth-2fa`, `feat/e1-f2-admin-arco` | Cadena dependiente entre sí; toca `Program.cs`, cookies/middleware global, `HarrysDbContext` y pruebas de integración en PostgreSQL 18. |
| **`T8`** (`Schedule` base L–V) | `feat/e1-f3-schedule` | Registra `IEstadoTiendaService` en `Program.cs` y prueba `TIME-01` en PostgreSQL 18. |
| **`T9` → `T10`** (`Inventory` catálogo, imágenes, insumos y costeo) | `feat/e1-f4-catalogo-productos`, `feat/e1-f4-insumos-costeo` | `T10` extiende entidades/movimientos de `T9`; ambos tocan `Program.cs` y pruebas de integración. |
| **`T11`** (`Orders` base: ventas directas) | `feat/e1-f5-ventas-directas` | Depende de `Inventory` (`T9`–`T10`) y `Auth` (`T4`–`T6`); pruebas de concurrencia `CONC-03` y `CA-05`/`CA-08` en PostgreSQL 18. |
| **`T12`** (`Reports` base Dapper) | `feat/e1-f6-reportes-base` | Consulta tablas pobladas y consolidadas por `T1`–`T11`; registra endpoints en `Program.cs`. |
| **`T16`** (Convergencia: Nginx, Docker prod, CI y Cierre) | `feat/e1-f9-hardening-ci` | **Punto de convergencia obligatorio:** arranca únicamente cuando Carril A (`T1`–`T12`) y Carril B (`T13`–`T15`) ya están fusionados en `main`; modifica archivos calientes de infraestructura raíz y ejecuta todas las puertas de salida. |

### 5.2 Qué partes van en `git worktree` (Paralelo al Backend)

Se ejecutan en *worktrees* dedicados fuera del repositorio principal (`C:\Users\josem\Desktop\harrys-wt\<modulo>`), **en paralelo con Carril A (Backend)** pero **secuenciales entre sí** para no colisionar en el archivo caliente `frontend/src/app/`:

| Unidad | Carpeta Worktree | Rama | Cuándo se abre | Validación local sin colisionar con Docker |
| :--- | :--- | :--- | :--- | :--- |
| **`T13`** (Base UI Gipsy Claro, primitivas, cliente `fetch`+CSRF, stores, router lazy) | `C:\Users\josem\Desktop\harrys-wt\e1-ui-base` | `feat/e1-ui-base` | Desde el inicio (en paralelo con `T1`–`T3`), contra `origin/main`. | `npm run lint`, `npx vue-tsc --noEmit`, `npm run test` (`Vitest`), `npm run build` (sin levantar otro stack Docker). |
| **`T14`** (Vistas Tienda y Cuenta E1) | `C:\Users\josem\Desktop\harrys-wt\e1-ui-tienda` | `feat/e1-ui-tienda` | Tras fusionar `feat/e1-ui-base` (`T13`) a `main`; en paralelo con `T4`–`T8`. | Misma batería local + pruebas `FE-02`/`FE-04` con *mocks* alineados al contrato congelado `docs/api/`. |
| **`T15`** (Panel Administrativo E1 en *chunk* diferido) | `C:\Users\josem\Desktop\harrys-wt\e1-ui-admin` | `feat/e1-ui-admin` | Tras fusionar `feat/e1-ui-tienda` (`T14`) a `main`; en paralelo con `T9`–`T12`. | Misma batería local + verificación de separación del *chunk* `/admin/*`. |

> **Regla de no colisión:** Si en algún momento un cambio de `T13`–`T15` requiere instalar o actualizar dependencias (`package.json` / `package-lock.json`), debe solicitar autorización previa al usuario y coordinarse como único dueño de *lockfiles* antes de fusionar.

### 5.3 Flujo Operativo y Puntos de Parada

```mermaid
flowchart LR
  subgraph A["Carril A — Secuencial (repo principal Harry´S)"]
    direction LR
    T1["T1: Common + Data"] --> T2["T2: Auditoria + Config + CLI"]
    T2 --> T3["T3: Notifications + Outbox"]
    T3 --> T47["T4..T7: Auth + 2FA + ARCO"]
    T47 --> T8["T8: Schedule L-V"]
    T8 --> T910["T9..T10: Inventory + Costeo"]
    T910 --> T11["T11: Ventas Directas"]
    T11 --> T12["T12: Reports Dapper"]
  end

  subgraph B["Carril B — Paralelo por git worktree (harrys-wt/)"]
    direction LR
    T13["T13: e1-ui-base"] --> M1(("Merge main"))
    M1 --> T14["T14: e1-ui-tienda"]
    T14 --> M2(("Merge main"))
    M2 --> T15["T15: e1-ui-admin"]
  end

  T12 --> C(("Convergencia en main"))
  T15 --> C
  C --> T16["T16: Hardening Nginx/Docker/CI + Walkthrough"]
```

### 5.4 Protocolo de Parada y Aprobación (Aplica igual a Secuencial y a Worktree)

Al finalizar **cada unidad `T#`** (sea en rama secuencial o en un *worktree*), el flujo sigue obligatoriamente este ciclo y **se detiene antes de cualquier operación Git destructiva o de integración**:

1. **Implementación y verificación local:** se codifica la unidad, se ejecutan los checks y pruebas de esa unidad y se actualizan [`checklist-entrega-1-operar-2026-12-26.md`](../checklists/checklist-entrega-1-operar-2026-12-26.md) y [`task-entrega-1-operar-2026-12-26.md`](../tasks-large/task-entrega-1-operar-2026-12-26.md).
2. **Parada obligatoria y reporte al usuario:** el agente se detiene, reporta qué cambió, los resultados verificados de pruebas/checks, la línea de riesgo ODD y el mensaje de commit sugerido (Conventional Commits).
3. **Autorización explícita del usuario (`AGENTS.md` §3 y `worktrees-y-ramas.md` §5):** solo tras el visto bueno expreso se ejecutan `git commit`, `git push`, creación/merge de PR y, en el caso de *worktrees*, el `git rebase origin/main` previo al merge y la limpieza final (`git worktree remove` + `git worktree prune` + `git branch -d`).
4. **Avance a la siguiente unidad:** una vez cerrada e integrada la unidad (o aprobada explícitamente su continuación), se inicia la siguiente `T#` del carril correspondiente.

---

## 6. Estrategia de Verificación y Puertas de Salida de Entrega 1

La Entrega 1 solo se marca como **`Completado`** cuando pasan todas estas puertas en verde:

1. **Estáticos y arquitectura backend:** `dotnet format --verify-no-changes`, `dotnet build -warnaserror`, `NetArchTest` (ADP entre módulos Base y Dominio).
2. **Pruebas backend (`dotnet test` contra PostgreSQL 18 real):**
   - Unitarias: aritmética `DineroCentavos` (`checked`), costeo promedio ponderado `PAQUETE`/`MIX` (`DATA-01`), validación contraseñas/TOTP/OTP, evaluación horaria `America/Mexico_City` (`TIME-01`).
   - Integración: `CA-02` (DNS/MX, OTP, corrección, cancelación y purga 24–48 h con `FakeTimeProvider`), `CA-05` (anulación venta directa mismo día vs. `409` al día siguiente), `CA-08` (dispositivo confiable `__Host-harrys_device` y fallo SMTP no bloqueante), `DATA-02` (`harrys_app` sin `UPDATE`/`DELETE` en tablas inmutables).
   - Concurrencia: `CONC-03` (`Idempotency-Key` en ventas directas), `CONC-04` (consumo atómico de OTP/TOTP/tokens), `CONC-05` (`OutboxWorker` `SKIP LOCKED` y cascada de proveedores).
   - Seguridad: matriz `PS-01..PS-16`, `PS-18`, `PS-19`, `PS-24..PS-35`, `PS-38..PS-52`.
3. **Frontend (`npm run lint`, `npx vue-tsc --noEmit`, `npm run test`, `npm run build`):**
   - `ESLint` con `vue/no-v-html`, cero errores TS estricto, pruebas `Vitest` (`FE-02`, `FE-04`), verificación de *chunk* diferido `/admin/*`, cero desbordamiento horizontal a `360px` y contraste WCAG AA.
4. **Contenedores y cadena de suministro:** `dotnet list package --vulnerable --include-transitive`, `npm audit --audit-level=high`, `docker build` (API + Nginx/PWA) y `Trivy` sin vulnerabilidades `HIGH`/`CRITICAL` corregibles.
5. **Verificación independiente en unidades de alto riesgo:** Al cerrar cada unidad `T#` con riesgo ODD alto (`T1`–`T7`, `T9`–`T12`, `T16`), ejecutar verificación independiente sobre el commit/slice correspondiente antes de avanzar a la siguiente fase crítica.

---

## 7. Siguiente Paso

Revisar y aprobar este plan, las decisiones de frontera (§3) y la distribución de carriles secuencial/`git worktree` (§5). Tras la confirmación, iniciar **Carril A con `T1`** (y, si se desea paralelizar desde el inicio, abrir el worktree `C:\Users\josem\Desktop\harrys-wt\e1-ui-base` para **`T13`**) registrando cada avance en [`checklist-entrega-1-operar-2026-12-26.md`](../checklists/checklist-entrega-1-operar-2026-12-26.md) y [`task-entrega-1-operar-2026-12-26.md`](../tasks-large/task-entrega-1-operar-2026-12-26.md).
