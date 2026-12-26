> **Flujo ID:** `entrega-1-operar-2026-12-26` | **Estado:** `En progreso`  
> **Artefactos vinculados:** [Plan](../planes/plan-entrega-1-operar-2026-12-26.md) · [Checklist](../checklists/checklist-entrega-1-operar-2026-12-26.md) · [Task Large](../tasks-large/task-entrega-1-operar-2026-12-26.md) · Walkthrough *(pendiente al cierre en `../walkthroughs/walkthrough-entrega-1-operar-2026-12-26.md`)*

# Checklist de Implementación — Entrega 1: Operar

Lista de verificación ejecutable por fases para la **Entrega 1: Operar** de **Harry´S**. Marcar cada ítem únicamente tras observar el resultado y sus pruebas en verde.

> **Regla de parada por unidad (`T#`):** Tanto en **Carril A (Secuencial: `T1`–`T12` y convergencia `T16`)** como en **Carril B (`git worktree`: `T13` → `T14` → `T15`)**, el flujo se detiene al concluir las pruebas locales de cada unidad para reportar resultados y esperar aprobación humana antes de ejecutar `git commit`, `git push`, PR/merge o `git worktree remove` (ver [Plan §5](../planes/plan-entrega-1-operar-2026-12-26.md#5-especificación-de-ejecución-secuencial-y-git-worktree)).

---

## Fase 0 — Cimientos de Datos, Base Transversal y Arquitectura (`T1`–`T2` · Secuencial)

- [ ] `T1` — Implementar `DineroCentavos` (`long` con aritmética `checked`, `PS-17`), helper `ZonaHorariaMx` sobre `TimeProvider` (`America/Mexico_City`) y mapeo `ProblemDetails` con códigos de error canónicos.
- [ ] `T1` — Implementar `IdempotencyMiddleware` respaldado en `clave_idempotencia` (`Idempotency-Key`).
- [ ] `T1` — Configurar `HarrysDbContext` (EF Core 10 + Npgsql) y configuraciones Fluent API de las 28 tablas de E1 (constraints `ux_usuario_admin_unico`, `ck_config_singleton`, `ck_producto_stock`, `ck_codigo_verif_*`, XOR en `producto_insumo` y `movimiento_inventario`, columnas `stock_remate*` en `0`).
- [ ] `T1` — Generar migración inicial EF Core incluyendo `REVOKE UPDATE, DELETE` a `harrys_app` sobre `registro_auditoria` y `movimiento_inventario` (`DATA-02`).
- [ ] `T2` — Implementar `IAuditoriaService` (escritura inmutable) y módulo `Configuracion` (`GET/PATCH /admin/configuracion`, `POST /admin/configuracion/restablecer`, `RF-30`–`RF-33`, `RF-39`, `RF-122`).
- [ ] `T2` — Implementar comandos CLI en `Program.cs`: `seed-base`, `seed-demo`, `admin-bootstrap`, `admin-reset-totp`.
- [ ] `T2` — Añadir pruebas `NetArchTest` validando ADP (`Base` sin dependencias a `Dominio`, `Reports -> Orders -> Dominio -> Base`) y prueba `DATA-02` contra PostgreSQL 18.

## Fase 1 — Notificaciones Base y `OutboxWorker` (`T3` · Secuencial)

- [ ] `T3` — Implementar `IEmailSender` sobre `MailKit` con validación anti-CR/LF (`PS-19`) y STARTTLS obligatorio en producción (`PS-31`).
- [ ] `T3` — Implementar control de cuota/cascada SMTP (`email_proveedor_uso`) con alerta al 80% y techo 40% anónimos (`PS-34`).
- [ ] `T3` — Implementar encolado transaccional en `email_outbox`, `aviso_in_app`, `GET /avisos` y `GET /admin/avisos/outbox` (`RF-107`–`RF-111`).
- [ ] `T3` — Implementar `OutboxWorker` con `FOR UPDATE SKIP LOCKED`, purga inmediata P1 (`PS-49`) y retención de 30 días.
- [ ] `T3` — Verificar prueba `CONC-05` (concurrencia `SKIP LOCKED` y cascada de proveedores SMTP).

## Fase 2 — Seguridad, Autenticación, 2FA TOTP/Dispositivos y ARCO (`T4`–`T7` · Secuencial)

- [ ] `T4` — Implementar hashing `Argon2id` (`19 MiB / t=2 / p=1`), comparación en tiempo constante (`PS-08`), diccionario de 10 000 contraseñas comunes y política de longitudes (`CLIENTE` 8–128, `ADMIN` ≥16 + `debe_cambiar_password=true`).
- [ ] `T4` — Configurar Data Protection cifrado con certificado en `/app/keys` (`PS-45`), `IDnsMxValidator` (`DnsClient`), cookies `__Host-harrys_session`, `__Host-harrys_2fa`, `__Host-harrys_device` (`PS-01`–`PS-04`) y fallo de arranque en `Production` si `AUTH__COOKIE_SECURE=false`.
- [ ] `T4` — Implementar `GET /csrf`, validación `X-CSRF-TOKEN` + `Origin` estricto (`PS-15`), `FallbackPolicy` + `AdminOnly` + anti-IDOR `404` (`PS-16`) y `RateLimiter` (`PS-33`).
- [ ] `T5` — Implementar `GET /aviso-privacidad`, `POST /registro`, `POST /verificar-otp`, `POST /registro/reenviar-otp`, `POST /registro/corregir-correo`, `DELETE /registro/cancelar` respetando contrato anti-enumeración `PS-13` y consumo atómico `PS-52`.
- [ ] `T5` — Implementar `CleanupPendientesWorker` (purga automática 24–48 h) y verificar prueba de integración `CA-02` con `FakeTimeProvider`.
- [ ] `T6` — Implementar `POST /login`, `POST /segundo-factor`, `POST /logout`, `POST /totp/{configurar,activar,desactivar}`, `GET/DELETE /dispositivos`, `POST /recuperar-password`, `POST /restablecer-password`, `POST /cambiar-password`, `POST /cambiar-correo`, `POST /confirmar-correo`, `GET /perfil`.
- [ ] `T6` — Implementar registro en `evento_seguridad` y alerta administrativa ante ≥10 fallos 2FA/h (`PS-47`), precedencia `PS-39 > PS-14` para `ADMIN` y reautenticación `PS-51`.
- [ ] `T6` — Verificar pruebas `CONC-04` (consumo atómico OTP/TOTP/tokens) y `CA-08` (login con `__Host-harrys_device` sin segundo factor).
- [ ] `T7` — Implementar `GET /admin/cuentas`, `PATCH /{id}/corregir-correo`, `DELETE /{id}/pendiente`, `POST /{id}/restablecer-password` y `POST /{id}/reiniciar-totp` (verificación presencial + motivo obligatorio + TOTP propio del admin sin loguearlo, `PS-46`).
- [ ] `T7` — Implementar `POST /arco/solicitar`, `GET /admin/cuentas/arco` y `POST /admin/cuentas/arco/{solicitudId}/resolver` con interfaz `IRestriccionBajaArco`, purga física (`PS-28`) y correo de confirmación ARCO.

## Fase 3 — Horarios Base L–V (`T8` · Secuencial)

- [ ] `T8` — Implementar `GET /admin/horarios` y `PUT /admin/horarios/semana` sobre `horario_dia` (`1..5`) y `ventana_entrega`.
- [ ] `T8` — Implementar evaluación de estado de tienda (`Abierta` / `Fuera de horario` / `Cerrada`, bloqueo sáb/dom `RN-04`, `RN-05`, `RF-38`) y verificar prueba `TIME-01`.

## Fase 4 — Catálogo Público, Inventario y Costeo (`T9`–`T10` · Secuencial)

- [ ] `T9` — Implementar `GET /catalogo` (solo stock regular, `es_remate = false`), `GET /catalogo/estado-tienda` y `GET /catalogo/datos-bancarios`.
- [ ] `T9` — Implementar CRUD de categorías y productos (`/admin/inventario/categorias`, `/productos`) y `PUT /productos/{id}/imagen` con `ImageSharp` (≤3 MB, ≤4096×4096, conversión WebP, eliminación EXIF, nombre UUID, `PS-24`/`PS-25`).
- [ ] `T10` — Implementar CRUD de insumos (`/admin/inventario/insumos`) y vínculos `GET/PUT /productos/{id}/insumos` (XOR `cantidad_por_unidad` vs `rendimiento_estimado`).
- [ ] `T10` — Implementar `POST /entradas` (`PAQUETE` y `MIX` con costo promedio ponderado exacto `DATA-01`), `POST /preparaciones` (productos del día sin insignia pública), `POST /ajustes`, `POST /bajas` (merma/autoconsumo), `GET /alertas-stock` y `GET /movimientos`.
- [ ] `T10` — Verificar pruebas unitarias e integración de costeo promedio ponderado, `PAQUETE`/`MIX` y stock libre.

## Fase 5 — Ventas Directas Presenciales (`T11` · Secuencial)

- [ ] `T11` — Implementar generador de código corto Base32 de 6 caracteres (`RN-23`) y persistencia de `orden`, `orden_linea` y `pago`.
- [ ] `T11` — Implementar `POST /admin/ventas-directas` (`Idempotency-Key`, cuenta verificada o público general, solo `CONTADO`, sin tope de 5 unidades, lock `producto (id ASC) FOR UPDATE` con `lock_timeout=2s`, congelamiento de precios y COGS).
- [ ] `T11` — Implementar `POST /admin/ventas-directas/{ordenId}/anular` (solo mismo día en `America/Mexico_City`, `409 FUERA_DE_VENTANA_MISMO_DIA` al día siguiente).
- [ ] `T11` — Verificar pruebas `CONC-03` (`Idempotency-Key`), `CA-05` (anulación mismo día vs. día siguiente) y `CA-08` (fallo de `FakeEmailSender` no bloquea venta directa).

## Fase 6 — Reportes Base y Bitácora (`T12` · Secuencial)

- [ ] `T12` — Implementar consultas Dapper con allowlist estricta (`PS-18`): `GET /admin/reportes/diario`, `GET /admin/reportes/periodo` (`Total recaudado`, `COGS`, `Ganancia neta base`, `Pérdida por merma` aparte), `GET /admin/reportes/rotacion` y `GET /admin/reportes/auditoria`.
- [ ] `T12` — Verificar pruebas de integración de reportes financieros con datos reales en centavos y validación de filtros permitidos.

## Fase 7 — Frontend Base, Sistema de Diseño Gipsy Claro y Vistas Tienda (`T13`–`T14` · Worktree)

- [ ] `T13` — Configurar tokens `@theme` en `frontend/src/app/style.css` según [`DESIGN.md`](../../../DESIGN.md) y `.impeccable/design.json` (Modo claro Gipsy Danger, doble tinta AA sobre hueso `#f4f0e5`, fuentes oficiales).
- [ ] `T13` — Implementar primitivas compartidas (`BaseButton`, `ArmorPlate`, `StatusTag`, `SearchInput`, `PowerMeter`, `AppShell`), `shared/api/client.ts` (`fetch` + `X-CSRF-TOKEN` + `ProblemDetails`), utilidades `MXN`, stores Pinia y router con *lazy-loading* de `/admin/*`.
- [ ] `T14` — Implementar vistas públicas y de cuenta E1: `/` (catálogo lectura, filtros, búsqueda, estado tienda, punto fijo, datos bancarios), `/login`, `/registro` (OTP completo: reenvío, corregir correo, cancelar), `/verificar-2fa`, recuperación de contraseña y `/cuenta` (perfil, TOTP, dispositivos, cambio clave/correo, aviso privacidad y ARCO).
- [ ] `T14` — Verificar `Vitest` (`FE-02`, `FE-04`), cero `v-html` (`PS-22`), contraste WCAG AA y cero desbordamiento horizontal a `360px`.

## Fase 8 — Panel Administrativo Frontend E1 (`T15` · Worktree)

- [ ] `T15` — Implementar vistas administrativas en *chunk* diferido: `/admin/venta-directa` (con descarte local `RF-69` y anulación mismo día), `/admin/inventario` (sin remate), `/admin/horarios` (L–V base), `/admin/configuracion` (incl. restablecer fábrica), `/admin/cuentas` (pendientes, reset clave/TOTP con TOTP admin, ARCO), `/admin/finanzas` y monitor `email_outbox`.
- [ ] `T15` — Verificar pruebas `Vitest` del panel administrativo y comprobación de separación de *bundle* (`/admin/*` diferido).

## Fase 9 — Endurecimiento Operativo, CI/CD y Cierre (`T16` · Secuencial de convergencia)

- [ ] `T16` — Endurecer `nginx/nginx.conf` (CSP base con `base-uri 'none'`, `worker-src 'self'`, `manifest-src 'self'`, `object-src 'none'`, `Permissions-Policy`, TLS/HSTS `PS-35`/`PS-36` y `burst=30`/`100`).
- [ ] `T16` — Endurecer `docker-compose.prod.yml` (`/run/secrets/*` `PS-30`, `/app/keys` cert `PS-45`, `/app/media` con `noexec` `PS-25`, `mem_limit` `RNF-47`).
- [ ] `T16` — Actualizar `.github/workflows/ci.yml` agregando servicio `postgres:18-alpine`, `docker build` y escaneo `Trivy` (`PS-50`).
- [ ] `T16` — Ejecutar todas las puertas de salida de E1 (`format`, `build -warnaserror`, `test`, `lint`, `vue-tsc`, `Vitest`, `npm run build`, `dotnet list package --vulnerable`, `npm audit`, `docker build`, `Trivy`).
- [ ] `T16` — Crear `docs/workflow/walkthroughs/walkthrough-entrega-1-operar-2026-12-26.md`, marcar el flujo como `Completado` y actualizar [`docs/workflow/README.md`](../README.md).
