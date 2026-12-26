> **Flujo ID:** `entrega-1-operar-2026-12-26` | **Estado:** `En progreso`  
> **Artefactos vinculados:** [Plan](../planes/plan-entrega-1-operar-2026-12-26.md) · [Checklist](../checklists/checklist-entrega-1-operar-2026-12-26.md) · [Task Large](../tasks-large/task-entrega-1-operar-2026-12-26.md) · Walkthrough *(pendiente al cierre en `../walkthroughs/walkthrough-entrega-1-operar-2026-12-26.md`)*

# Task Large (ODD) — Entrega 1: Operar (Harry´S)

- **Clasificación:** `Large` (multi-sesión, 16 unidades de trabajo en backend, frontend, base de datos e infraestructura; falla el *Resume test*).
- **Estrategia de ramas y worktrees ([`worktrees-y-ramas.md`](../../../.agents/rules/worktrees-y-ramas.md)):**
  - **Carril A (Secuencial en `Harry´S`):** `T1` → `T12` en ramas cortas secuenciales, y convergencia final `T16` tras integrar Carril A y Carril B en `main`.
  - **Carril B (Paralelo en `C:\Users\josem\Desktop\harrys-wt\<modulo>`):** `T13` (`e1-ui-base`) → `T14` (`e1-ui-tienda`) → `T15` (`e1-ui-admin`), paralelos al backend pero secuenciales entre sí para no colisionar en `frontend/src/app/`.
  - **Parada obligatoria:** toda unidad `T#` (secuencial o worktree) se detiene al pasar sus pruebas locales para esperar aprobación humana antes de `git commit`, `git push`, PR/merge o `git worktree remove`.

## Specs

- **S1:** Implementar el alcance íntegro de **Entrega 1: Operar** según `docs/alcance-harrys.md` (`v2.13`), excluyendo explícitamente funcionalidades de Entrega 2 (órdenes anticipadas, contingencias, *strikes*, PWA offline), Entrega 3 (fiado, puntos/canjes, remate, Playwright E2E) y Sección 4.
- **S2:** Seguir el stack congelado (`.NET 10`, EF Core 10, Npgsql, Dapper en `Reports`, Vue `3.5.47` + TS `6.0` + Pinia + Tailwind `4.3.5`), la arquitectura ADP (`Base -> Dominio -> Orders -> Reports`) y el contrato REST de `docs/api/paths/*.yaml`.
- **S3:** Garantizar aritmética monetaria exacta en centavos (`checked`, `MXN` con `Intl.NumberFormat('es-MX')`), evaluación temporal oficial en `America/Mexico_City`, concurrencia atómica (`lock_timeout=2s`, `FOR UPDATE`, `SKIP LOCKED`, `Idempotency-Key`) e inmutabilidad en `registro_auditoria` y `movimiento_inventario` (`harrys_app` sin `UPDATE`/`DELETE`).
- **S4:** Cumplir todos los controles de seguridad de Entrega 1 en `docs/politica-seguridad-harrys.md` (`PS-01`–`PS-19`, `PS-21` base, `PS-22`, `PS-24`–`PS-52`), incluyendo anti-enumeración `PS-13`, 2FA por dispositivo/TOTP, `PS-46` con TOTP del administrador, ARCO extensible (`IRestriccionBajaArco`) y endurecimiento Nginx/Docker/CI.
- **S5:** Construir el frontend E1 fiel a `DESIGN.md` (Modo claro Gipsy Danger), `docs/design/especificacion-pantallas.md`, baseline `360px` sin desbordamiento horizontal, WCAG AA, *lazy-loading* de `/admin/*` y `vue/no-v-html`.
- **S6:** Pasar todas las puertas de salida de Entrega 1 en `docs/plan-pruebas.md` §6 (`NetArchTest`, `CA-02`, `CA-05` E1, `CA-08` E1, `CONC-03`–`CONC-05`, `TIME-01`, `DATA-01`, `DATA-02`, `FE-02`, `FE-04`, auditorías de dependencias, `docker build` y `Trivy`) y cerrar con `walkthrough-entrega-1-operar-2026-12-26.md`.

