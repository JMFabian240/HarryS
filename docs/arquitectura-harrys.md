# **Arquitectura de Software y Estructura del Proyecto**

Harry'S — Tienda Estudiantil Universitaria (Web App + PWA)

> **Estado:** versión 3.7 (2026-12-25), alineada con el Documento de Alcance v2.13 (`alcance-harrys.md`), el Stack Tecnológico v1.7 (`stack-tecnologico-harrys.md`), la Política de Seguridad v1.2 (`politica-seguridad-harrys.md`) y la metodología ICONIX Pragmático. Los cambios de las versiones 3.0 a 3.6 se detallan en el [Registro de cambios de esta versión](#registro-de-cambios-de-esta-versión-2026-12-16).

Se adopta un **monolito modular organizado en tres capas lógicas, con comunicación cliente-servidor mediante una API REST pura desplegada en un servidor único contenedorizado (Docker Compose + Nginx; PC local en etapa inicial y VPS Linux en producción). La capa de presentación es una única aplicación Web App + PWA en Vue 3 y TypeScript servida bajo el mismo origen en Nginx (`/`), utilizando *lazy-loading* para las rutas administrativas (`/admin/*`), estilizada con Tailwind CSS 4 e iconografía `lucide-vue-next`, y con caché offline de consulta gestionada por Workbox. El backend opera en ASP.NET Core 10 LTS (C# 14) con procesamiento en segundo plano nativo (`BackgroundService` + `PeriodicTimer`), envío de correos transaccionales vía Brevo SMTP (patrón Outbox) y persistencia en PostgreSQL 18 mediante EF Core 10 y Dapper (solo para reportes COGS).**

Esta organización está dimensionada para **1 desarrollador en 6 semanas** (3 entregas incrementales: *Operar, Ordenar y Fidelizar*), evitando infraestructura redundante (sin Redis, sin Celery/Hangfire y sin microservicios). Todos los módulos se ejecutan dentro de un único proceso `.NET 10` compartiendo una sola base de datos bajo la zona horaria oficial **America/Mexico_City** (persistiendo marcas temporales en **UTC**).

## **Las tres capas**

| Capa | Tecnología | Responsabilidad |
| :---- | :---- | :---- |
| **Presentación (PWA)** | Vue 3.5 + TypeScript `strict` + Pinia + Vue Router + Tailwind CSS 4 + `vite-plugin-pwa` (Workbox) + `lucide-vue-next` | **Portal de Clientes y Visitantes (`/`):** catálogo público por categorías, etiquetas de **Remate**, estado en vivo de la tienda (*Abierta*, *Fuera de horario (Solo pedidos)*, *Cerrada / Modo consulta*), registro con OTP, carrito (combinando líneas Regular y Remate hasta el tope configurable, 5 uds por defecto), órdenes anticipadas, canjes, avisos *in-app*, datos bancarios/punto fijo, perfil, solicitudes ARCO y **modo offline de consulta** (catálogo y códigos cortos con marca de tiempo *"Actualizado el [fecha y hora]"*). **Panel Administrativo (`/admin/*`, carga diferida):** CRUD de catálogo/categorías/insumos/recompensas, entradas por paquete y *mix*, remates, mermas/autoconsumo, ajustes físicos, ventas directas presenciales, cobros/ediciones/sustituciones/reversas del mismo día, gestión de cuentas/ARCO/*strikes*/fiados, configuración L–V, bitácora y reportes financieros. |
| **Negocio y Tareas de Fondo** | ASP.NET Core 10 LTS (C# 14) + FluentValidation + Argon2id + MailKit (cadena de proveedores SMTP, Brevo primario) + DnsClient + ImageSharp + `BackgroundService` | Exponer la API REST pura (`/api/v1/`), autenticar sesiones con cookies `HttpOnly` + CSRF, validar permisos RBAC y propiedad anti-IDOR, aplicar `RateLimiter` nativo, ejecutar lógica pura con `decimal` nativo de 128 bits (COGS promedio ponderado, remates $2 \times 1$, aritmética de sobrantes/puntos negativos, clasificación determinista de ventanas L–V y máquinas de estado), procesar la cola `email_outbox` hacia **Brevo SMTP** cada 15–30 s y ejecutar tareas horarias en `America/Mexico_City` (apertura/cierre, expiración `15 min` tras ventanas intermedias / `1–2 h` post-cierre en la última ventana y depuración de cuentas no verificadas tras 24–48 h). |
| **Datos** | PostgreSQL 18.7 + EF Core 10 (`Npgsql`) + Dapper (solo `reports`) | Fuente única de verdad mediante migraciones EF Core. Garantizar transacciones ACID, jerarquía determinista de bloqueos (`SELECT ... FOR UPDATE` con `lock_timeout` / `SKIP LOCKED`), integridad contable (`NUMERIC(10,2)`, precios/COGS congelados por línea, *soft delete* sin borrado físico), almacenamiento de sesiones persistidas, cola `email_outbox` y bitácora inmutable de auditoría (`registro_auditoria` de solo inserción para `harrys_app`). |

**Nota sobre dependencias y versiones:** El catálogo exacto de librerías, versiones bloqueadas, contenedores y exclusiones tecnológicas se documenta en `stack-tecnologico-harrys.md` (v1.7), mientras que las versiones ejecutables residen en `backend/Directory.Packages.props`, `frontend/package.json` y `frontend/package-lock.json`.

# **Vistas Gráficas de la Arquitectura**

## **1. Diagrama de Contenedores (Vista C4 — Mermaid)**

```mermaid
flowchart TB
    subgraph Clientes["Clientes (Navegador Web / Móvil PWA)"]
        Visitante["Visitante / Cliente Verificado<br/>PWA / (Catálogo, Carrito, Códigos Cortos,<br/>Avisos In-App, Caché Offline Workbox)"]
        Admin["Administrador Único<br/>PWA /admin/* (Lazy-Loaded: Inventario,<br/>Ventas Directas, Cobros, Fiados, Reportes)"]
    end

    subgraph SRV["Servidor Único Contenedorizado (Docker Compose — Puertos 80/443)"]
        Nginx["Contenedor Nginx 1.28<br/>Proxy Inverso + TLS 1.2/1.3 + Rate Limit<br/>Sirve Build Vue PWA / y /media/productos/"]
        Api["Contenedor ASP.NET Core 10 LTS<br/>API REST /api/v1/ + BackgroundService<br/>(Outbox Worker + Scheduler America/Mexico_City)"]
        PG[("Contenedor PostgreSQL 18<br/>BD Relacional + ACID + FOR UPDATE<br/>+ Sesiones + email_outbox")]
        Media[("Volumen Persistente<br/>/app/media/productos/")]
    end

    Brevo["Proveedores SMTP en cascada<br/>(Brevo → Mailjet → Mailtrap → Mailgun → Resend)<br/>Correos OTP y Avisos Críticos"]
    DNS["Servidores DNS Públicos<br/>(Validación Registros MX en Registro)"]

    Visitante -->|HTTPS /| Nginx
    Admin -->|HTTPS /admin/*| Nginx

    Nginx -->|Estáticos PWA y Fotos| Media
    Nginx -->|/api/v1/| Api

    Api --> PG
    Api -->|Escribe fotos saneadas| Media
    Api -->|Consulta MX| DNS
    Api -->|Outbox Worker SMTP| Brevo
```

## **2. Diagrama de Componentes General (3 Capas — UML 2.5 / PlantUML)**

```plantuml
@startuml
skinparam componentStyle uml2
top to bottom direction

package "Capa de Presentación (SPA + PWA Única en Vue 3 + TypeScript)" as L1 {
    package "Módulo Público y Cliente (/)" as FE_PUB {
        component "Router + Guards + Pinia" as RTR
        component "Vistas Cliente\n(Catálogo, Remate, Carrito, Órdenes,\nCanjes, Perfil, ARCO, Avisos In-App)" as V_CLI
        component "Workbox Service Worker\n(Caché Offline Catálogo + Códigos Cortos)" as SW
        RTR --> V_CLI
        V_CLI --> SW
    }
    package "Módulo Administrativo (/admin/* Lazy-Loaded)" as FE_ADM {
        component "Vistas Admin\n(Inventario/Insumos, Venta Directa, Entregas/Cobros,\nFiados, Strikes, Recompensas, Horarios, Reportes)" as V_ADM
    }
    component "Núcleo Compartido (shared/)\nCliente HTTP fetch (Cookies + CSRF) + UI Tailwind" as FE_API

    RTR ..> V_ADM : lazy import()
    V_CLI --> FE_API
    V_ADM --> FE_API
}

component "Nginx Reverse Proxy\n(TLS 1.2/1.3, /, /api/v1/, /media/)" as NGX

package "Capa de Negocio (Monolito Modular ASP.NET Core 10 LTS)" as L2 {
    component "API Endpoints (/api/v1/)\n+ Cookies Auth + CSRF + RBAC/Anti-IDOR + RateLimiter" as API

    package "Módulos de Dominio (src/Modules/)" as DOM {
        component "Reports\n(Reportes Dapper: Diario, COGS,\nMerma, Recompensas, Incobrables)" as REP
        component "Loyalty\n(Puntos, Sobrantes, Saldo Negativo,\nRecompensas y Canjes)" as LOY
        component "Fiado\n(Límite MXN, Liquidación,\nReversa Mismo Día, Condonación)" as FIA
        component "Orders\n(Venta Directa, Compra/Apartado/Pedido,\nPrecios Congelados, Edición, Rescate)" as ORD
        component "Strikes\n(Contadores Independientes,\nRehabilitación y Reinicio Semestral)" as STR
        component "Schedule\n(Horarios L-V, Ventanas, Corte,\nInhábiles y Pausa de Emergencia)" as SCH
        component "Inventory\n(Catálogo, Stock por Movimientos,\nCOGS Promedio, Insumos, Remate, Merma)" as INV
    }

    package "Módulos Base (sin dependencias hacia dominio)" as CORE {
        component "Auth\n(Registro DNS/MX + OTP, Login,\nContraseñas, Sesiones, ARCO)" as AUTH
        component "Notifications\n(Avisos In-App + email_outbox)" as NOTIF
        component "Auditoria\n(RegistroAuditoria Inmutable)" as AUD
        component "Configuracion\n(Parámetros Globales, Datos Bancarios,\nPunto Fijo, Tasa Puntos)" as CFG
        interface "IEmailSender / IDnsMxValidator / TimeProvider" as EXT
    }

    API --> AUTH
    API --> CFG
    API --> INV
    API --> SCH
    API --> ORD
    API --> STR
    API --> FIA
    API --> LOY
    API --> REP
    API --> NOTIF

    ORD --> SCH : valida ventana, corte, cupo y destino de reprogramación
    ORD --> STR : valida bloqueos y suma rehabilitación
    ORD --> INV : reserva / descuenta / libera stock
    ORD --> FIA : registra o revierte fiado
    ORD --> LOY : acredita / revierte puntos y sobrantes
    ORD --> NOTIF : encola correo en email_outbox
    ORD --> AUD : audita edición / reversa / rescate

    LOY --> INV : reserva stock regular (nunca remate)
    LOY --> SCH : valida ventana (sin consumir cupo)
    LOY --> NOTIF : saldo negativo
    FIA --> NOTIF : alta / liquidación / condonación
    SCH --> NOTIF : pausas / inhábiles / reprogramación
    AUTH --> EXT : DNS/MX + reloj
}

component "Infrastructure: BackgroundService\n(OutboxWorker 15-30s +\nScheduleCron America/Mexico_City)" as BG

BG --> NOTIF : consume email_outbox (SKIP LOCKED)
BG --> EXT : envía vía MailKit (cadena de proveedores SMTP)
BG --> ORD : expiración 1-2h post-cierre
BG --> AUTH : depuración 24-48h y contenido de correos

package "Capa de Datos e Infraestructura" as L3 {
    database "PostgreSQL 18\nEF Core 10 + Dapper (Reports)\nACID + FOR UPDATE (lock_timeout)/SKIP LOCKED" as PG
    folder "Volumen Persistente\n/app/media/productos/" as MED
    component "Proveedores SMTP en cascada\n(Brevo → Mailjet → Mailtrap → Mailgun → Resend;\nMailpit en Dev)" as SMTP

    FE_API --> NGX : HTTPS JSON
    NGX --> API : Proxy HTTP interno
    NGX ..> MED : Sirve imágenes estáticas

    DOM --> PG
    CORE --> PG
    INV --> MED : escribe fotos saneadas (ImageSharp)
    EXT --> SMTP : STARTTLS :587
}
@enduml
```

## **3. Diagrama de Secuencia: Confirmación Concurrente de Orden y Procesamiento del Outbox (UML 2.5 / PlantUML)**

```plantuml
@startuml
actor "Cliente Verificado" as C
participant "PWA Vue 3\n(CarritoView.vue)" as FE
participant "OrdersController\n(/api/v1/orders)" as API
participant "OrdersService\n(Control ICONIX)" as SVC
database "PostgreSQL 18" as PG
participant "OutboxWorker\n(BackgroundService)" as BG
participant "Proveedores SMTP\n(Brevo → ... → Resend)" as BRV

C -> FE : Confirma orden (líneas Regular y/o Remate)
FE -> API : POST /api/v1/orders {ventana_id, items}\n(Cookie Sesión + X-CSRF-TOKEN + Idempotency-Key)
API -> SVC : ConfirmOrderAsync(userId, dto)

SVC -> PG : BEGIN TRANSACTION (ReadCommitted)
SVC -> PG : SET LOCAL lock_timeout='2s'; SELECT ... FOR UPDATE\nOrden: cliente -> ventana_entrega -> productos (ORDER BY id ASC)

alt Validaciones OK (Verificado, <= max_ordenes_activas, <= max_unidades_por_producto, ventana abierta antes de corte, cupo OK, sin strike en modalidad, stock libre >= solicitado, o cupo bajo demanda disponible)
    SVC -> SVC : Clasifica determinísticamente (Compra | Apartado | Pedido)\nAplica LinePricingStrategy (Regular / Remate / 2x1)\nCongela precio, promo, COGS promedio y tasa de puntos
    SVC -> PG : INSERT orden + orden_lineas + pago (Pendiente)
    alt Línea con stock físico
        SVC -> PG : INSERT movimiento_inventario (RESERVA) y actualiza stock_reservado
    else Pedido bajo demanda (producto del día)
        SVC -> PG : UPDATE cupo_demanda_dia (producto, fecha)\nSin reservar stock físico de hoy
    end
    SVC -> PG : COMMIT
    SVC --> API : 201 Created (orden_id, codigo_corto, modalidad, total_centavos, gracia_hasta)
    API --> FE : 201 Created
else Conflicto de stock, cupo, corte o strike
    SVC -> PG : ROLLBACK
    SVC --> API : 409 Conflict (STOCK_INSUFICIENTE | CUPO_LLENO | MODALIDAD_BLOQUEADA | FUERA_DE_CORTE)
    API --> FE : 409 Conflict
end

... cada 15-30 segundos (asíncrono; la confirmación de orden no envía correo, el worker procesa OTP, avisos y fiado) ...
BG -> PG : SELECT ... FROM email_outbox WHERE estado='PENDIENTE' AND proximo_intento_en <= NOW()\nORDER BY prioridad, creado_en FOR UPDATE SKIP LOCKED LIMIT 20
BG -> BRV : Envía por el primer proveedor de la cadena con cuota disponible (MailKit STARTTLS)
alt Envío exitoso
    BG -> PG : UPDATE email_outbox SET estado='ENVIADO', email_proveedor_uso_id=..., enviado_en=NOW()
    BG -> PG : UPDATE email_proveedor_uso SET enviados=enviados+1
else Cuota agotada en todos los proveedores
    BG -> PG : UPDATE email_outbox SET proximo_intento_en=<reinicio de cuota más cercano> (sin consumir intentos)
else Falla temporal del proveedor
    BG -> PG : UPDATE email_outbox SET intentos=intentos+1, proximo_intento_en=... (la orden nunca se afectó)
    BG -> PG : Al agotar 5 intentos: estado='FALLIDO'; si expira antes: estado='EXPIRADO'
end
@enduml
```

## **4. Diagrama de Secuencia: Anulación y Reversas del Mismo Día (UML 2.5 / PlantUML)**

```plantuml
@startuml
actor "Administrador" as A
participant "PWA Admin" as FE
participant "ReversasService\n(Orders)" as ORD
participant "LoyaltyService" as LOY
database "PostgreSQL 18" as PG
participant "OutboxWorker -> Brevo" as BRV

A -> FE : Anula o revierte + motivo
FE -> ORD : POST (ruta según el caso, ver 5.3)
ORD -> PG : BEGIN TRANSACTION
ORD -> PG : LOCK usuario -> orden/canje -> productos (ORDER BY id ASC)

alt Fecha operativa != hoy (America/Mexico_City)
    ORD -> PG : ROLLBACK
    ORD --> FE : 409 Conflict (FUERA_DE_VENTANA_MISMO_DIA)
else (a) Anular venta directa
    ORD -> PG : orden=ANULADA, pago=REVERTIDO\nDevuelve stock
else (b) Revertir entrega/cobro de orden
    ORD -> PG : orden=CONFIRMADA, pago=PENDIENTE (quita adeudo si era fiado)\nReserva stock de nuevo; marca revertida (sin strike al expirar)
else (c) Revertir liquidación de fiado
    ORD -> PG : pago=FIADO (la orden sigue ENTREGADA)\nRestaura adeudo; sin movimiento de stock
else (d) Revertir canje entregado
    ORD -> LOY : RevertirCanjeAsync(tx, canjeId)
    LOY -> PG : canje=REVERTIDO, devuelve puntos y stock regular
end

opt Casos (a), (b) y (c): había puntos o rehabilitación acreditados
    ORD -> PG : Revierte progreso de strikes
    ORD -> LOY : RevertirPuntosAsync(tx, userId, montoElegible, tasaCongelada)
    LOY -> PG : INSERT movimiento_puntos (REVERSA_ANULACION)
    opt Saldo resultante < 0
        LOY -> PG : INSERT email_outbox (ESTATUS_PUNTOS_NEGATIVOS)
    end
end

ORD -> PG : INSERT registro_auditoria (solo identificadores + motivo)
ORD -> PG : COMMIT
ORD --> FE : 200 OK

... En segundo plano ...
BRV -> PG : Consume email_outbox
@enduml
```

# **Modelo de Datos y Persistencia**

La persistencia se ejecuta en **PostgreSQL 18.7** utilizando **EF Core 10 y sus migraciones (`dotnet ef migrations`) como única fuente de verdad del esquema**. Todas las entidades y configuraciones *Fluent API* (`IEntityTypeConfiguration<T>`) definen tablas, tipos `NUMERIC(10,2)`, índices únicos, índices parciales y restricciones `CHECK`.

La carga inicial (primer `ADMIN`, parámetros globales, horario base L–V, categorías iniciales y datos de demostración locales) se ejecuta mediante comandos CLI integrados en el ejecutable (`dotnet run -- seed-base` y `dotnet run -- seed-demo`); los comandos `admin-bootstrap` y `admin-reset-totp` gestionan el arranque y el reinicio del TOTP del `ADMIN`. La carpeta `database/` se conserva únicamente como respaldo documental DDL generado desde las migraciones:

```text
database/
├── 01_esquema.sql          Referencia documental DDL exportada con dotnet ef migrations script
└── 02_seed_referencia.sql  Respaldo documental de datos iniciales base
```

### **Responsabilidades de los archivos SQL de referencia (`database/`)**

| Archivo SQL | Contenido y Propósito |
| :---- | :---- |
| `01_esquema.sql` | Script DDL (*Data Definition Language*) de referencia documental del esquema completo (no reemplaza a las migraciones de EF Core). |
| `02_seed_referencia.sql` | Respaldo documental de la configuración base y categorías iniciales equivalente a `seed-base`. |

## **1. Entidades Nucleares**

La arquitectura define **12 agregados nucleares de dominio** (~30 tablas relacionales) derivados directamente de `RN-01` a `RN-27`:

| Entidad / Agregado | Módulo | Descripción |
| :---- | :---- | :---- |
| **EventoSeguridad** | `Auth` | `evento_seguridad` (`cuenta_acceso_id` opcional o *hash* del identificador, `tipo`, *hash* de la IP, `creado_en`): fuente consultable de los contadores de bloqueo (PS-07), los avisos (PS-47) y el techo de correos de flujos anónimos (PS-34); conserva historial sin PII tras baja ARCO (`0..1`) y se depura a los 30 días. |
| **DispositivoVerificado, CredencialTOTP y Sesion2FA** | `Auth` | `dispositivo_verificado` (`cuenta_acceso_id`, *hash* del *token* del dispositivo, nombre descriptivo, `creado_en`, `ultimo_uso_en`, `expira_en`, `revocado_en`), `credencial_totp` (`cuenta_acceso_id` único `0..1`, `totp_secreto_cifrado` con Data Protection, `totp_activo` y `totp_ultimo_paso` para evitar reutilización), `codigo_recuperacion_totp` (colgado de `credencial_totp` con *hashes* de un solo uso) y `sesion_2fa` (sesión parcial del segundo factor en PostgreSQL por PS-44, al no usar Redis). Los códigos de dispositivo por correo se guardan como *hash* con expiración en `codigo_verificacion` (ADR-12). |
| **Usuario, CuentaAcceso, Cliente, Sesion y SolicitudARCO** | `Auth` | Separación en 3FN de identidad y acceso: `usuario` (identidad base y rol cerrado `CLIENTE`/`ADMIN`, con único `ADMIN` garantizado mediante índice único parcial `ux_usuario_admin_unico` sobre `rol` con `WHERE rol = 'ADMIN'`, creado solo por `ADMIN_SEED__*`), `cuenta_acceso` (`username`, `email` y `telefono` únicos, *hash* **Argon2id**, `correo_verificado`, `verificacion_expira_en`, `debe_cambiar_password`, aceptación LFPDPPP; vinculada a `codigo_verificacion`, `sesion_usuario`, `sesion_2fa`, `dispositivo_verificado` y `credencial_totp`) y `cliente` (perfil operativo de clientes universitarios vinculado a `solicitud_arco`, órdenes, canjes, puntos, *strikes* y fiado). `solicitud_arco` permanece bloqueada si existen órdenes activas, canjes activos, fiados pendientes o puntos negativos. |
| **ConfiguracionSistema** | `Configuracion` | Registro único editable por `ADMIN` que centraliza: datos bancarios para transferencia presencial, ubicación del punto fijo, corte previo a ventana (defecto 10 min), límite de cancelación (defecto 30 min), gracia de cancelación (`gracia_cancelacion_min`, defecto 5 min), margen de expiración post-cierre (1–2 h), plazo de depuración de cuentas sin verificar (24–48 h), excepción de viernes, tope de unidades por producto en app (`max_unidades_por_producto_app`, defecto 5), máximo de órdenes activas por cliente (`max_ordenes_activas_cliente`, defecto 2), máximo de días hábiles en reprogramación (`max_dias_reprogramacion`, defecto 5), límite de *strikes* (defecto 3), meta de rehabilitación (`meta_rehabilitacion_strikes`, defecto 3), activación y límite general en MXN de fiado, plazo de depuración del contenido de correos (30 días), y tasa de puntos (defecto $\$10\text{ MXN} = 1\text{ punto}$). |
| **RegistroAuditoria** | `Auditoria` | Bitácora inmutable de solo inserción (`harrys_app` carece de permisos `UPDATE`/`DELETE`) que persiste toda acción administrativa crítica (ediciones, sustituciones, cancelaciones sin *strike*, rescates, reversas del mismo día, bajas por merma/autoconsumo, ajustes físicos, condonación de fiados, cambios de *strikes*/reinicio semestral, bajas ARCO y cambios de configuración) con actor, entidad, motivo y *snapshot* JSON. Solo guarda identificadores internos: nunca nombre, usuario, correo ni teléfono. |
| **AvisoInApp y EmailOutbox** | `Notifications` | `aviso_in_app` guarda banners/avisos visibles dentro de la PWA (pausas, inhábiles, reprogramaciones, cancelaciones). `email_outbox` implementa la cola transaccional persistente (`PENDIENTE`, `ENVIADO`, `FALLIDO`, `EXPIRADO`, `prioridad`, `intentos`, `proximo_intento_en`, `expira_en`, `email_proveedor_uso_id` FK opcional hacia `email_proveedor_uso`, `ultimo_error`) procesada por `BackgroundService` hacia la cadena de proveedores SMTP; `email_proveedor_uso` lleva los contadores diario y mensual de envíos por proveedor (ADR-11). Destinatario y contenido se depuran tras el plazo configurado, al aprobar una baja ARCO y, en el correo de confirmación de baja ARCO, en cuanto se envía (`RN-01`). |
| **Producto, Categoria, Insumo y RemateConfig** | `Inventory` | `categoria`, `producto` (comercial, bandera interna `es_del_dia` sin insignia pública en UI, `permite_pedidos_demanda`, `tope_pedidos_diario`, `genera_puntos`, `costo_promedio_ponderado`, `precio_regular`, `stock_fisico`, `stock_reservado`, `stock_remate`, `stock_remate_reservado`, `umbral_stock_bajo`, `activo` para *soft delete*), `insumo` (vinculado o consumible menor sin COGS), `producto_insumo` (relación por unidad exacta o rendimiento estimado) y `remate_config` (máx. 1 configuración activa por producto: precio especial y opcionalmente 1 promoción por volumen, ej. $2 \times 1$ o $N$ por $\$X$) y `cupo_demanda_dia` (unidades comprometidas por producto y fecha para pedidos bajo demanda). |
| **MovimientoInventario y EntradaSurtido** | `Inventory` | Libro mayor inmutable de movimientos (`ENTRADA_PAQUETE`, `ENTRADA_MIX`, `PREPARACION_DIA`, `RESERVA`, `LIBERACION`, `VENTA`, `CANJE`, `BAJA_MERMA`, `BAJA_AUTOCONSUMO`, `AJUSTE_FISICO`, `DEVOLUCION`) con cantidad, costo unitario aplicado, sub-stock afectado (`REGULAR` \| `REMATE` \| `INSUMO`) y motivo. `entrada_surtido` agrupa compras por paquete o *mix* registrando reparto proporcional de costos. |
| **HorarioDia, VentanaEntrega y DiaInhabil** | `Schedule` | `horario_dia` (Lunes a Viernes independientes: apertura, cierre, activo; Sábado/Domingo inexistentes o estrictamente bloqueados), `ventana_entrega` (hora inicio/fin, corte en minutos, cupo máximo opcional, activa), `dia_inhabil` (calendario de suspensión/puentes) y `pausa_emergencia` (registro de pausas activas del día que suspenden expiración automática). |
| **Orden y OrdenLinea** | `Orders` | Ciclo operativo de compras, apartados, pedidos y ventas directas (con cuenta verificada o público general sin cuenta). Incluye `codigo_corto` único, `modalidad` (`VENTA_DIRECTA`, `COMPRA`, `APARTADO`, `PEDIDO`), `estado_orden` (`CONFIRMADA`, `ENTREGADA`, `CANCELADA_CLIENTE`, `CANCELADA_ADMIN`, `EXPIRADA`, `ANULADA`), fecha/ventana programada, `gracia_hasta` (+5 min acotado al inicio de ventana o entrega), `reprogramada`, `fecha_original`, `ventana_original`, `revertida` y totales. `orden_linea` congela por ítem: producto original y entregado (si hubo sustitución), `es_remate`, `promocion_aplicada`, `precio_unitario_congelado`, `cogs_unitario_congelado`, `genera_puntos_congelado`, `tasa_puntos_congelada` y `bajo_demanda`. |
| **Pago, MovimientoFiado y ExcepcionLimiteFiado** | `Orders` (`pago`) / `Fiado` (`movimiento_fiado`, `excepcion_limite_fiado`) | Estado financiero independiente de la orden (`1:1`, sin abonos parciales: `PENDIENTE`, `PAGADO`, `FIADO`, `CONDONADO_INCOBRABLE`, `REVERTIDO`), método físico (`EFECTIVO`, `TARJETA_TERMINAL`, `TRANSFERENCIA`), `pagado_en` (define el periodo contable exacto para Total recaudado y COGS en fiados según `RN-26`) y `condonado_en`/`motivo_condonacion` para incobrables. `movimiento_fiado` (cargo, liquidación, reversa, condonación) incluye `cliente_id` (desnormalización deliberada por frontera ADP) para calcular el adeudo sin que `Fiado` lea tablas de `Orders`. `excepcion_limite_fiado` (`0..1` por `cliente`) aísla la excepción individual en MXN dentro del módulo `Fiado`. |
| **ContadorStrikes y MovimientoStrikes** | `Strikes` | Contadores independientes por cliente (`strikes_compras`, `strikes_apartados_pedidos`, `bloqueo_compras`, `bloqueo_apartados_pedidos`, `progreso_rehab_compras`, `progreso_rehab_apartados`) más historial auditable de cada suma, reversión por rescate, rehabilitación paralela o reinicio semestral. |
| **SaldoPuntos y MovimientoPuntos** | `Loyalty` | Saldo actual (`puntos_actuales`, pudiendo ser negativo **solo** por anulación/reversa, y `pesos_sobrantes_acumulados` en `NUMERIC(10,2)`) respaldado por libro mayor `movimiento_puntos` (`ABONO_COMPRA`, `CANJE`, `DEVOLUCION_CANJE`, `AJUSTE_SUSTITUCION`, `REVERSA_ANULACION`). |
| **Recompensa y Canje** | `Loyalty` | `recompensa` (producto comercial vinculado y `costo_puntos`) y `canje` (hasta `max_canjes_activos_cliente` activos simultáneos —`1` por defecto, editable bajo lock `cliente FOR UPDATE`—, `codigo_corto`, `recompensa_entregada_id` opcional si hubo sustitución, ventana asignada sin consumir cupo, `ventana_original_id` y `fecha_original` si fue reprogramado, `estado_canje`: `CONFIRMADO`, `ENTREGADO`, `CANCELADO_CLIENTE`, `CANCELADO_ADMIN`, `EXPIRADO`, `REVERTIDO`, puntos descontados/ajustados y `cogs_unitario_congelado` del producto finalmente entregado sobre stock regular). |

## **2. Reglas de Consistencia, Concurrencia, Integridad y Negocio**

* **Zona Horaria Oficial (`America/Mexico_City`) y Reloj Determinista:** PostgreSQL almacena todos los `TIMESTAMPTZ` en **UTC** y ASP.NET Core 10 evalúa todas las reglas temporales mediante `TimeProvider` + `TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City")` (`tzdata` instalado en Alpine): apertura/cierre independiente L–V, hora de corte previa a cada ventana, periodo de gracia configurable (defecto 5 min) acotado al inicio de ventana/entrega, límite de anulación/reversa del **mismo día calendario**, expiración `15 min` tras ventanas intermedias / `1–2 h` post-cierre en la última ventana y semana contable lunes a viernes.
* **Jerarquía Global de Bloqueos (`SELECT ... FOR UPDATE`):** Para garantizar $0\%$ de sobreventa (`CA-01`) y eliminar *deadlocks*, toda transacción crítica (órdenes, ventas directas, cobros, cancelaciones, expiraciones, reversas, canjes, acreditación o reversa de puntos, *strikes* y rehabilitación, y altas o liquidaciones de fiado) adquiere bloqueos en el orden estricto global: **`cliente` $\rightarrow$ `ventana_entrega` $\rightarrow$ `orden` / `canje` $\rightarrow$ `producto` (ordenado determinísticamente por `id ASC`) $\rightarrow$ `cupo_demanda_dia`**.
  * Las peticiones HTTP usan `SELECT ... FOR UPDATE` con `SET LOCAL lock_timeout = '2s'`: las solicitudes simultáneas esperan su turno y revalidan stock y cupo (el perdedor recibe `STOCK_INSUFICIENTE` o `CUPO_LLENO`). Si vence la espera, `409 OCUPADO_REINTENTAR`.
  * Al bloquear primero la fila de `cliente`, dos operaciones simultáneas del mismo cliente sobre puntos, canjes, *strikes* o fiado se serializan; no hay doble gasto de puntos ni doble canje. Invariante del saldo: solo los movimientos de anulación o reversa pueden dejarlo negativo; `Loyalty` rechaza un canje si el saldo no alcanza (S-10).
  * Los *workers* de `BackgroundService` (`email_outbox`, expiración `15 min` post-ventana / `1–2 h` post-cierre y depuración 24–48 h) usan `SELECT ... FOR UPDATE SKIP LOCKED` para nunca bloquear peticiones de estudiantes o del administrador.
* **Congelamiento Contable (*Snapshot*) y Correspondencia de COGS:** Ningún cambio posterior de precio, costo promedio ponderado o tasa de puntos altera órdenes o canjes ya confirmados (`RN-19`). En ventas fiadas, tanto **Total recaudado** como **COGS** se atribuyen al periodo (día/semana/mes) de `pago.pagado_en` (`RN-26`); si se condona, su costo congelado se atribuye a **Pérdida por incobrables** en la fecha de `condonado_en`.
* **Integridad Histórica (*Soft Delete*):** Ningún producto, categoría, orden, movimiento de inventario, movimiento de puntos ni registro de auditoría con historial se elimina físicamente. Todas las FKs críticas usan `DeleteBehavior.Restrict`. La única depuración física automática permitida por diseño es la eliminación de **cuentas pendientes sin verificar** que superan 24–48 h (`RN-01`), liberando `username`, `email` y `telefono`, y la purga física de `cuenta_acceso`, `credencial_totp`, `sesion_2fa`, `sesion_usuario`, `dispositivo_verificado`, `codigo_verificacion` y `codigo_recuperacion_totp` al aprobar una baja ARCO (`PS-28`), conservando `usuario` y `cliente` anonimizados sin PII.
* **Pedidos bajo demanda (`RN-11`):** `es_del_dia` opera como lógica interna administrativa (sin insignia pública en UI). Al confirmarse un pedido bajo demanda solo consume `cupo_demanda_dia`. Las unidades sobrantes no vendidas permanecen en `stock_fisico` al día siguiente (cualquier merma, autoconsumo o remate es manual). Al registrar la preparación de esa fecha, la reserva automática contra `cupo_demanda_dia` evalúa el **`stock_libre` total** (sobrante arrastrado + unidades recién preparadas, movimiento `RESERVA`) antes de dejar excedentes libres para venta directa. Cancelar o expirar libera el cupo (y la reserva si existía); reprogramar lo mueve a la nueva fecha.
* **Reprogramación (`RN-06`, `CA-08`):** La orquesta `ReprogramacionService` en `Orders` al registrar un día inhábil o una pausa (`Schedule` solo calcula fecha y ventana destino): siguiente día hábil con servicio, misma franja o la ventana más cercana, permitiendo exceder el cupo. Si el desplazamiento supera `max_dias_reprogramacion` (defecto 5 días hábiles) desde la fecha original, cancela como `CANCELADA_ADMIN` sin *strike*, libera stock y en canjes devuelve puntos (vía `Loyalty`). Lo reprogramado puede cancelarse sin penalización. En pausa, el administrador elige reprogramar o cancelar y la expiración queda suspendida. Siempre genera aviso *in-app* y correo.
* **Reversas (`RN-15`):** Una orden revertida vuelve a `CONFIRMADA`/`PENDIENTE` y, si no se entrega ese día, se cierra como `CANCELADA_ADMIN` sin *strike*. Un canje revertido queda `REVERTIDO` y devuelve puntos y stock.
* **Rehabilitación de *strikes* (`RN-17`, `RN-18`):** `Strikes` actualiza los contadores de progreso dentro de la misma transacción que liquida la venta: cada venta directa en persona liquidada en tiempo y forma suma 1 a `progreso_rehab_compras` **y** a `progreso_rehab_apartados` en paralelo; cada compra desde la app liquidada en tiempo y forma suma 1 solo a `progreso_rehab_apartados`. Una venta fiada no suma hasta liquidarse. Al alcanzar `meta_rehabilitacion_strikes` (defecto 3), la modalidad se desbloquea, su contador de *strikes* y su progreso vuelven a 0, se registra el movimiento en el historial y se encola el correo de reactivación (`RN-27`). La reactivación manual del administrador produce el mismo efecto.
* **Límite de fiado (`RN-20`):** límite vigente = registro activo en `excepcion_limite_fiado` del `cliente` si existe; si no, el límite general de `configuracion_sistema`.
* **Separación de Roles SQL:** La conexión de migraciones usa `harrys_owner`; el contenedor `api` en ejecución usa `harrys_app`, sin permisos DDL (`CREATE`/`ALTER`/`DROP`) y sin permisos `UPDATE`/`DELETE` sobre `registro_auditoria` ni `movimiento_inventario`: los privilegios por defecto dan DML general a `harrys_app` y la migración que crea esas tablas ejecuta `REVOKE UPDATE, DELETE ... FROM harrys_app`.

## **3. Almacenamiento de Imágenes de Productos (Docker / Nginx)**

Los activos fijos de la PWA (logo de Harry'S, iconos del manifest, *placeholder* `sin-foto.webp`) se empaquetan en `frontend/public/`. Las fotografías dinámicas de productos subidas por el administrador se almacenan en un volumen persistente Docker:

* **Volumen Persistente (`/app/media/productos/`):** Al subir una imagen (`JPG`, `PNG` o `WebP`, máximo 3 MB según PS-25; Nginx limita el cuerpo a 4 MB en esta ruta y a 1 MB en el resto de la API según PS-24), `SixLabors.ImageSharp` valida formato real, limita resolución máxima (mitigando bombas de descompresión), elimina metadatos EXIF, re-codifica a **WebP optimizado** con nombre aleatorio UUID y elimina el archivo previo al reemplazar.
* **Entrega Directa por Nginx:** Nginx monta el mismo volumen en **solo lectura (`:ro`)** y sirve `/media/productos/` directamente con `X-Content-Type-Options: nosniff` y `Content-Security-Policy: default-src 'none'`. La subida (`/api/v1/admin/inventario/`) define `client_max_body_size 4m;`.

# **Módulos, Control de Acceso (RBAC) y Comunicación (API REST)**

El backend se organiza en **4 módulos base** (sin dependencias hacia el dominio) y **7 módulos de dominio** ordenados acíclicamente en un solo sentido (**ADP**), verificado automáticamente con `NetArchTest.Rules`.

| Capa | Módulo | Tablas Principales | Responsabilidad |
| :---- | :---- | :---- | :---- |
| **Base** | `Auth` | `usuario`, `cuenta_acceso`, `cliente`, `credencial_totp`, `codigo_recuperacion_totp`, `codigo_verificacion`, `sesion_usuario`, `sesion_2fa`, `dispositivo_verificado`, `solicitud_arco`, `evento_seguridad` | Identidad, cuentas universitarias (registro DNS/MX + OTP, depuración 24–48 h), login/sesiones, verificación en dos pasos por dispositivo (TOTP, sesión parcial 2FA, código por correo y código de arranque del `ADMIN`), contraseñas y solicitudes ARCO. |
| **Base** | `Configuracion` | `configuracion_sistema` | Parámetros operativos editables, datos bancarios, punto fijo y reglas globales. |
| **Base** | `Auditoria` | `registro_auditoria` | Bitácora inmutable de acciones administrativas críticas (`IAuditoriaService`). |
| **Base** | `Notifications` | `aviso_in_app`, `email_outbox`, `email_proveedor_uso` | Avisos *in-app* y cola transaccional de correos procesada por `OutboxWorker` hacia la cadena de proveedores SMTP. |
| **Dominio 1** | `Inventory` | `categoria`, `producto`, `insumo`, `producto_insumo`, `remate_config`, `cupo_demanda_dia`, `entrada_surtido`, `movimiento_inventario` | Catálogo, stock global por movimientos, paquetes/*mix*, COGS promedio ponderado, insumos, productos "del día" (lógica interna), remate y bajas por merma/autoconsumo. |
| **Dominio 2** | `Schedule` | `horario_dia`, `ventana_entrega`, `dia_inhabil`, `pausa_emergencia` | Horarios/ventanas independientes L–V, corte previo, cupos, días inhábiles, excepción de viernes y pausas de emergencia. |
| **Dominio 3** | `Strikes` | `contador_strikes`, `movimiento_strikes` | Contadores independientes (`Compras` vs. `Apartados/Pedidos`), bloqueos, rehabilitación y reinicio semestral. |
| **Dominio 4** | `Fiado` | `movimiento_fiado`, `excepcion_limite_fiado` | Validación de límite en MXN (general y excepción individual), cuentas por cobrar, liquidación íntegra, reversa mismo día y condonación/incobrables. |
| **Dominio 5** | `Loyalty` | `saldo_puntos`, `movimiento_puntos`, `recompensa`, `canje` | Tasa de puntos, libro mayor de puntos y sobrantes, saldo negativo solo por anulación, recompensas y canjes sobre stock regular. |
| **Dominio 6** | `Orders` | `orden`, `orden_linea`, `pago`, `clave_idempotencia` | Orquestador central: ventas directas, compras/apartados/pedidos, precios/COGS congelados, edición previa al cobro, sustituciones, cancelaciones, expiración (órdenes y canjes), reprogramación, liquidación de fiados, rescate y reversas del mismo día. |
| **Dominio 7** | `Reports` | *(Solo lectura SQL vía Dapper)* | Resumen diario por método, ganancias reales (COGS, recompensas, incobrables), pérdida por merma, rotación y consulta de bitácora. |

**Regla de coordinación sin Event Bus:** Siguiendo **KISS**, los módulos se comunican mediante **llamadas directas a servicios dentro de la misma transacción SQL (`DbContextTransaction`)** respetando estrictamente el orden de capas (`Orders` llama hacia abajo a `Schedule`, `Strikes`, `Inventory`, `Fiado`, `Loyalty`, `Notifications` y `Auditoria`). Las referencias ascendentes desde libros mayores de módulos inferiores (`movimiento_fiado → pago`, `movimiento_inventario → orden_linea / canje`, `movimiento_strikes → orden`, `movimiento_puntos → orden`) se modelan en EF Core exclusivamente como **IDs escalares sin propiedades de navegación** entre módulos para cumplir `NetArchTest.Rules`. Los correos nunca se envían dentro de la petición HTTP: se insertan en `email_outbox` dentro de la misma transacción y los envía `OutboxWorker` en segundo plano.

**Orquestación de flujos cruzados:** reprogramación, liquidación de fiado, reversas y expiración viven en `Orders`, que llama a `Schedule`, `Fiado`, `Loyalty` y `Strikes`; ninguno de ellos llama hacia arriba. Para la baja ARCO, `Auth` define la interfaz `IRestriccionBajaArco`, que implementan `Orders`, `Fiado`, `Loyalty` y `Strikes` (bloqueos y alertas). Los *workers* viven en `Infrastructure`, fuera de las capas base.

## **1. Matriz Oficial de Roles y Permisos (RBAC)**

Existen **Visitantes anónimos** y **2 roles cerrados** (`CLIENTE` y `ADMIN`), aplicando menor privilegio y validación estricta en el servidor:

| Módulo | Visitante (Sin sesión) | Cliente Verificado (`CLIENTE`) | Administrador (`ADMIN`) |
| :---- | :---- | :---- | :---- |
| **Auth** | Registro (DNS/MX + OTP), corregir/cancelar registro pendiente, login (con segundo factor en dispositivo nuevo), recuperar contraseña y leer aviso de privacidad. | Perfil propio, cambio voluntario de contraseña/correo, activar o desactivar su TOTP opcional, ver y revocar sus dispositivos verificados, cerrar sesión y enviar solicitud ARCO propia. | Gestión de cuentas, depurar pendientes, atender solicitudes ARCO, restablecimiento manual de contraseñas como respaldo (con cambio obligatorio) y reinicio auditado del TOTP de un cliente: ambos exigen verificación presencial, motivo y confirmación con el TOTP propio del `ADMIN`; si falla cualquier comprobación no hay mutación. TOTP propio obligatorio: sin TOTP activo solo puede configurarlo (`403 TOTP_REQUERIDO`); la recuperación de su TOTP solo existe mediante `admin-reset-totp` en el servidor. |
| **Configuracion** | Leer punto fijo y estado general de la tienda. | Leer punto fijo y datos bancarios para transferencia presencial. | CRUD completo de todos los parámetros operativos. |
| **Inventory** | Leer catálogo público, categorías, remates y stock libre. | Leer catálogo público, categorías, remates y stock libre. | CRUD completo de catálogo, categorías, insumos, entradas paquete/*mix*, remates, merma/autoconsumo, ajustes físicos y alertas. |
| **Schedule** | Ver horarios L–V, ventanas activas y estado de tienda. | Ver horarios L–V, ventanas disponibles y días inhábiles. | CRUD de horarios L–V, ventanas, cortes, cupos, días inhábiles, excepción de viernes y pausa de emergencia. |
| **Orders** | Sin acceso. | Crear **sus** compras/apartados/pedidos, ver código corto e historial propio y cancelar dentro de límite/gracia. | Ventas directas (con/sin cuenta), cobros, edición previa al cobro, sustituciones, cancelación sin *strike*, rescate del mismo día y anulaciones/reversas del mismo día. |
| **Strikes** | Sin acceso. | Ver **sus** contadores, bloqueos y progreso de rehabilitación. | Ajuste manual de *strikes*, reactivación de cuentas y reinicio semestral general. |
| **Fiado** | Sin acceso. | Ver **sus** adeudos fiados y límite disponible. | Marcar orden/venta como fiado, liquidar, revertir liquidación el mismo día, marcar como condonado/incobrable y fijar la excepción de límite por cliente. |
| **Loyalty** | Sin acceso. | Ver **sus** puntos, sobrantes, historial, catálogo de recompensas y crear/cancelar **su** canje activo. | CRUD de recompensas, entregar, sustituir (igual, mayor o menor costo), cancelar y revertir canjes y consulta global de saldos. |
| **Notifications** | Ver avisos públicos globales (ej. pausa/inhábil). | Ver avisos globales y **sus** avisos personales *in-app*. | Emitir avisos *in-app* y consultar estado/errores de `email_outbox`. |
| **Reports / Auditoria** | Sin acceso. | Sin acceso. | Resumen diario, reportes semanales/mensuales (COGS, merma, rotación) y consulta de `registro_auditoria`. |

### **Reglas de implementación RBAC y Anti-IDOR**

* **Backend como única fuente de verdad y fallo cerrado (S-26):** Todas las políticas (`[Authorize(Roles = "ADMIN")]`, política `ClienteVerificado`) se aplican en ASP.NET Core. Una `FallbackPolicy` exige sesión autenticada en todo *endpoint* que no declare `[AllowAnonymous]` explícitamente, y el grupo de rutas `/api/v1/admin/` aplica la política `AdminOnly` en bloque. Una prueba automatizada recorre todos los *endpoints* registrados y falla si alguna ruta privada queda sin política de autorización. Los *guards* de `vue-router` son exclusivamente de UX.
* **Protección Anti-IDOR (BOLA):** Toda consulta o cancelación de `orden`, `canje`, `fiado`, `aviso` o `perfil` filtra explícitamente por `recurso.UsuarioId == currentUserId`, devolviendo `404 Not Found` ante intentos de enumeración de IDs ajenos.

## **2. Reglas entre módulos**

* **Frontera unidireccional (ADP):** `Reports` $\rightarrow$ `Orders` $\rightarrow$ (`Loyalty`, `Fiado`, `Strikes`, `Schedule`, `Inventory`) $\rightarrow$ (`Auth`, `Configuracion`, `Notifications`, `Auditoria`). Ningún módulo base importa un módulo de dominio, y `Inventory` no conoce a `Orders` ni a `Loyalty` (verificado con `NetArchTest.Rules`). `Infrastructure` y `Program.cs` son la raíz de composición.
* **Puerta única por módulo:** Solo `InventoryService` puede modificar `stock_fisico`, `stock_reservado` o `stock_remate`, escribiendo siempre su correspondiente `movimiento_inventario`. Solo `LoyaltyService` puede alterar `saldo_puntos`, escribiendo siempre `movimiento_puntos`.
* **Reglas de coordinación críticas:**
  * Un `Canje` en `Loyalty` descuenta exclusivamente del stock regular en `Inventory` (`es_remate = false`), valida la ventana en `Schedule` **sin consumir cupo** y no consulta bloqueos de `Strikes` (`RN-22`).
  * Al solicitar y al aprobar una baja `ARCO`, `Auth` consulta las implementaciones de `IRestriccionBajaArco`: bloquea con órdenes o canjes activos, fiados pendientes o saldo negativo, y alerta al `ADMIN` si hay *strikes* activos (`RN-01`).

## **3. PWA Offline de Consulta, Código Corto y Correo Transaccional (Outbox)**

Dado que Harry'S opera en un campus universitario donde el Wi-Fi o los datos móviles fallan con frecuencia dentro de edificios, la experiencia operativa descansa en tres mecanismos complementarios:

1. **PWA Offline Exclusiva de Consulta (`vite-plugin-pwa` / Workbox):**
   * Estrategia *NetworkFirst* con respaldo en caché para `GET /api/v1/catalogo/` (caché pública) y para `GET /api/v1/orders/activas/` + `GET /api/v1/canjes/activo/` (caché privada del usuario).
   * **Aislamiento de la caché privada (S-08):** Las respuestas de órdenes y canjes activos se guardan en una caché con nombre propio del usuario y se eliminan (`caches.delete`) al cerrar sesión, al expirar o revocarse la sesión y al detectar un cambio de cuenta. El *service worker* nunca guarda `auth/*`, `orders/historial/`, `canjes/resumen-puntos/`, perfil ni `admin/*`. Toda respuesta autenticada lleva `Cache-Control: private, no-store` para que el navegador no la guarde fuera de esa caché.
   * La interfaz guarda en almacenamiento local la marca temporal del último sincronizado exitoso y muestra permanentemente la leyenda **"Actualizado el [fecha y hora]"** (`3.7`).
   * **Estrictamente solo lectura offline:** Los botones de confirmar orden, cancelar o canjear se deshabilitan visualmente sin conexión; nunca se encolan compras offline para evitar choques de inventario (`4.4`).
2. **Código Corto Único y Respaldo Operativo (`RN-23`):**
   * Cada orden y canje genera un `codigo_corto` alfanumérico legible de 6 caracteres (Base32 sin `0/O/1/I`, generado con `RandomNumberGenerator`, único en todo el histórico mediante índice único; ante colisión se regenera). No se usan códigos QR ni de barras.
   * Si un estudiante borró la caché de su navegador o no tiene señal, el administrador puede localizar la orden/canje buscando por **nombre o `username`** del cliente.
3. **Correo Transaccional Resiliente vía `email_outbox` + Cadena de Proveedores SMTP (`RN-27`, ADR-11):**
   * Toda operación que dispara correo (OTP de registro, recuperación/cambio de contraseña, confirmación ARCO, pausas/inhábiles, reprogramaciones, *strikes*/rescates, **estatus de puntos negativos** y movimientos de fiado) inserta un registro en `email_outbox` **dentro de la misma transacción ACID**.
   * No se encolan comprobantes de orden ni de canje: el código corto y el detalle viven solo en la PWA (`RN-23`).
   * `OutboxWorker` (`BackgroundService`) toma lotes de hasta 20 correos con `SKIP LOCKED`, en orden de prioridad (**P1:** OTP de registro, código de verificación de dispositivo, recuperación/cambio de contraseña y alertas de cambios en la verificación en dos pasos; **P2:** confirmación ARCO, avisos operativos de `RN-06` y `RN-16` —pausa, día inhábil, reprogramación, cancelación administrativa o automática y expiración de órdenes/canjes—, *strikes*/rehabilitación, puntos negativos y movimientos de fiado), y los envía por **MailKit** a través del primer proveedor de la cadena (Brevo primero) con cuota disponible.
   * Ante indisponibilidad temporal de un proveedor, aplica reintento exponencial (esperas de 1, 5 y 15 min; los intentos 4 y 5 esperan 15 min cada uno; máx. 5 intentos, luego `FALLIDO`) sin haber bloqueado jamás la venta física ni la entrega. Un error de cuota agotada (contador local en su límite diario o mensual, o respuesta del proveedor como `535 5.7.0 Monthly messages limit reached` de Mailtrap) **no consume intentos**: marca el proveedor como agotado hasta su reinicio y pasa al siguiente; si todos están agotados, reprograma el correo al reinicio de cuota más cercano.
   * Cuando la capacidad restante del día en toda la cadena llega a `SMTP__P1_RESERVE`, solo se envían correos P1. Los correos con `expira_en` (OTP y enlaces de recuperación) que vencen sin enviarse pasan a `EXPIRADO` y nunca se envían; el usuario solicita uno nuevo.

## **4. Convenciones Transversales de la API REST**

* **Versionado y rutas:** Prefijo `/api/v1/<modulo>/` en minúsculas (rutas públicas/cliente) y `/api/v1/admin/<modulo>/` para el panel administrativo.
* **Sobre uniforme de errores JSON:** Un *Global Exception Handler* (`IExceptionHandler` de ASP.NET Core) y los filtros de `FluentValidation` garantizan la misma estructura en todo error 4xx/5xx:

```json
{
  "code": "STOCK_INSUFICIENTE",
  "message": "No hay suficiente stock libre para completar la orden.",
  "details": { "producto_id": 14, "disponible": 1, "solicitado": 2 }
}
```

* **Códigos HTTP estándar:** `200 OK`, `201 Created`, `204 No Content`, `400 Bad Request` (validación o dominio DNS/MX inexistente), `401 Unauthorized` (sin sesión), `403 Forbidden` (rol insuficiente o cuenta no verificada), `404 Not Found` (inexistente o anti-IDOR), `409 Conflict` (`OCUPADO_REINTENTAR`, stock agotado, cupo lleno, fuera de corte, bloqueo por *strikes*, rescate bloqueado sin stock libre, reversa fuera del mismo día o baja ARCO bloqueada), `429 Too Many Requests` (con `Retry-After`).
* **`Idempotency-Key` en operaciones críticas:** `POST /api/v1/orders/`, `POST /api/v1/admin/ventas-directas/` y `POST /api/v1/admin/orders/{id}/cobrar/` aceptan `Idempotency-Key` (UUID v4) para evitar doble descuento de stock o doble cobro si la red móvil del campus reintenta una petición. La clave es única por usuario, *endpoint* y clave (tabla `clave_idempotencia`), guarda el *hash* del cuerpo y caduca a las 24 h; reutilizarla con un cuerpo distinto devuelve `422` y nunca devuelve la respuesta de otro usuario (S-12).
* **Fechas y moneda:** Fechas en **ISO 8601** con desplazamiento horario de `America/Mexico_City` (persistidas en UTC). Montos monetarios serializados como **enteros en centavos** (`long`, ej. `1250` = $\$12.50$ MXN; campos con sufijo `_centavos`), nunca como decimales JSON ni en punto flotante (`float`/`double`). El backend convierte entre centavos y `decimal`/`NUMERIC(10,2)` en la frontera de la API; el frontend calcula solo con enteros y divide entre 100 únicamente al formatear.
* **Paginación estándar:** Listados históricos (órdenes, movimientos de inventario, puntos, bitácora) usan paginación uniforme (`page`, `page_size` defecto 20, máx. 100) devolviendo `{ items, total, page, page_size }`.

## **5. Endpoints principales por módulo**

| Endpoint base | Descripción |
| :---- | :---- |
| **`/api/v1/auth/`** | CSRF, registro con validación DNS/MX y OTP, reenvío/corrección/cancelación de registro pendiente, login/logout con segundo factor por dispositivo (TOTP o código por correo), configuración de TOTP, gestión de dispositivos verificados, recuperación y cambio de contraseña, perfil propio y solicitud ARCO. |
| **`/api/v1/catalogo/`** | Consulta pública de categorías, productos comerciales con stock libre en tiempo real, sección de **Remate**, estado actual de la tienda, horarios L–V, punto fijo y datos bancarios (cliente autenticado). |
| **`/api/v1/orders/`** | Creación de compras/apartados/pedidos, consulta de órdenes activas e historial de compras del cliente (incluye ventas directas vinculadas a su cuenta) y cancelación sin *strike* dentro del límite o gracia de 5 min. |
| **`/api/v1/canjes/`** | Consulta de catálogo de recompensas, resumen de puntos (saldo, sobrantes y faltante para el siguiente punto), historial de movimientos y creación/cancelación del canje activo propio. |
| **`/api/v1/avisos/`** | Consulta de avisos *in-app* globales y personales (marcar como leídos). |
| **`/api/v1/admin/inventario/`** | CRUD de categorías, productos (incl. "del día" y tope de pedidos bajo demanda), insumos, entradas paquete/*mix*, gestión de **Remate**, bajas por merma/autoconsumo, ajustes físicos y alertas de stock bajo. |
| **`/api/v1/admin/horarios/`** | Configuración independiente de horarios y ventanas L–V, hora de corte, cupos, calendario de días inhábiles, excepción de viernes y activación/desactivación de pausa de emergencia. |
| **`/api/v1/admin/orders/`** | Búsqueda por código corto/nombre/usuario, edición previa al cobro, sustitución, entrega y cobro presencial (contado o fiado), cancelación sin *strike*, rescate de expiradas del mismo día y reversas del mismo día. |
| **`/api/v1/admin/ventas-directas/`** | Registro de ventas presenciales sin orden previa (cuenta verificada o público general) y anulación del mismo día. |
| **`/api/v1/admin/fiados/`** | Listado de adeudos por cliente, liquidación íntegra, reversa de liquidación del mismo día y condonación/incobrables. |
| **`/api/v1/admin/cuentas/`** | Gestión de cuentas, depuración de no verificadas, atención de solicitudes ARCO, restablecimiento manual de contraseñas, reinicio del TOTP de clientes, control manual y reinicio semestral de *strikes*. |
| **`/api/v1/admin/recompensas/`** | CRUD de recompensas, entrega y sustitución de canjes (igual, mayor o menor costo devolviendo diferencia). |
| **`/api/v1/admin/reportes/`** | Resumen diario por método + Fiado/Por cobrar, reportes semanales/mensuales (Total recaudado, COGS, recompensas, incobrables, Ganancia neta, Pérdida por merma), rotación y consulta de `registro_auditoria`. |
| **`/api/v1/admin/configuracion/`** | Lectura y edición de datos bancarios, punto fijo, cortes, límites, plazos, *strikes*, fiado general y tasa de puntos. |
| **`/api/v1/admin/avisos/`** | Emisión de avisos *in-app* y consulta del estado y errores de `email_outbox`. |
| **`/api/v1/health/`** | *Healthcheck* de proceso y conectividad real con PostgreSQL 18. |

### **5.1. Autenticación, Registro OTP y ARCO (`/api/v1/auth/`)**

| Método y ruta | Actor y entrada | Respuesta y reglas |
| :---- | :---- | :---- |
| `GET auth/csrf/` | Público al iniciar PWA. | `200` entregando token antiforgery (`X-CSRF-TOKEN`). |
| `POST auth/registro/` | Visitante; `username, nombre, email, telefono, password` ($\ge 8$ chars) y `acepta_privacidad: true`. | Conserva `400 DOMINIO_CORREO_INVALIDO` y demás validaciones públicas, además de `409 USUARIO_NO_DISPONIBLE`. Superadas, responde `202` con cuerpo genérico y tiempo equivalente: datos nuevos crean la cuenta pendiente y encolan OTP; un correo existente recibe un aviso al titular sin crear OTP; un teléfono ya registrado falla internamente sin correo. El cuarto intento en una hora por el mismo correo o teléfono, los topes por IP o PS-34 responden `429` con `Retry-After` igual para claves reales o sombra. |
| `POST auth/verificar-otp/` | Visitante; `email, codigo`. | Una prueba correcta y vigente responde `200` confirmando la activación de la cuenta (`correo_verificado: true`), sin crear sesión ni marcar el dispositivo como verificado (el cliente continúa con `POST auth/login/` y segundo factor). Los primeros 5 intentos no exitosos (código inválido, expirado, cuenta ya verificada o correo sin registro pendiente) responden de forma indistinguible `400` con cuerpo genérico y tiempo equivalente, avanzan el contador compartido PS-10 y el quinto invalida el OTP; las solicitudes posteriores al agotamiento responden `429` con `Retry-After` tanto para desafío real como sombra. Los fallos no cambian cuenta, sesiones, dispositivos ni perfil, pero preservan contadores OTP y antiabuso. |
| `POST auth/registro/reenviar-otp/` | Visitante pendiente; `email`. | Normalmente `200` con cuerpo genérico y tiempo equivalente. Encola solo cuando corresponde; una nueva solicitud dentro de 60 s, el sexto envío diario, los topes por IP o PS-34 responden `429` con `Retry-After`, usando particiones reales o sombra independientes de la existencia del registro. Una supresión sensible interna conserva la misma conducta externa y no encola correo. |
| `POST auth/registro/corregir-correo/` | Visitante pendiente; `username, password, nuevo_email`. | Conserva `400 DOMINIO_CORREO_INVALIDO` y demás validaciones públicas del nuevo correo. Superadas, normalmente responde `200` con cuerpo genérico y tiempo equivalente; solo credenciales válidas y correo disponible actualizan el registro e invalidan el OTP anterior. *Cooldown*, sexto envío, topes por IP o PS-34 devuelven el mismo `429` con `Retry-After` para claves reales o sombra; cualquier otro caso no cambia datos sensibles ni encola correo. |
| `DELETE auth/registro/cancelar/` | Visitante pendiente; `username, email, password`. | `204` elimina el registro pendiente no verificado liberando inmediatamente `username` y `telefono`. |
| `POST auth/segundo-factor/` | Sesión parcial del login (de un solo uso y de corta duración, ver política); `codigo` (TOTP o de recuperación si el usuario tiene TOTP activo; de correo si no lo tiene) y `recordar_dispositivo` (siempre verdadero salvo que el usuario lo desmarque). | `200` crea la sesión completa y emite la cookie `__Host-harrys_device` (*token* aleatorio guardado como *hash* en `dispositivo_verificado`). Código inválido: `400`; intentos agotados: invalida el desafío (ver política). |
| `POST auth/totp/configurar/` / `activar/` / `desactivar/` | Autenticado. `configurar` y `activar` exigen la contraseña actual; `configurar` se rechaza con `409 TOTP_YA_ACTIVO` si ya hay uno activo y devuelve la clave Base32 y el enlace `otpauth://` (sin QR); `activar` exige un código válido y devuelve 10 códigos de recuperación una sola vez; `desactivar` exige contraseña y código, y no está disponible para `ADMIN`. | `200`. El `ADMIN` sin TOTP activo inicia sesión con su contraseña más un código de arranque de un solo uso generado en el servidor (`admin-bootstrap`); con esa sesión solo puede configurar y activar TOTP (`403 TOTP_REQUERIDO` en todo lo demás). |
| `GET auth/dispositivos/` / `DELETE auth/dispositivos/{id}/` | Autenticado; propietario. | Lista y revoca dispositivos verificados (anti-IDOR por `UsuarioId`). |
| `POST auth/login/` / `POST auth/logout/` | `identificador` (`username` o `email`) + `password`; `codigo_arranque` solo para el `ADMIN` sin TOTP activo (PS-39). | Desde un dispositivo verificado (cookie `__Host-harrys_device` válida): `200` con identidad, rol y cookie de sesión. Desde un dispositivo nuevo: `200` con `requiere_segundo_factor: true` y `metodo` (`TOTP` o `CORREO`), sin sesión completa hasta superar el segundo factor; con `CORREO` encola el código (P1). Cuenta sin verificar: `403 CUENTA_NO_VERIFICADA`. Incluye `requiere_cambio_password`; mientras sea verdadero, todo salvo cambiar contraseña y cerrar sesión responde `403 CAMBIO_PASSWORD_REQUERIDO`. |
| `POST auth/recuperar-password/` | Visitante; `email`. | `200` con cuerpo genérico y tiempo equivalente exista o no la cuenta; solo si existe encola enlace/código temporal de un solo uso (P1, con `expira_en`). La cuarta solicitud en una hora por el mismo correo normalizado y los topes por IP responden `429` con `Retry-After` igual para claves reales o sombra. |
| `POST auth/restablecer-password/` | Visitante; código o enlace temporal + contraseña nueva. | `200` un solo uso; revoca sesiones y encola alerta. |
| `POST auth/cambiar-password/` | Autenticado; contraseña actual y nueva. | `200` apaga `debe_cambiar_password` y encola alerta. |
| `POST auth/cambiar-correo/` y `confirmar-correo/` | Autenticado; contraseña actual y nuevo correo, luego OTP enviado al correo nuevo. | `200` el correo cambia solo al validar el código; se envía una alerta al correo anterior (PS-51). |
| `POST admin/cuentas/{id}/restablecer-password/` | `ADMIN`; identidad verificada en persona, `motivo` y código TOTP propio. | `200` contraseña temporal, `debe_cambiar_password = true`, revoca sesiones y dispositivos y registra la acción en `registro_auditoria`. Identidad no confirmada, motivo inválido o TOTP incorrecto: rechazo sin cambiar contraseña, sesiones ni dispositivos. Ni en éxito ni en rechazo se registra el código TOTP en `registro_auditoria`, `evento_seguridad` ni *logs*. |
| `POST admin/cuentas/{id}/reiniciar-totp/` | `ADMIN`; identidad verificada en persona, `motivo` y código TOTP propio. | `204`: desactiva el TOTP del cliente, borra sus códigos de recuperación, revoca dispositivos y sesiones y lo registra en `registro_auditoria`. Identidad no confirmada, motivo inválido o TOTP incorrecto: rechazo sin mutar TOTP, códigos, sesiones ni dispositivos. Ni en éxito ni en rechazo se registra el código TOTP en `registro_auditoria`, `evento_seguridad` ni *logs*. El TOTP del `ADMIN` nunca se reinicia por HTTP; solo mediante `admin-reset-totp` en el servidor. |
| `POST auth/arco/solicitar/` | `CLIENTE` autenticado. | `201` crea `solicitud_arco` para atención del `ADMIN`. Bloqueada (`409 BAJA_BLOQUEADA`) si tiene órdenes activas, canjes activos, fiados pendientes o saldo negativo de puntos. |

#### **Contrato observable por ruta anti-enumeración (`PS-13`)**

| Ruta | Caso | Estado HTTP | Mensaje / cuerpo observable | Límites de reintento y temporización |
| :---- | :---- | :---- | :---- | :---- |
| `POST auth/registro/` | Validación pública de formato/DNS-MX o `username` tomado | `400` / `409` | `400 DOMINIO_CORREO_INVALIDO` (o error de validación pública) / `409 USUARIO_NO_DISPONIBLE`. | Antes del envío OTP; no revela correo ni teléfono registrados. |
| `POST auth/registro/` | Datos nuevos, correo existente o teléfono ya registrado | `202` | Cuerpo genérico único (*"Si los datos son válidos, te enviamos un código"*); mismo tiempo equivalente en los tres casos. | 3/hora por correo y 3/hora por teléfono (reales o sombra), topes por IP y techo PS-34; el exceso responde `429` + `Retry-After`. |
| `POST auth/verificar-otp/` | Código válido y vigente para registro pendiente | `200` | Confirmación de cuenta activada; no devuelve sesión ni marca dispositivo verificado. | Consume atómicamente el OTP (PS-52); el cliente pasa al login normal (`POST auth/login/`). |
| `POST auth/verificar-otp/` | Fallo dentro del cupo (sin registro pendiente, ya verificada, código inválido o expirado) | `400` | Mensaje genérico único (*"No fue posible verificar el código"*) indistinguible entre casos; tiempo equivalente. | Hasta 5 fallos compartidos por desafío real o sombra (PS-10); el 5.º invalida el OTP; 60/min por IP. |
| `POST auth/verificar-otp/` | Solicitud tras agotar los 5 fallos del desafío o tope por IP | `429` | Cuerpo genérico de límite alcanzado + cabecera `Retry-After`. | Misma respuesta y latencia para desafío real o sombra; exige solicitar un nuevo código tras respetar el límite. |
| `POST auth/registro/reenviar-otp/` | Dentro del cupo (pendiente o sin registro / suprimido) | `200` | Cuerpo genérico único (*"Si existe un registro pendiente, enviamos un nuevo código"*); tiempo equivalente. | Encola solo si corresponde y no está suprimido; respeta *cooldown* y cuota PS-11. |
| `POST auth/registro/reenviar-otp/` | Dentro de *cooldown* de 60 s, ≥ 6.º envío diario o tope IP/PS-34 | `429` | Cuerpo genérico de espera + cabecera `Retry-After`. | Partición real o sombra de 60 s y 5/día (PS-11), 60/hora por IP y PS-34, indistinguible exista o no registro. |
| `POST auth/registro/corregir-correo/` | Nuevo correo con formato/DNS-MX inválido | `400` | `400 DOMINIO_CORREO_INVALIDO` (validación pública del nuevo correo). | No consume envíos ni revela si la cuenta pendiente existe. |
| `POST auth/registro/corregir-correo/` | Válido o credencial/correo no elegible | `200` | Cuerpo genérico único; solo credenciales válidas + correo disponible actualizan e invalidan el OTP previo; tiempo equivalente. | Mismos límites de *cooldown* de 60 s, 5/día (compartido con reenvío), IP y PS-34; el exceso responde `429` + `Retry-After`. |
| `POST auth/recuperar-password/` | Cuenta existente o inexistente dentro del cupo | `200` | Cuerpo genérico único (*"Si el correo corresponde a una cuenta verificada, enviamos instrucciones"*); tiempo equivalente. | 3/hora por correo normalizado (real o sombra) y 30/hora por IP (PS-12); el exceso responde `429` + `Retry-After`. |

### **5.2. Órdenes del Cliente, Cancelación y Canjes**

| Método y ruta | Actor y entrada | Respuesta y reglas |
| :---- | :---- | :---- |
| `POST orders/` | `CLIENTE` verificado; `ventana_id`, `fecha_entrega`, `items[{producto_id, cantidad, es_remate}]`. | `201` con `orden_id, codigo_corto, modalidad, total_centavos, gracia_hasta`. Valida tope configurable de órdenes activas (`max_ordenes_activas_cliente`), tope por producto (`max_unidades_por_producto_app` sumando Regular + Remate), corte previo, cupo, productos "del día", *strikes* y stock libre (`FOR UPDATE` con `lock_timeout`). Congela precios/COGS/puntos; no envía comprobante por correo (`RN-23`). |
| `GET orders/historial/` | `CLIENTE` propietario; `page`, `page_size`. | `200` paginado (`{ items, total, page, page_size }`) con las órdenes desde la app y las ventas directas vinculadas a su cuenta, de la más reciente a la más antigua: `orden_id`, `fecha`, `modalidad`, `lineas[{producto, cantidad, es_remate}]`, `total_centavos`, `estado`, `estado_pago` y `puntos_acreditados` (`RN-21`, `RN-25`). Filtra por `UsuarioId` de la sesión (anti-IDOR). |
| `GET canjes/resumen-puntos/` | `CLIENTE` propietario. | `200` con `puntos_actuales` (puede ser negativo), `pesos_sobrantes_centavos`, `tasa_centavos_por_punto` vigente y `faltante_siguiente_punto_centavos` = tasa vigente − sobrantes. El faltante es una estimación: cada orden acredita con la tasa congelada al confirmarse (`RN-21`). |
| `POST orders/{id}/cancelar/` | `CLIENTE` propietario. | `200` libera stock sin *strike* si está antes del límite previo (30 min por defecto) o dentro de la **gracia configurable** (`gracia_cancelacion_min`, 5 min por defecto, antes de iniciar la ventana o entregarse). Fuera de plazo: `409 CANCELACION_FUERA_DE_PLAZO`. |
| `POST canjes/` | `CLIENTE` verificado (incluso con *strikes* bloqueados); `recompensa_id, cantidad, ventana_id, fecha_entrega`. | `201` con `canje_id, codigo_corto`. Hasta `max_canjes_activos_cliente` activos simultáneos (`1` por defecto, editable bajo lock `cliente FOR UPDATE`), $\le 5$ uds, descuenta puntos y stock **regular** inmediatamente, sin consumir cupo de ventana ni reprogramación operativa. |
| `POST canjes/{id}/cancelar/` | `CLIENTE` propietario. | `200` devuelve puntos y stock regular, sin *strike* (`RN-15`). |

### **5.3. Operación Presencial del Administrador (Cobros, Ventas Directas y Reversas)**

| Método y ruta | Actor y entrada | Respuesta y reglas |
| :---- | :---- | :---- |
| `PATCH admin/orders/{id}/editar/` | `ADMIN`; quitar, reducir, sustituir por igual precio o agregar ítems (sin tope de 5 uds) antes de cobrar. | `200` recalcula promociones de Remate si se rompe un $2 \times 1$, congela COGS/puntos del ítem agregado o sustituido y audita el cambio. |
| `POST admin/orders/{id}/cancelar/` | `ADMIN`; `motivo`. | `200` sin *strike*; libera stock, genera aviso *in-app* y correo. |
| `POST admin/orders/{id}/cobrar/` | `ADMIN`; `tipo` (`CONTADO` \| `FIADO`), `metodo_pago` (`EFECTIVO`, `TARJETA_TERMINAL`, `TRANSFERENCIA`). | `200` marca orden `ENTREGADA`, registra pago (`PAGADO` o `FIADO` validando el límite de fiado en cuenta verificada), acredita puntos/rehabilitación si es contado, y encola correo de respaldo si es fiado. |
| `POST admin/orders/{id}/rescatar/` | `ADMIN`; orden `EXPIRADA` del mismo día, `tipo` y `metodo_pago`. | `200` revierte *strike*, descuenta stock, marca `ENTREGADA`, registra el pago como en `cobrar` (puntos y rehabilitación) y encola correo de *strike* revertido. Si el stock libre es insuficiente: `409 STOCK_INSUFICIENTE_RESCATE` (bloquea rescate hasta liberar stock). |
| `POST admin/ventas-directas/` | `ADMIN`; `usuario_id?` (nulo = público general), `items`, `tipo`, `metodo_pago`. | `201` sin tope de 5 uds; público general solo contado sin puntos ni fiado. |
| `POST admin/orders/{id}/revertir/` y `POST admin/ventas-directas/{id}/anular/` | `ADMIN`; `motivo` obligatorio, **solo mismo día operativo**. | `200` la reversa deja la orden `CONFIRMADA` y el pago `PENDIENTE`; la anulación deja `ANULADA`/`REVERTIDO`. Ambas revierten recaudación/fiado, rehabilitación y sobrantes/puntos. Si saldo de puntos resulta $< 0$, guarda saldo negativo y encola correo de estatus de puntos negativos. |
| `POST admin/fiados/{pago_id}/liquidar/` / `revertir-liquidacion/` / `condonar/` | `ADMIN`; método de pago o `motivo` (condonación). | Liquidar acredita puntos/rehabilitación y fija `pagado_en` (correspondencia COGS); `revertir-liquidacion` solo el mismo día en que se registró el pago; `condonar` pasa a incobrables sin puntos ni ingreso. |
| `PATCH admin/cuentas/{id}/limite-fiado/` | `ADMIN`; `limite_fiado_centavos` (entero) o nulo. | `200` fija o quita la excepción individual. |
| `POST admin/recompensas/canjes/{id}/entregar/` / `sustituir/` / `cancelar/` / `revertir/` | `ADMIN`; `motivo` al cancelar o revertir. | `200`; `revertir` solo el mismo día: `REVERTIDO`, devuelve puntos y stock. |
| `POST admin/horarios/dias-inhabiles/` y `POST admin/horarios/pausa-emergencia/` | `ADMIN`; fecha o acción (reprogramar / cancelar). | `200` registra en `Schedule` y ejecuta la reprogramación. |
| `POST admin/inventario/preparaciones/` | `ADMIN`; producto, cantidad y costo opcional. | `201` sugiere costo, devuelve advertencia no bloqueante si faltan insumos y reserva pedidos bajo demanda del día. |
| `POST admin/inventario/ajustes/` y `bajas/` | `ADMIN`; cantidad y motivo. | `201` incluye alerta si afecta unidades reservadas. |
| `PUT admin/inventario/productos/{id}/imagen/` | `ADMIN`; `multipart/form-data` (JPG, PNG o WebP, máximo 3 MB). | `200` con la URL de la imagen WebP nueva; reemplaza y elimina la anterior (límites en la política, sección 9.1). |

# **Seguridad Aplicada**

1. **Autenticación y Sesiones Bajo un Mismo Origen (Sin CORS):**
   * Sesiones basadas en cookies firmadas/cifradas de ASP.NET Core respaldadas en PostgreSQL (`ITicketStore`) con `HttpOnly`, `Secure` y `SameSite`, y protección nativa contra **CSRF** (`IAntiforgery` / `X-CSRF-TOKEN`). Atributos de cookie, expiración, rotación y límites de sesión: `politica-seguridad-harrys.md`.
   * Se descartan JWT en `localStorage` (prevención de robo por XSS) y CORS abierto, ya que Nginx sirve la PWA y `/api/v1/` bajo el mismo dominio.
   * Al aprobar una baja ARCO, o cambiar o restablecer una contraseña, las sesiones asociadas en `sesion_usuario`, las sesiones parciales en `sesion_2fa` y los dispositivos de `dispositivo_verificado` se revocan inmediatamente en PostgreSQL; la baja ARCO además elimina físicamente `cuenta_acceso`, `credencial_totp`, `sesion_2fa`, `sesion_usuario`, `dispositivo_verificado`, `codigo_verificacion` y `codigo_recuperacion_totp`, conservando `usuario` y `cliente` anonimizados sin PII (`PS-28`).
   * **Verificación en dos pasos por dispositivo (ADR-12):** El primer inicio de sesión desde un dispositivo exige TOTP (`Otp.NET`, obligatorio para `ADMIN`, opcional para `CLIENTE`) o, para clientes sin TOTP, un código por correo. Superado el paso, la cookie `__Host-harrys_device` marca el dispositivo como verificado hasta su expiración o revocación. Las llaves de ASP.NET Core Data Protection se persisten en el volumen `/app/keys` y cifran cookies y secretos TOTP. Duraciones, intentos y códigos de recuperación: `politica-seguridad-harrys.md`.
   * **Arranque y recuperación del TOTP del `ADMIN` (N-01, N-05):** Los comandos CLI `admin-bootstrap` (emite un código de arranque de un solo uso, guardado como *hash* en `codigo_verificacion`) y `admin-reset-totp` (desactiva el TOTP del `ADMIN`, revoca sus dispositivos y sesiones, borra sus códigos de recuperación y exige un nuevo arranque) solo se ejecutan con acceso al servidor (`docker compose exec api`), nunca por HTTP, y dejan rastro en `registro_auditoria` con el usuario del sistema operativo. Conocer la contraseña del `ADMIN` no basta para registrar un TOTP propio. El TOTP de un cliente lo reinicia el `ADMIN` desde el panel solo tras verificar su identidad en persona, capturar un motivo y confirmar con su propio TOTP; cualquier fallo rechaza la operación sin mutaciones.
   * **Eventos de seguridad (N-03):** Inicios de sesión fallidos, fallos de segundo factor, dispositivos verificados o revocados, cambios de TOTP, uso de códigos de recuperación y de arranque, y bloqueos de cuenta se registran en `evento_seguridad` (contadores y avisos consultables) y en los logs estructurados con identificadores internos; los avisos al usuario y al `ADMIN` siguen `politica-seguridad-harrys.md`.
2. **Contraseñas, Registro OTP y Protección de Cuota de Correo:**
   * Hashing mediante **Argon2id** (`Isopoh.Cryptography.Argon2`) con la longitud mínima del alcance (`RN-02`) tanto en registro como en cambio/restablecimiento. Parámetros de Argon2id y reglas de contraseña: `politica-seguridad-harrys.md`.
   * Validación DNS/MX previa al alta + OTP numérico con expiración, límite de intentos que invalida el código, *cooldown* y tope de reenvíos por cuenta, y depuración automática tras 24–48 h (`RN-01`). Valores: `politica-seguridad-harrys.md`.
   * Enlaces/códigos de recuperación de contraseña aleatorios (CSPRNG), de un solo uso, guardados como *hash* y con expiración corta. Valores: `politica-seguridad-harrys.md`.
3. **Protección Perimetral y OWASP Top 10:**
   * **IP real del cliente detrás del proxy (S-01):** Nginx sobrescribe `X-Forwarded-For` con `$remote_addr` (no lo concatena) y la API usa `ForwardedHeaders` aceptando solo a `nginx` dentro de `harrys_net` como proxy conocido (`ForwardLimit = 1`). Como `api` no publica puertos, ningún cliente puede saltarse a Nginx para inyectar la cabecera, y los límites por IP usan la IP real.
   * **Rate Limiting en dos capas:** Nginx aplica topes altos por IP contra inundaciones (compatibles con la IP compartida del Wi-Fi del campus) sobre todo `/api/v1/auth/` sin sesión (login, segundo factor, registro, reenvío y corrección de OTP, verificación y recuperación); ASP.NET Core `RateLimiter` aplica las cuotas finas por cuenta, identificador, correo o teléfono como control principal para impedir ataques de fuerza bruta y **proteger la cuota diaria de los proveedores de correo** (300 correos de Brevo más la de cada proveedor secundario). Límites concretos por grupo de endpoints: `politica-seguridad-harrys.md`, sección 9.1.
   * **Cabeceras HTTP en Nginx:** `Strict-Transport-Security` (HSTS), `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin` y `Content-Security-Policy` restrictiva. Directivas exactas: `politica-seguridad-harrys.md`.
   * **Prevención de inyección y carga insegura:** Consultas 100% parametrizadas en EF Core y Dapper; validación de imágenes con `ImageSharp` (re-codificación WebP sin EXIF; límites de tamaño y dimensiones en `politica-seguridad-harrys.md`).

# **Atributos de Calidad, Dimensionamiento y Contingencia**

## **1. Requisitos No Funcionales Objetivo**

| Atributo | Métrica / Criterio Objetivo |
| :---- | :---- |
| **Rendimiento de API** | Consulta de catálogo/disponibilidad $< 250\text{ ms}$ (p95); registro de venta directa $< 300\text{ ms}$ (p95, objetivo operativo $< 30\text{ s}$ totales para el admin). |
| **Concurrencia** | $0\%$ de sobreventas o stock negativo ante confirmaciones simultáneas sobre la última unidad (`CA-01`, garantizado por `SELECT ... FOR UPDATE` con `lock_timeout`). |
| **Disponibilidad y Resiliencia** | $\ge 99\%$ durante horario escolar L–V; indisponibilidad o cuota agotada de los proveedores SMTP **nunca** detiene ventas ni entregas (`email_outbox` con reintento y cascada de proveedores). |
| **Usabilidad Móvil PWA** | Interfaz *mobile-first* funcional desde $\ge 360\text{ px}$ de ancho (Chrome Android y Safari iOS), instalable en pantalla de inicio y con consulta offline de catálogo y códigos cortos. |

## **2. Dimensionamiento Mínimo del Servidor**

Para ejecutar los 3 contenedores (`nginx`, `api`, `postgres`) sin Node.js residente en producción:

* **CPU / RAM:** Mínimo **1–2 vCPU y 2 GB de RAM** (consumo típico en operación: `api` $\approx 150\text{–}180\text{ MB}$, `postgres` $\approx 150\text{–}250\text{ MB}$, `nginx` $\approx 15\text{ MB}$), con `mem_limit` definidos en `docker-compose.prod.yml`.
* **Almacenamiento:** Mínimo **25 GB SSD** (SO, imágenes Docker, PostgreSQL, `/app/media/productos/`, logs y respaldos).
* **Red:** HTTPS obligatorio (Certbot / Let's Encrypt) para habilitar la instalación PWA y cookies `Secure`.

## **3. Respaldos (RPO / RTO) y Contingencia Operativa**

* **Respaldos automatizados:** Volcado diario comprimido de PostgreSQL mediante `pg_dump --format=custom` ejecutado por cron del host sobre el contenedor `postgres` + sincronización de `/app/media/` hacia almacenamiento externo cifrado, buscando **RPO $\le 24\text{ h}$** y **RTO $\le 2\text{ h}$**, con prueba mensual de restauración (`pg_restore`). Los volcados se cifran con `age` y se retienen según `politica-seguridad-harrys.md` (PS-29); el volumen `/app/keys` de Data Protection se respalda por separado (PS-45).
* **Protocolo de contingencia ante caída de internet en el campus (`3.7`):** Si se pierde la conectividad móvil en la universidad, los estudiantes pueden mostrar sus **códigos cortos desde la caché offline de la PWA**, y el administrador registra las entregas/ventas en libreta u hoja auxiliar para capturarlas posteriormente al restablecer la señal, de preferencia el mismo día: entrega y cobro de las órdenes existentes y **ventas directas** para lo demás.

# **Observabilidad y Auditoría**

* **Logs estructurados (Serilog JSON):** El contenedor `api` emite logs estructurados en JSON hacia `stdout` (timestamp UTC, nivel, `request_id`, `user_id`, módulo, duración y errores), capturados por el driver de logs de Docker con rotación (`max-size: "10m"`, `max-file: "5"`). Incluye trazabilidad de cada ejecución de `OutboxWorker` (envíos por proveedor, uso diario de cuota y errores SMTP) y del *scheduler* horario.
* **Monitoreo de salud (*Healthchecks*):** `GET /api/v1/health/` ejecuta `AspNetCore.HealthChecks.NpgSql` devolviendo `200` (`healthy`) o `503` (`unhealthy`) si PostgreSQL no responde, integrado directamente al `HEALTHCHECK` del `Dockerfile` y de Docker Compose.
* **Auditoría funcional (`registro_auditoria`):** Toda mutación administrativa sensible (edición/sustitución/cancelación/rescate/reversa de órdenes, anulación de ventas directas, bajas por merma/autoconsumo, ajustes físicos, condonación de fiados, cambios manuales o reinicio semestral de *strikes*, aprobación de bajas ARCO, restablecimiento manual de contraseñas, reinicio de TOTP y cambios de configuración) persiste su rastro inmutable dentro de la misma transacción SQL.

# **Estructura del Repositorio**

El proyecto reside en **un solo repositorio unificado** (`HarryS/`) para simplificar el trabajo individual en 6 semanas:

## **Árbol unificado del repositorio**

```text
HarryS/
├── .github/
│   └── workflows/
│       └── ci.yml                       Pipeline CI (dotnet format, build, xUnit, NetArchTest, vue-tsc, eslint, vitest, docker build, auditoría de dependencias, Trivy)
├── frontend/
│   ├── public/                          Iconos PWA, manifest assets y sin-foto.webp
│   ├── src/
│   │   ├── app/                         App.vue, main.ts, router.ts (lazy-loading /admin/*)
│   │   ├── shared/
│   │   │   ├── api/client.ts            Wrapper tipado sobre fetch (cookies + X-CSRF-TOKEN + errores uniformes)
│   │   │   ├── stores/                  auth.store.ts, cart.store.ts, notices.store.ts (Pinia)
│   │   │   ├── components/              Navbar, BannerEstadoTienda, OfflineTimestampBadge, ModalConfirmacion
│   │   │   └── utils/format.ts          Intl.DateTimeFormat (America/Mexico_City) e Intl.NumberFormat (MXN desde centavos)
│   │   ├── features/
│   │   │   ├── auth/                    LoginView, RegistroOtpView, RecuperarView, CambioPasswordView, PerfilArcoView (adeudos y strikes)
│   │   │   ├── catalogo/                CatalogoView, RemateSection, HorariosInfoView
│   │   │   ├── avisos/                  AvisosView
│   │   │   ├── orders/                  CarritoView, MisOrdenesView (con códigos cortos offline)
│   │   │   ├── loyalty/                 PuntosView, RecompensasView, MiCanjeView
│   │   │   └── admin/                   (Lazy-loaded) AdminDashboardView, AdminInventarioView, AdminVentaDirectaView,
│   │   │                                AdminOrdenesView, AdminFiadosView, AdminCuentasArcoView,
│   │   │                                AdminHorariosView, AdminRecompensasView, AdminReportesView,
│   │   │                                AdminConfiguracionView, AdminAvisosView
│   │   └── __tests__/                   Pruebas Vitest + Vue Test Utils
│   ├── tests/e2e/                       Pruebas Playwright (registro-otp.spec.ts, orden-directa.spec.ts)
│   ├── package.json
│   ├── package-lock.json
│   ├── vite.config.ts                   Vite 8 + Tailwind 4 + vite-plugin-pwa (Workbox) + proxy local
│   ├── tsconfig.json
│   ├── Dockerfile.dev                   Desarrollo: node:24-alpine + Vite HMR (perfil app)
│   └── .dockerignore
├── backend/
│   ├── Directory.Packages.props         Control centralizado de versiones NuGet
│   ├── Harrys.sln
│   ├── src/
│   │   └── Harrys.Api/
│   │       ├── Program.cs               DI, Auth Cookies, CSRF, RateLimiter, Serilog, Healthchecks, CLI (seed, admin-bootstrap, admin-reset-totp)
│   │       ├── Common/                  Errores (Problem/Sobre uniforme), IEmailSender, IDnsMxValidator,
│   │       │                            Politicas RBAC, Extensions de zona horaria America/Mexico_City
│   │       ├── Data/                    HarrysDbContext.cs, Configurations/, Migrations/, Seeds/
│   │       ├── Infrastructure/          MailKitSmtpChainEmailSender.cs, DnsClientMxValidator.cs,
│   │       │                            PostgresTicketStore.cs, ImageSharpMediaService.cs,
│   │       │                            BackgroundWorkers/ (OutboxWorker.cs, ScheduleCronWorker.cs)
│   │       └── Modules/
│   │           ├── Auth/                (Base) Controllers, Services, Validators, Entities
│   │           ├── Configuracion/       (Base)
│   │           ├── Auditoria/           (Base)
│   │           ├── Notifications/       (Base)
│   │           ├── Inventory/           (Dominio 1)
│   │           ├── Schedule/            (Dominio 2)
│   │           ├── Strikes/             (Dominio 3)
│   │           ├── Fiado/               (Dominio 4)
│   │           ├── Loyalty/             (Dominio 5)
│   │           ├── Orders/              (Dominio 6: incluye LinePricingStrategy y StateTransitions)
│   │           └── Reports/             (Dominio 7: consultas SQL puras con Dapper)
│   ├── tests/
│   │   └── Harrys.Tests/                Unit/ (fórmulas puras), Integration/ (WebApplicationFactory + PG18),
│   │                                    Concurrency/ (CA-01), Architecture/ (NetArchTest ADP)
│   ├── Dockerfile.dev                   Desarrollo: dotnet/sdk:10.0 + dotnet-ef con dotnet watch (perfil app)
│   ├── .dockerignore
│   └── Dockerfile                       Multi-stage: dotnet/sdk:10.0 -> dotnet/aspnet:10.0-alpine (+ tzdata)
├── nginx/
│   ├── Dockerfile                       Multi-stage: node:24-alpine (build Vue) -> nginx:1.28-alpine
│   └── nginx.conf                       TLS 1.2/1.3, /, /api/v1/, /media/, rate limit y cabeceras seguridad
├── database/
│   ├── 01_esquema.sql                   Respaldo documental DDL
│   ├── 02_seed_referencia.sql           Respaldo documental de semillas
│   └── dev-init/01-roles.sh             Desarrollo: crea harrys_owner y harrys_app en el primer arranque
├── docs/                                Alcance v2.13, Stack v1.7, Arquitectura v3.7, Política de Seguridad v1.2, reportes/
├── design/                              Briefs visuales y prototipos HTML (harrys-gipsy y propuestas)
├── .agents/                             Reglas (rules/) y skills del proyecto para agentes
├── AGENTS.md                            Reglas globales y orquestación del proyecto
├── docker-compose.yml                   Desarrollo local (postgres + mailpit; api + frontend con perfil app)
├── docker-compose.prod.yml              Producción (nginx + api + postgres en red privada harrys_net)
├── .env.example                         Plantilla de variables de entorno (sin secretos)
├── .gitignore
├── .gitattributes                   Finales de línea LF para scripts y Dockerfiles
└── README.md
```

## **Responsabilidades de cada bloque (Frontend)**

| Ruta / Directorio | Contenido y Responsabilidad |
| :---- | :---- |
| `src/app/` | Inicialización de Vue 3, Pinia y `vue-router` con carga diferida (`() => import(...)`) para todas las rutas `/admin/*`. |
| `src/shared/` | *Wrapper* ligero sobre `fetch` (`credentials: 'include'` + `X-CSRF-TOKEN`), *stores* Pinia, componentes reutilizables (banner de estado de tienda y badge de caché offline con timestamp) y utilidades de formato MXN/`America/Mexico_City`. |
| `src/features/{auth,catalogo,orders,loyalty}/` | Flujos públicos y de cliente verificado (registro OTP con corrección/cancelación, catálogo/remates, carrito, códigos cortos y canjes). |
| `src/features/admin/` | Panel operativo completo del administrador, empaquetado en *chunks* separados que el visitante nunca descarga. |
| `vite.config.ts` | Configuración de Vite 8, Tailwind 4, proxy local hacia `http://localhost:8080` y Service Worker Workbox (`vite-plugin-pwa`). |

## **Responsabilidades de cada bloque y archivo (Backend)**

| Ruta / Archivo | Contenido y Responsabilidad |
| :---- | :---- |
| `Program.cs` | Registro de servicios, cookies + `PostgresTicketStore`, CSRF, `RateLimiter`, Serilog, Healthchecks, Scalar (solo `Development`) y ejecución CLI de `seed-base` / `seed-demo` / `admin-bootstrap` / `admin-reset-totp`. |
| `Common/` | Sobre uniforme de errores `{code, message, details}`, interfaces de fronteras externas (`IEmailSender`, `IDnsMxValidator`) y políticas RBAC. |
| `Data/` | `HarrysDbContext`, configuraciones *Fluent API* (`NUMERIC(10,2)`, índices únicos parciales, `Restrict`), migraciones EF Core y clases de sembrado. |
| `Infrastructure/` | Implementaciones concretas (*Adapters*) de la cadena de proveedores SMTP vía MailKit, validación MX vía DnsClient, saneamiento de imágenes con ImageSharp y los dos `BackgroundService` (`OutboxWorker` y `ScheduleCronWorker`). |
| `Modules/<Modulo>/` | Agrupa verticalmente *Controllers* (*Boundary*), *Services* (*Control*), *Domain/Strategies* (*Entity* solo donde existe lógica pura), *Validators* (FluentValidation) y *Entities/DTOs*. |

# **Estrategia de Pruebas y Calidad**

## **1. Niveles de Pruebas**

* **Pruebas Unitarias de Dominio (`xUnit v3`):** Validación sin base de datos de todas las fórmulas críticas: costo promedio ponderado (`RN-10`), reparto proporcional en *mix*, estrategias de **Remate** ($2 \times 1$, impares, recálculo al reducir unidades en edición, `RN-13`), aritmética de **pesos sobrantes y puntos negativos** (`RN-15`, `RN-21`), clasificación determinista Compra/Apartado/Pedido con corte y gracia de 5 min (`RN-03`, `RN-15`) y transiciones de estado (`RN-25`).
* **Pruebas de Integración (`WebApplicationFactory` + PostgreSQL 18 real):** Validación de punta a punta de `/api/v1/`, verificación de `CA-01` a `CA-09`, permisos RBAC/anti-IDOR, *adapters* simulados (`FakeEmailSender`, `FakeDnsMxValidator`, `FakeTimeProvider`) y verificación de reportes COGS en Dapper.
* **Pruebas Arquitectónicas (`NetArchTest.Rules`):** Falla automáticamente el *build* si algún módulo base depende de un módulo de dominio o si se rompe el orden acíclico de capas (ADP).
* **Pruebas Frontend (`Vitest + Vue Test Utils`) y E2E (`Playwright`):** Pruebas de carrito (mezcla Regular + Remate, tope $\le 5$ uds) y flujos E2E puntuales en Entrega 3 (registro OTP capturado en Mailpit, orden anticipada y anulación del mismo día).

## **2. Pruebas de Concurrencia y Rendimiento**

* **Simulación de Alta Concurrencia (`CA-01`):** Pruebas con `Task.WhenAll` lanzando múltiples confirmaciones simultáneas sobre un producto con `stock_libre = 1` y sobre el último cupo de una ventana, verificando que exactamente **1 transacción** obtenga `201 Created` y las restantes reciban `409 Conflict` con `stock_libre = 0` (nunca negativo).

## **3. Automatización (CI/CD)**

Pipeline ligero en `.github/workflows/ci.yml` ejecutado en cada *push* o *pull request*:
* **Backend:** `dotnet format --verify-no-changes`, `dotnet build`, `dotnet test` (unitarias, integración con servicio `postgres:18-alpine`, concurrencia y `NetArchTest`).
* **Frontend:** `npm ci`, `vue-tsc --noEmit`, `eslint`, `vitest run` y `npm run build`.
* **Contenedores:** `docker build` de `backend/Dockerfile` y `nginx/Dockerfile` para validar el empaquetado multi-etapa.
* **Seguridad (PS-50, S-23):** `dotnet list package --vulnerable --include-transitive`, `npm audit --audit-level=high`, `Trivy` sobre las imágenes construidas y verificación de `docker-compose.prod.yml` (sin `ports:` en `api` ni `postgres`, `read_only`, `cap_drop`, `no-new-privileges` y sin `mailpit`).

## **4. Trazabilidad de Reglas y Criterios sin Cita Directa**

Las reglas y criterios siguientes no se citan por ID en el resto del documento; esta tabla indica dónde se diseña su comportamiento. `CA-01`, `CA-08` y `CA-09` y las demás reglas `RN` se citan en sus secciones.

| ID | Regla o criterio (`alcance-harrys.md`) | Dónde se diseña |
| :---- | :---- | :---- |
| `RN-02` | Gestión de cuentas, autorrecuperación y cambio de contraseña | Entidad `Usuario` (`debe_cambiar_password`); endpoints `auth/recuperar-password/` y `auth/cambiar-password/` (5.1). |
| `RN-04` | Regla semanal, etiquetas de estado, madrugadas, puentes y excepción de viernes | Módulo `Schedule` (`horario_dia`, `dia_inhabil`); `/api/v1/admin/horarios/`; zona horaria oficial (Modelo de Datos, 2). |
| `RN-05` | Horario laboral independiente por día hábil | `horario_dia` independiente de lunes a viernes; `/api/v1/admin/horarios/`. |
| `RN-07` | Límite configurable de unidades por producto en app (defecto 5) | `POST orders/` (5.2): $\le$ `max_unidades_por_producto_app` sumando Regular + Remate. |
| `RN-08` | Límite configurable de órdenes activas simultáneas (defecto 2) | `POST orders/` (5.2): $\le$ `max_ordenes_activas_cliente`; los canjes van aparte (máx. 1). |
| `RN-12` | Alertas visuales de stock bajo | `producto.umbral_stock_bajo`; alertas en `/api/v1/admin/inventario/`. |
| `RN-14` | Merma y autoconsumo | `movimiento_inventario` (`BAJA_MERMA`, `BAJA_AUTOCONSUMO`); `POST admin/inventario/ajustes/` y `bajas/`; reporte de merma. |
| `RN-16` | Expiración automática y rescate condicionado a stock libre | `ScheduleCronWorker` (expiración `expiracion_ventana_min` en ventanas intermedias / `expiracion_horas` en última ventana); rescate de expiradas del mismo día (solo entrega física ya ocurrida) en `/api/v1/admin/orders/`. |
| `RN-24` | Sustitución de productos en canjes | `POST admin/recompensas/canjes/{id}/sustituir/` (5.3). |
| `CA-02` | Registro validado, corrección y depuración | `auth/registro/` (validación DNS/MX), `auth/verificar-otp/` y depuración de cuentas sin verificar a las 24–48 h. |
| `CA-03` | Precios y costos congelados, sustitución y edición previa al cobro | Congelamiento contable (*snapshot*), ADR-10 y edición previa al cobro en `/api/v1/admin/orders/`. |
| `CA-04` | Corte de ventana, expiración con margen y rescate seguro | Hora de corte y gracia configurable (defecto 5 min, zona horaria oficial), validación de corte en `POST orders/`, expiración y rescate (`RN-16`). |
| `CA-05` | Anulación y reversa del mismo día con sobrantes y puntos negativos | Diagrama de secuencia 4 y regla de reversas (`RN-15`). |
| `CA-06` | Fiado, COGS y baja ARCO | Límite de fiado (`RN-20`), atribución de COGS al liquidar (`RN-26`) e `IRestriccionBajaArco`. |
| `CA-07` | Canjes sobre stock regular y sustitución | Entidad `Recompensa y Canje`, `POST canjes/` (5.2) y sustitución de canjes (`RN-24`). |

# **Despliegue e Infraestructura**

## **1. Diagrama de Despliegue en Servidor Único (UML 2.5 / PlantUML)**

```plantuml
@startuml
left to right direction

cloud "Internet\n(HTTPS :443 / HTTP :80)" as Internet
cloud "Proveedores SMTP en cascada\n(Brevo → Mailjet → Mailtrap → Mailgun → Resend)" as Brevo

node "Servidor Único Linux (Docker Compose)" <<device>> as SRV {
    node "Firewall UFW\n(Solo puertos 80/443)" <<infrastructure>> as UFW

    node "Contenedor nginx:1.28-alpine" <<executionEnvironment>> as Nginx {
        artifact "Build Estático Vue 3 PWA\n(/ + Service Worker)" as StaticPWA
    }

    node "Red Privada Docker (harrys_net)" <<executionEnvironment>> as Net {
        node "Contenedor api (.NET 10 Alpine, no-root)" <<executionEnvironment>> as Api {
            artifact "Harrys.Api\n(/api/v1/ + OutboxWorker +\nScheduleCronWorker)" as DotNetApp
        }
        database "Contenedor postgres:18-alpine\n(Puerto 5432 interno)" as PG
    }

    folder "Volumen Persistente\nmedia_data (/app/media/productos/)" as Media
    folder "Volumen Persistente\npgdata_prod" as PGVol
    folder "Volumen Persistente\nkeys_data (/app/keys)" as Keys
}

node "Respaldo Externo Cifrado" <<device>> as Backup

Internet --> UFW : HTTPS (443)
UFW --> Nginx
Nginx --> StaticPWA : Sirve /
Nginx --> Media : Sirve /media/ (:ro)
Nginx --> Api : Proxy /api/v1/

DotNetApp --> PG : TCP :5432 (harrys_app)
DotNetApp --> Media : Escribe WebP (:rw)
DotNetApp --> Keys : Llaves Data Protection (:rw)
DotNetApp --> Brevo : STARTTLS :587
PG --> PGVol
PG ..> Backup : pg_dump diario cifrado con age (cron)
Keys ..> Backup : respaldo separado (age)
@enduml
```

## **2. Arquitectura de Producción: Servidor Único (Docker + Nginx)**

* **Topología de 3 Contenedores (`docker-compose.prod.yml`):** `nginx` (construido con *multi-stage build* desde `node:24-alpine` hacia `nginx:1.28-alpine`, sin Node.js residente), `api` (`dotnet/aspnet:10.0-alpine` con `tzdata`, usuario no-root y volúmenes `media_data` y `keys_data`) y `postgres` (`postgres:18-alpine`).
* **Políticas HTTPS y Enrutamiento en Nginx:** Certificados TLS 1.2/1.3 automatizados vía Let's Encrypt / Certbot (redirección permanente `80 -> 443`).
  * `/` $\rightarrow$ Sirve la PWA compilada con `try_files $uri /index.html` y cabeceras `no-cache` para `sw.js` / `manifest.webmanifest`.
  * `/media/productos/` $\rightarrow$ Sirve imágenes WebP desde el volumen compartido en solo lectura con `nosniff` y `CSP: default-src 'none'`.
  * `/api/v1/` $\rightarrow$ Proxy inverso hacia `http://api:8080` reenviando `X-Forwarded-For` y `X-Forwarded-Proto`.
* **Seguridad de Red y Continuidad:** Firewall UFW exponiendo únicamente `80` y `443`; `postgres` y `api` aislados en `harrys_net`; política `restart: unless-stopped` y `mem_limit` por contenedor.
* **Endurecimiento de contenedores (S-23):** Solo `nginx` publica puertos (`80`/`443`); `api` y `postgres` no declaran `ports:` en `docker-compose.prod.yml`, porque Docker publica puertos saltándose UFW. Todos los contenedores usan `cap_drop: [ALL]` (Nginx solo recupera `NET_BIND_SERVICE`), `security_opt: no-new-privileges:true` y sistema de archivos `read_only` con `tmpfs` para temporales en `nginx` y `api` (`postgres` solo escribe en su volumen de datos). El volumen de imágenes se monta `noexec`. `mailpit` nunca forma parte del *compose* de producción; una verificación de CI falla si aparece, si `api` o `postgres` declaran `ports:` o si falta `read_only`, `cap_drop` o `no-new-privileges` donde corresponde.
* **Secretos y migraciones (S-19):** Las contraseñas de base de datos, SMTP y semilla del administrador, y el certificado que protege las llaves de Data Protection, se montan como *secrets* de Docker en `/run/secrets/` (solo lectura). Las migraciones corren en un servicio efímero `migrator` que es el único que recibe la credencial de `harrys_owner`; el contenedor `api` permanente solo conoce `harrys_app`.

## **3. Entorno de Desarrollo Local**

* **Docker Compose (`docker-compose.yml`):** Levanta **`postgres:18-alpine`** (`5432`) y **`axllent/mailpit:v1.34.0`** (`1025` SMTP / `8025` Web UI), publicados solo en `127.0.0.1`, para probar códigos OTP, correos de recuperación, avisos de puntos negativos y movimientos de fiado sin gastar la cuota diaria de los proveedores.
* **Contenedores de aplicación (perfil `app`):** `docker compose --profile app up -d` agrega `api` (`backend/Dockerfile.dev`: SDK de .NET 10 con `dotnet watch` y `dotnet-ef`, usuario no-root) y `frontend` (`frontend/Dockerfile.dev`: `node:24-alpine` con Vite HMR, usuario `node`), también publicados solo en `127.0.0.1` (`8080` y `5173`). Sin el perfil, el backend corre en el host con `dotnet watch` y el frontend con Vite, con el mismo proxy de `/api/v1/` y `/media/` bajo un mismo origen (destino configurable con `VITE_API_PROXY_TARGET`).
* **Roles de base de datos en desarrollo:** En el primer arranque, `database/dev-init/01-roles.sh` crea `harrys_owner` (dueño del esquema, solo migraciones) y `harrys_app` (solo datos, con los tiempos límite de PS-37); las migraciones revocan `UPDATE`/`DELETE` sobre tablas inmutables igual que en producción. Excepción de desarrollo: el contenedor `api` también recibe `CONNECTION_STRINGS__MIGRATIONS` para aplicar migraciones con `dotnet ef`; en producción solo la recibe `migrator`.

## **4. Gestión de Configuración y Variables de Entorno**

La configuración no secreta se inyecta mediante variables de entorno documentadas en `.env.example` (excluyendo `.env` en `.gitignore`); en producción los valores secretos marcados abajo se montan como *secrets* de Docker en `/run/secrets/`:
* **PostgreSQL:** `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `HARRYS_OWNER_PASSWORD`, `HARRYS_APP_PASSWORD`, `CONNECTION_STRINGS__DEFAULT` (`harrys_app`) y `CONNECTION_STRINGS__MIGRATIONS` (`harrys_owner`).
* **Cadena de proveedores SMTP / Mailpit:** por cada proveedor `N` en orden (`0` = Brevo; en dev un único proveedor `mailpit`), `SMTP__PROVIDERS__N__NAME`, `SMTP__PROVIDERS__N__HOST`, `SMTP__PROVIDERS__N__PORT` (`1025` / `587`), `SMTP__PROVIDERS__N__USE_STARTTLS`, `SMTP__PROVIDERS__N__USER`, `SMTP__PROVIDERS__N__PASS`, `SMTP__PROVIDERS__N__DAILY_LIMIT`, `SMTP__PROVIDERS__N__MONTHLY_LIMIT` y `SMTP__PROVIDERS__N__QUOTA_RESET` (cadena de producción: Brevo, Mailjet, Mailtrap, Mailgun y Resend); globales `SMTP__P1_RESERVE`, `SMTP__FROM` (`no-reply@<dominio>` tras verificar SPF/DKIM/DMARC en cada proveedor, o remitente dedicado verificado en etapa inicial) y `SMTP__FROM_NAME=Harry'S` (ADR-11).
* **Aplicación:** `TZ=America/Mexico_City`, `APP__TIMEZONE=America/Mexico_City`, `APP__MEDIA_ROOT=/app/media`, `APP__KEYS_ROOT=/app/keys`, `AUTH__COOKIE_SECURE`, `ADMIN_SEED__EMAIL`, `ADMIN_SEED__USERNAME`, `ADMIN_SEED__PASSWORD`; frontend: `VITE_API_PROXY_TARGET`.

# **Patrones de Diseño y Principios de Desarrollo**

Se aplican **únicamente los patrones de alto valor** que resuelven riesgos reales de Harry'S, descartando explícitamente *Builder*, *Decorator*, *Event Bus*, *MediatR*, *AutoMapper*, *Specification* y *CQRS* completo para evitar sobreingeniería:

## **1. Patrón Arquitectónico y Capa de Servicios (Service Layer)**

* **Service Layer (ASP.NET Core):** Concentra la lógica transaccional y de negocio en `Services/` de cada módulo (alineado al estereotipo *Control* de ICONIX), manteniendo los *Controllers* delgados (solo HTTP, DTOs y respuestas) y evitando lógica de negocio en entidades de EF Core.

## **2. Patrones Creacionales**

* **Factory (método de fábrica simple):** Utilizado en `Orders` e `Inventory` para construir `OrdenLinea` (garantizando el congelamiento obligatorio de precio, promoción, remate, COGS y tasa de puntos de `RN-19`) y `MovimientoInventario` (garantizando trazabilidad completa en cada cambio de stock de `RN-09`).

## **3. Patrones Estructurales**

* **Adapter:** Aplicado **exclusivamente en 3 fronteras externas** mediante interfaces en `Common/`: `IEmailSender` (`MailKitSmtpChainEmailSender` vs. `FakeEmailSender`), `IDnsMxValidator` (`DnsClientMxValidator` vs. `FakeDnsMxValidator`) y `TimeProvider` nativo de .NET para reloj determinista en pruebas.
* **Facade (ligera):** El servicio público de cada módulo (`InventoryService`, `LoyaltyService`, `StrikesService`) actúa como puerta única para ocultar reglas internas a los módulos superiores.
* **Repository / Unit of Work (`DbContext` + transacción explícita):** `HarrysDbContext` junto con `BeginTransactionAsync()` y `FromSqlInterpolated` (`FOR UPDATE` + `lock_timeout`) garantiza atomicidad sin crear repositorios genéricos redundantes.

## **4. Patrones de Comportamiento**

* **Strategy:** Implementado en `LinePricingStrategy` (`Orders`) para calcular y recalcular líneas en stock regular, remate con precio especial unitario y remate por volumen ($2 \times 1$ o $N$ por $\$X$), resolviendo limpiamente impares y ediciones administrativas previas al cobro (`RN-13`, `RN-15`).
* **State (ligero por tabla de transiciones):** Mapas explícitos de transiciones válidas para los ciclos independientes de `EstadoOrden`, `EstadoCanje` y `EstadoPago` (`RN-25`), sin crear jerarquías de clases innecesarias.

## **5. Patrón de Resiliencia (Datos)**

* **Transactional Outbox:** Tabla `email_outbox` + `OutboxWorker` (`BackgroundService` con `SKIP LOCKED`) que garantiza el **encolado durable y atómico** del correo junto con la operación de negocio, sin bloquear transacciones de venta o entrega. Una falla SMTP temporal consume como máximo 5 intentos antes de `FALLIDO`; los mensajes con vigencia pasan a `EXPIRADO` cuando corresponde. Los diferidos por cuota no consumen intentos; un mensaje diferido puede permanecer `PENDIENTE` hasta que haya capacidad o venza su vigencia. No se garantiza entrega ni un estado final universal (`RN-27`).

# **Principios de Diseño y Calidad del Código**

Solo se aplican los principios que reducen deuda técnica real en un desarrollo individual de 6 semanas:

* **SRP (Responsabilidad Única):** Separar controladores HTTP, servicios transaccionales, cálculos puros de dominio (COGS, remates, sobrantes/puntos) y reportes SQL en Dapper.
* **DIP Selectivo (Inversión de Dependencias):** Interfaces en fronteras externas (Correo, DNS/MX, Reloj) y en `IRestriccionBajaArco` para respetar ADP; sin interfaces artificiales para servicios con una sola implementación.
* **OCP Puntual (Abierto/Cerrado):** Aplicado solo en variantes reales (estrategias de precio de Remate y tipos de movimiento de inventario).
* **ADP (Dependencias Acíclicas):** Orden estricto de capas entre módulos base y de dominio, verificado automáticamente con `NetArchTest.Rules`.
* **KISS y YAGNI:** Preferir llamadas directas en transacción, `BackgroundService` nativo y SQL directo en reportes frente a frameworks o brokers innecesarios.
* **SoC y DRY:** Separación limpia alineada a ICONIX (*Boundary–Control–Entity*) y reutilización de utilidades de formato, validaciones y componentes Vue compartidos.
* **ACID y Degradación Elegante:** Bloqueo pesimista en inventario/cupos (`CA-01`), resiliencia ante caídas o cuota agotada de los proveedores de correo (`email_outbox` + cascada) y consulta offline con marca de tiempo en PWA (`3.7`).

# **Registro de Decisiones Arquitectónicas (ADR)**

| ID | Decisión | Alternativa descartada | Justificación técnica |
| :---- | :---- | :---- | :---- |
| **ADR-01** | Monolito modular en **ASP.NET Core 10 LTS (C# 14)** + **PostgreSQL 18**. | Microservicios o stacks con punto flotante nativo sin `decimal`. | Garantiza transacciones ACID nativas entre stock, órdenes, fiados y puntos; ofrece `decimal` de 128 bits nativo para COGS/remates y velocidad de ejecución casi nativa para 1 desarrollador. |
| **ADR-02** | **EF Core 10** (migraciones como fuente única de verdad) + **Dapper** solo en `Reports`. | 100% SQL manual o LINQ complejo para reportes financieros. | EF Core acelera todos los CRUDs de Entrega 1 y gestiona migraciones; Dapper mantiene los reportes COGS/merma/rotación (`RN-26`) legibles y rápidos sin consultas $N+1$. |
| **ADR-03** | **PWA única en Vue 3** con *lazy-loading* en `/admin/*` servida por Nginx bajo el mismo origen. | Dos repositorios/builds separados o framework más pesado (Angular). | Evita duplicar configuración para 1 desarrollador, mantiene bundles pequeños para celulares estudiantiles, evita que visitantes descarguen código admin y elimina CORS (cookies `HttpOnly` + CSRF). |
| **ADR-04** | **`BackgroundService` nativo + tabla `email_outbox`** en PostgreSQL (sin Redis ni Hangfire/Celery). | Redis + Celery/Hangfire o envío síncrono de correos en el *endpoint*. | Elimina 2–3 servicios de infraestructura innecesarios para decenas de alumnos, y garantiza que un fallo en Brevo SMTP nunca aborte una venta presencial (`RN-27`). |
| **ADR-05** | **Brevo SMTP** como proveedor primario en producción (`no-reply` con dominio propio) y **Mailpit** en Docker local. | Envío directo desde el servidor o correos promocionales masivos. | Brevo ofrece 300 correos/día gratuitos con buena entregabilidad; Mailpit permite probar OTP y avisos localmente sin gastar cuota. |
| **ADR-06** | **Contenedores Docker + Docker Compose** (`nginx`, `api`, `postgres`) con *multi-stage builds*. | Instalación manual de runtimes en servidor o Node.js corriendo en producción. | Reproducibilidad exacta entre PC local y VPS Linux, aislamiento de `postgres` en red interna `harrys_net`, `tzdata` garantizado y cero procesos Node.js en producción. |
| **ADR-07** | **Llamadas directas a servicios dentro de `tx`** respetando orden ADP verificado con `NetArchTest`. | Event Bus en memoria / MediatR / Pub-Sub distribuido. | Reduce indirección al depurar transacciones complejas (`Orders -> Inventory -> Loyalty -> Strikes`) manteniendo desacoplamiento estricto sin ciclos. |
| **ADR-08** | **Jerarquía global de bloqueos (`FOR UPDATE` con `lock_timeout` / `SKIP LOCKED`)** y dos roles SQL (`harrys_owner` / `harrys_app`). | Bloqueo optimista sin control de orden o un único superusuario SQL. | Impide *deadlocks* y sobreventas en la última unidad (`CA-01`), y garantiza físicamente que la aplicación no pueda alterar el esquema ni borrar `registro_auditoria`. |
| **ADR-09** | **PWA Offline estrictamente de solo lectura** con marca de tiempo y respaldo por búsqueda administrativa por nombre o usuario. | Sincronización bidireccional offline con IndexedDB o códigos QR. | Evita conflictos irreversibles de stock al reconectar y respeta el alcance (`RN-23`, `4.4`), cubriendo caídas de señal en campus con caché de códigos cortos y protocolo manual de contingencia. |
| **ADR-10** | **Congelamiento por línea (*snapshot*) y correspondencia de COGS al liquidar fiados** (`RN-19`, `RN-26`). | Recalcular reportes usando precios/costos actuales del catálogo. | Garantiza exactitud histórica ante cambios de precio/costo promedio, sustituciones y liquidación posterior de fiados. |
| **ADR-11** | **Política ante cuota de correo agotada** (`RN-27`): (1) prioridad P1/P2 en `email_outbox` con reserva configurable para P1, reprogramación sin consumir intentos al agotarse la cuota y expiración de OTP/recuperación; (2) cadena ordenada de proveedores SMTP sin costo (Brevo (300/día) → Mailjet (200/día, 6,000/mes) → Mailtrap (150/día, 4,000/mes) → Mailgun (100/día, 3,000/mes) → Resend (100/día, 3,000/mes)) que se activan en cascada al agotarse la cuota diaria o mensual del anterior, con contadores por proveedor; Resend se habilita al contar con dominio verificado; (3) sin comprobantes de orden ni de canje por correo (`RN-23`). | Plan de pago de Brevo (descartado por falta de presupuesto); reintentos sin distinguir cuota agotada, que marcaban correos como `FALLIDO` antes del reinicio de cuota. | Mantiene el correo para lo importante sin costo, suma hasta 850 correos/día (750 sin dominio propio, porque Resend lo exige) y nunca bloquea ventas ni entregas. Costo aceptado: verificar remitente y DNS (SPF/DKIM) en cada proveedor. El orden y las cuotas quedan como configuración, porque los planes gratuitos pueden cambiar. |
| **ADR-12** | **Verificación en dos pasos en el primer inicio de sesión de cada dispositivo** (`RN-01`): TOTP con `Otp.NET` obligatorio para `ADMIN` y opcional para `CLIENTE`; código por correo para clientes sin TOTP; dispositivo verificado mediante cookie `__Host-harrys_device` con *token* aleatorio guardado como *hash*. | Segundo factor en cada inicio de sesión; código por correo para todos; SMS o WhatsApp (excluidos por el alcance); alta de TOTP con código QR (librerías de QR excluidas). | Protege la cuenta del administrador único y las cuentas robadas por contraseña sin gastar cuota de correo en cada inicio de sesión: el correo solo se usa al entrar desde un dispositivo nuevo. El enlace `otpauth://` abre la app autenticadora directamente en el celular. |

# **Registro de cambios de esta versión (2026-12-16)**

## **Cambios 3.6 (re-auditoría de seguridad y sincronización)**

* Hallazgos de `reportes/seguridad/auditoria-diseno-seguridad-2026-12-16-v2.md`: código de arranque del `ADMIN` (N-01), sesión parcial del segundo factor (N-02), eventos de seguridad (N-03), reinicio de TOTP (N-05), auditoría ampliada (N-10) y verificación de endurecimiento en CI (N-11).
* Contenedores de desarrollo `api` y `frontend` (perfil `app`), roles de base de datos en desarrollo y nuevas variables `HARRYS_OWNER_PASSWORD`, `HARRYS_APP_PASSWORD`, `APP__KEYS_ROOT` y `VITE_API_PROXY_TARGET`.
* Límites de peticiones con control principal por cuenta y topes por IP altos por la IP compartida del campus (política, sección 9.1).
* Re-auditorías `auditoria-diseno-seguridad-2026-12-16-v3.md` y `auditoria-docs-harrys-2026-12-16-v4.md`: registro con respuesta uniforme, reautenticación en cambio de correo y TOTP, `codigo_arranque` en el login, entidad `EventoSeguridad`, *endpoint* de imagen de producto, comandos CLI del `ADMIN`, purga ARCO, revocación de `UPDATE`/`DELETE` en tablas inmutables, seguridad en CI y certificado de Data Protection como *secret*.
* Sincronización contractual posterior: el OTP de registro solo activa la cuenta; los restablecimientos manuales exigen identidad presencial, motivo y TOTP del `ADMIN`; PS-13 queda observable sin enumeración; los canjes no generan comprobantes por correo; y el Outbox promete encolado durable con reintentos acotados, no entrega eventual.
* Hallazgos de `reportes/documentacion/auditoria-docs-harrys-2026-12-16-v3.md`: módulos, matriz RBAC y resumen de *endpoints* con la verificación en dos pasos; volumen `/app/keys`; respaldos con `age`; límite de Nginx para `/auth/segundo-factor/`; *endpoint* `admin/cuentas/{id}/reiniciar-totp/`; contingencia sin correo (`RN-23`).

## **Cambios 3.5 (sincronización con Alcance v2.11)**

* ADR-12: verificación en dos pasos por dispositivo con TOTP (`Otp.NET`) y código por correo.
* Entidad `DispositivoVerificado y SegundoFactor`, *endpoints* `auth/segundo-factor/`, `auth/totp/*` y `auth/dispositivos/`, y persistencia de llaves de Data Protection.

## **Cambios 3.4 (auditoría de seguridad del diseño)**

* Hallazgos de arquitectura de `reportes/seguridad/auditoria-diseno-seguridad-2026-12-16.md`: IP real detrás del proxy (S-01), caché privada de la PWA (S-08), transacciones críticas de puntos (S-10), alcance de `Idempotency-Key` (S-12), secretos como archivos y servicio `migrator` (S-19), endurecimiento de contenedores (S-23) y autorización con fallo cerrado (S-26).
* Los parámetros de seguridad (sesión, OTP, recuperación, Argon2id, límites y CSP) pasan a la política de seguridad.

## **Cambios 3.3 (sincronización con Alcance v2.9)**

* Historial de compras del cliente (`GET orders/historial/`), que incluye ventas directas vinculadas a su cuenta.
* Resumen de puntos con faltante para el siguiente punto (`GET canjes/resumen-puntos/`).

## **Cambios 3.2 (sincronización con Alcance v2.8)**

* ADR-11: priorización del Outbox, cadena de proveedores SMTP en cascada y retiro de comprobantes por correo.
* Algoritmo de rehabilitación de *strikes* (`RN-18`) y depuración inmediata del correo de confirmación ARCO (`RN-01`).
* Endpoints de días inhábiles y pausa de emergencia unificados en `/api/v1/admin/horarios/`.

## **Cambios 3.1 (sincronización con Alcance v2.7)**

* Anulación y reversas separadas en cuatro flujos.
* Pedidos bajo demanda con cupo por fecha, sin reservar stock de hoy.
* Reprogramación, cambio obligatorio de contraseña, excepción de límite de fiado y reversa de canjes.
* Orquestación en `Orders` e `IRestriccionBajaArco` para respetar ADP.
* `lock_timeout` en lugar de `NOWAIT` y endpoints y vistas faltantes.

Lo que sigue describe la evolución anterior (v2.0 a v3.0).

## **Contexto**

La versión **3.0** evolucionó la arquitectura conceptual v2.0 para alinearla completamente con la estructura de 13 secciones de la arquitectura de referencia (`arquitectura.md`, plantilla externa no incluida en el repositorio), incorporando el **Stack Tecnológico v1.1** (**ASP.NET Core 10 LTS, EF Core 10, Dapper, PostgreSQL 18, Vue 3 PWA, Docker Compose y Brevo SMTP**) y manteniendo intacta la política anti-sobreingeniería.

## **Qué se conservó**

| Elemento | Detalle conservado de la v2.0 |
| :---- | :---- |
| **Estilo arquitectónico** | Monolito modular en capas ligero alineado a ICONIX (*Boundary–Control–Entity*) para 1 desarrollador en 6 semanas. |
| **Patrones y principios selectivos** | Service Layer, Factory simple, Adapter solo en 3 fronteras externas, Facade ligera, Strategy en Remate, State por tabla y Transactional Outbox; SRP, DIP selectivo, OCP puntual, KISS, YAGNI, SoC y ACID. |
| **Infraestructura mínima** | Sin Redis, sin brokers de colas, sin MediatR/AutoMapper y sin microservicios. |
| **Plan de entregas** | Activación incremental en 3 entregas (*1. Operar, 2. Ordenar, 3. Fidelizar*). |

## **Qué cambió y por qué**

| Tema | Versión 2.0 | Versión 3.0 | Motivo |
| :---- | :---- | :---- | :---- |
| **1. Stack concreto** | Agnóstico al stack tecnológico. | Aterrizado al $100\%$ en ASP.NET Core 10 LTS, EF Core 10, Dapper, PostgreSQL 18, Vue 3 PWA, Docker y Brevo SMTP. | Habilita el diseño directo del esquema PostgreSQL, contratos REST y estructura real del repositorio. |
| **2. Estructura documental** | 8 secciones conceptuales breves. | 13 secciones completas homologadas con `arquitectura.md` (C4 Mermaid, Componentes/Secuencias/Despliegue PlantUML, RBAC, API, Seguridad, RNF, Observabilidad, Repositorio, Pruebas, ADRs). | Estandariza la calidad técnica del artefacto para ingeniería y sustentación del proyecto. |
| **3. Módulos y ADP** | 9 carpetas con reglas generales. | 4 módulos base (`Auth`, `Configuracion`, `Auditoria`, `Notifications`) + 7 módulos de dominio ordenados unidireccionalmente y verificados con `NetArchTest.Rules`. | Garantiza formalmente cero dependencias circulares (ADP) sin agregar complejidad en ejecución. |
| **4. Persistencia y Seguridad** | Mención general de ACID y hash. | Jerarquía exacta de candados `FOR UPDATE NOWAIT`/`SKIP LOCKED`, dos roles SQL (`harrys_owner`/`harrys_app`), cookies en PostgreSQL + CSRF, `RateLimiter` protegiendo Brevo e `ImageSharp` WebP. | Elimina ambigüedades críticas antes de crear las migraciones de EF Core y el modelo de datos. |

## **Documentos relacionados**

* `alcance-harrys.md`: Documento de Alcance v2.13 (congelado).
* `stack-tecnologico-harrys.md`: Stack Tecnológico, Dependencias y Servicios v1.7 (congelado).
* `politica-seguridad-harrys.md`: Política de Seguridad v1.2.