## Tasks

| ID | Tarea | Modalidad / Rama | Specs | Ruta ODD | Riesgo | Estado | Commit |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| `T1` | `Common` + `HarrysDbContext` + migración inicial 28 tablas E1 + permisos `harrys_app` | Secuencial (`feat/e1-f0-data-base`) | `S1, S2, S3` | `inline` | Alto (`1, 4`) | `[x] Verificado (pendiente commit)` | — |
| `T2` | `Auditoria` + `Configuracion` + CLI (`seed-base`, `seed-demo`, `admin-bootstrap`, `admin-reset-totp`) + `NetArchTest` | Secuencial (`feat/e1-f0-base-cli`) | `S1, S2, S3` | `inline` | Alto (`1, 2`) | `[ ] Pendiente` | — |
| `T3` | `Notifications` + `MailKit` + cuota SMTP + `OutboxWorker` (`SKIP LOCKED`, purga P1/30d) + `CONC-05` | Secuencial (`feat/e1-f1-notifications`) | `S1, S3, S4` | `inline` | Alto (`4`) | `[ ] Pendiente` | — |
| `T4` | `Auth` infraestructura (Argon2id, Data Protection, DNS/MX, cookies `__Host-*`, CSRF, RBAC, RateLimiter) | Secuencial (`feat/e1-f2-auth-infra`) | `S2, S4` | `inline` | Alto (`2`) | `[ ] Pendiente` | — |
| `T5` | `Auth` registro, OTP, corrección/cancelación, `CleanupPendientesWorker` + `CA-02` | Secuencial (`feat/e1-f2-auth-registro`) | `S1, S3, S4` | `inline` | Alto (`2, 4`) | `[ ] Pendiente` | — |
| `T6` | `Auth` login, 2FA TOTP/dispositivos, recuperación, cambio clave/correo, perfil, `evento_seguridad` + `CONC-04`/`CA-08` | Secuencial (`feat/e1-f2-auth-2fa`) | `S1, S3, S4` | `inline` | Alto (`2, 4`) | `[ ] Pendiente` | — |
| `T7` | `admin-cuentas` (pendientes, reset clave/TOTP con `PS-46`) + flujo ARCO con `IRestriccionBajaArco` | Secuencial (`feat/e1-f2-admin-arco`) | `S1, S4` | `inline` | Alto (`1, 2`) | `[ ] Pendiente` | — |
| `T8` | `Schedule` base L–V (`horario_dia`, `ventana_entrega`, `estado-tienda`, bloqueo sáb/dom) + `TIME-01` | Secuencial (`feat/e1-f3-schedule`) | `S1, S2, S3` | `inline` | Ninguno | `[ ] Pendiente` | — |
| `T9` | `Inventory` catálogo público + CRUD categorías/productos + carga WebP `ImageSharp` (`PS-24`/`PS-25`) | Secuencial (`feat/e1-f4-catalogo-productos`) | `S1, S2, S4` | `inline` | Alto (`2`) | `[ ] Pendiente` | — |
| `T10` | `Inventory` insumos, vínculos XOR, entradas `PAQUETE`/`MIX` (`DATA-01`), preparaciones, ajustes, bajas, alertas y movimientos | Secuencial (`feat/e1-f4-insumos-costeo`) | `S1, S2, S3` | `inline` | Alto (`1, 4`) | `[ ] Pendiente` | — |
| `T11` | `Orders` base: ventas directas `CONTADO` (`Idempotency-Key`, lock ordenado, Base32) + anulación mismo día + `CONC-03`/`CA-05`/`CA-08` | Secuencial (`feat/e1-f5-ventas-directas`) | `S1, S2, S3` | `inline` | Alto (`1, 4`) | `[ ] Pendiente` | — |
| `T12` | `Reports` base en Dapper (`diario`, `periodo`, `rotacion`, `auditoria`) con allowlist `PS-18` | Secuencial (`feat/e1-f6-reportes-base`) | `S1, S2, S4` | `inline` | Alto (`2`) | `[ ] Pendiente` | — |
| `T13` | `frontend/` base: tokens `@theme` Gipsy Claro, primitivas UI, cliente `fetch`+CSRF, stores Pinia y router lazy `/admin/*` | Worktree (`harrys-wt\e1-ui-base` · `feat/e1-ui-base`) | `S2, S5` | `inline` | Ninguno | `[ ] Pendiente lint (autorizar parser TS en ESLint)` | — |
| `T14` | `frontend/` vistas Tienda y Cuenta E1 (`/`, `/login`, `/registro`, `/verificar-2fa`, recuperación, `/cuenta`) + `Vitest` (`FE-02`/`FE-04`) | Worktree (`harrys-wt\e1-ui-tienda` · `feat/e1-ui-tienda`) | `S1, S5` | `inline` | Ninguno | `[ ] Pendiente` | — |
| `T15` | `frontend/` vistas Admin E1 en *chunk* diferido (`venta-directa`, `inventario`, `horarios`, `configuracion`, `cuentas`, `finanzas`, `outbox`) + `Vitest` | Worktree (`harrys-wt\e1-ui-admin` · `feat/e1-ui-admin`) | `S1, S5` | `inline` | Ninguno | `[ ] Pendiente` | — |
| `T16` | Endurecimiento `nginx.conf`, `docker-compose.prod.yml`, `.github/workflows/ci.yml` (`postgres:18`, `docker build`, `Trivy`), puertas E1 y `walkthrough` | Secuencial de convergencia (`feat/e1-f9-hardening-ci`) | `S4, S6` | `inline` | Alto (`2, 5`) | `[ ] Pendiente` | — |

## Log

- **L1 (2026-12-26):** Solicitud original del usuario: *"crea un plan de implementacion pra la entrega 1 utilizando la rule workflow"*.
- **L2 (2026-12-26):** Relevamiento completo de fuentes de verdad `v2.13` (`docs/alcance-harrys.md`, `docs/plan-pruebas.md`, `docs/requisitos/`, `docs/api/`, `docs/modelado-de-datos/`, `docs/politica-seguridad-harrys.md`, `docs/design/`, `DESIGN.md`) y baseline real de `backend/`, `frontend/`, `database/`, `nginx/`, `docker-compose*.yml` y `.github/workflows/ci.yml`.
- **L3 (2026-12-26):** Creación de la estructura `docs/workflow/` (`README.md`, `planes/`, `checklists/`, `tasks-large/`) con `Flujo ID: entrega-1-operar-2026-12-26`, pendiente de aprobación del usuario para comenzar la Fase 0 (`T1`–`T2`).
- **L4 (2026-12-26):** Solicitud del usuario para especificar explícitamente qué unidades van en secuencia, cuáles en `git worktree`, su diagrama de carriles y el protocolo de parada y aprobación por unidad; actualizado en `plan`, `task-large` y `checklist`.
- **L5 (2026-12-26):** PR #5 mergeado en `main` (`d1b3593`). Ejecutados en paralelo `T1` (`feat/e1-f0-data-base`) y `T13` (`harrys-wt\e1-ui-base` · `feat/e1-ui-base`). `T1` completado, auditado en solo lectura (corregidos reserva *in-flight*, caché solo `2xx`, normalización de ruta y validación JSONB en `IdempotencyMiddleware`, más guarda `HasStarted` en `GlobalExceptionHandler`) y verificado en `Release -warnaserror`: `format` OK, **12/12 pruebas** contra PostgreSQL 18 (`ModelSnapshotSyncTests`, `DATA-02`, `IdempotencyMiddlewareTests`), 0 paquetes vulnerables. `T13` completado en código y pruebas (`typecheck` OK, **28/28 Vitest**, `build` OK con chunk lazy `AdminLayout` + 7 hijas, 0 `v-html`/hex/`any`), detenido únicamente en `npm run lint` por falta de parser TypeScript en `frontend/eslint.config.mjs` / `package.json`. Sin commits/push/installs pendientes de autorización humana.
