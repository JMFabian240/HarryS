# Stack Tecnológico, Dependencias y Servicios — Harry'S (PWA)

| Campo | Detalle | 
| ----- | ----- | 
| **Proyecto** | Harry'S — Tienda Estudiantil Universitaria (Web App + PWA) | 
| **Versión del Documento** | 1.7 (Alineado con Alcance v2.12, Arquitectura v3.6, Política de Seguridad v1.2, Contenedores Docker y cadena de proveedores SMTP) | 
| **Fecha de Congelación** | 16 de diciembre de 2026 | 
| **Propuesta Seleccionada** | ASP.NET Core (C#) + EF Core + PostgreSQL + Vue 3 PWA | 
| **Servicio de Correo Prod.** | Cadena ordenada de proveedores SMTP sin costo: **Brevo SMTP** como primario (`smtp-relay.brevo.com`, hasta 300 correos/día) seguido de Mailjet, Mailtrap, Mailgun y Resend en su capa gratuita (ADR-11 de la arquitectura) | 
| **Entorno de Ejecución** | **Contenedorizado (Docker + Docker Compose)** en desarrollo y producción | 
| **Perfil de Ejecución** | 1 desarrollador, 1 repositorio unificado, 6 semanas (3 entregas incrementales) | 
| **Política de Versiones** | Ramas LTS / estables verificadas a diciembre de 2026 (bloqueadas vía `Directory.Packages.props` y `package-lock.json`) | 

## 1. Resumen del Stack por Capa

El stack tecnológico de **Harry'S** prioriza **tipado estricto de extremo a extremo**, **exactitud financiera nativa** (`decimal` de 128 bits en C# mapeado a `NUMERIC(10,2)` en PostgreSQL), **cero infraestructura intermedia innecesaria** (sin Redis ni brokers de colas), **portabilidad total mediante contenedores Docker** y **máxima velocidad de entrega** para un solo desarrollador en 6 semanas.

| Capa | Tecnología Principal | Versión Fija / Rama | Responsabilidad Principal | 
| ----- | ----- | ----- | ----- | 
| **Presentación (PWA)** | **Vue 3 + TypeScript + Tailwind CSS + Vite PWA** | Vue `3.5.47` / Vite `8.4.4` / Tailwind `4.3.5` | Interfaz única responsiva ($\ge 360\text{ px}$) con *lazy-loading* en `/admin/*`, gestión de estado en Pinia y caché offline de consulta (catálogo y códigos cortos con fecha de actualización). | 
| **Negocio y API REST** | **ASP.NET Core (.NET 10 LTS) + C# 14** | `.NET 10.0 LTS` (soporte hasta nov 2028) | API REST pura (`/api/v1/`), sesiones seguras con cookies `HttpOnly` + CSRF, validación estricta, control RBAC/anti-IDOR, transacciones ACID y *workers* nativos (`BackgroundService`) para `email_outbox` (vía **Brevo**) y tareas horarias en `America/Mexico_City`. | 
| **Datos y Persistencia** | **PostgreSQL 18 + EF Core 10 + Dapper** | PostgreSQL `18.7` / Npgsql EF `10.0.4` / Dapper `2.1.100` | Fuente única de verdad mediante migraciones EF Core, concurrencia determinista (`FOR UPDATE` con `lock_timeout` / `SKIP LOCKED`), consultas SQL directas para reportes COGS (`RN-26`) y bitácora inmutable de auditoría. | 
| **Contenedores y Proxy** | **Docker Compose + Nginx** | Docker Engine `27+` / Nginx `1.28-alpine` | Empaquetado reproducible con *multi-stage builds*, terminación TLS 1.2/1.3, entrega directa de estáticos del *build* Vue y `/media/` (sin Node.js residente en producción), *rate limiting* perimetral y proxy inverso hacia el contenedor de la API. | 

## 2. Lenguajes, Runtimes y Motores Base

| Componente | Versión Exacta / Rama Aprobada | Uso en el Proyecto | Vigencia / Justificación | 
| ----- | ----- | ----- | ----- | 
| **.NET SDK & ASP.NET Core Runtime** | `10.0.x` (`net10.0`, C# 14) | Compilación (`sdk:10.0`) y ejecución en contenedor ligero (`aspnet:10.0-alpine`) | Rama **LTS activa** (soporte oficial hasta el 14 de noviembre de 2028; .NET 8 y .NET 9 finalizaron soporte el 10 de noviembre de 2026). | 
| **Node.js (solo desarrollo, CI y *build* Docker)** | `24.x LTS` (imagen `node:24-alpine` en etapa *builder*) | Compilación de assets Vue/Tailwind/Workbox y ejecución de Vitest/Playwright | **No se ejecuta en producción.** La etapa final del contenedor copia solo `dist/` hacia `nginx:1.28-alpine`. | 
| **TypeScript** | `6.0.x` (con `vue-tsc 3.4.1`) | Tipado estricto (`strict: true`) en todo el frontend | Garantiza contratos de DTO alineados con la API REST y previene errores en tiempo de compilación. | 
| **PostgreSQL** | `18.7` (imagen `postgres:18-alpine`) | Base de datos relacional única (dominio, sesiones persistidas y `email_outbox`) | Rama estable con soporte hasta noviembre de 2030; incluye `uuidv7()`, sumas de verificación activas por defecto y bloqueos pesimistas maduros. | 
| **Nginx** | `1.28-alpine` (rama estable) | Contenedor perimetral: estáticos de PWA + `/media/` + proxy inverso `/api/v1/` | Un solo origen para cookies `HttpOnly` + `SameSite=Lax` + CSRF sin necesidad de abrir CORS. | 
| **Docker & Docker Compose** | Docker Engine `27+` / Compose v2 (`2.29+`) | Orquestación reproducible en local (`docker-compose.yml`) y producción (`docker-compose.prod.yml`) | Aísla red interna, garantiza zona horaria `America/Mexico_City` y facilita mover el proyecto de PC local a VPS sin reinstalar dependencias. | 

## 3. Dependencias y Librerías del Backend (`backend/`)

Se utilizará **Administración Centralizada de Paquetes de NuGet (`Directory.Packages.props`)** para mantener una única fuente de versiones en la solución (`Harrys.Api`, `Harrys.Tests`).

### 3.1 Paquetes de Producción (NuGet)

| Categoría | Paquete NuGet | Versión Fija | Propósito Exacto en Harry'S | 
| ----- | ----- | ----- | ----- | 
| **ORM y Driver PostgreSQL** | `Npgsql.EntityFrameworkCore.PostgreSQL` | `10.0.4` | Proveedor EF Core 10 para PostgreSQL (migraciones, transacciones ACID, `NUMERIC(10,2)`, `TIMESTAMPTZ` y `FromSqlInterpolated` para `FOR UPDATE`). | 
| **Herramientas de Migración** | `Microsoft.EntityFrameworkCore.Design` | `10.0.0` | Generación de migraciones versionadas en diseño (`PrivateAssets="all"`, no se incluye en el binario final). |
| **CLI de Migraciones** | `dotnet-ef` (herramienta global) | `10.0.0` | Ejecuta `dotnet ef migrations` y `dotnet ef database update`; se instala en `backend/Dockerfile.dev` con la misma versión que `Microsoft.EntityFrameworkCore.Design`. | 
| **SQL Directo (Reportes)** | `Dapper` | `2.1.100` | Consultas SQL parametrizadas puras exclusivamente para el módulo `reports` (Total recaudado, COGS, recompensas, incobrables, merma y rotación en `RN-26`) sin sobrecarga ni LINQ complejo. | 
| **Validación de Contratos** | `FluentValidation` | `12.2.0` | Validación tipada de DTOs de entrada con mensajes en español (reglas de contraseñas $\ge 8$ caracteres, límites de 5 unidades, montos positivos en MXN). | 
| **Registro DI Validación** | `FluentValidation.DependencyInjectionExtensions` | `12.2.0` | Registro automático de validadores en el contenedor nativo de ASP.NET Core. | 
| **Segundo Factor (TOTP)** | `Otp.NET` | `1.4.1` | Generación y validación de códigos TOTP (RFC 6238) para la verificación en dos pasos por dispositivo; sin dependencias transitivas. El alta se hace con la clave en texto y un enlace `otpauth://`, sin generar códigos QR (librerías de QR excluidas). |
| **Hashing de Contraseñas** | `Isopoh.Cryptography.Argon2` | `2.0.0` | Cifrado seguro **Argon2id** recomendado por OWASP para contraseñas y códigos temporales (`RN-01`, `3.7`). | 
| **Correo Transaccional (SMTP)** | `MailKit` | `5.1.0` | Cliente SMTP asíncrono estándar en .NET (encapsulado tras `IEmailSender`) conectado a **Mailpit** en desarrollo y, en producción, a la cadena ordenada de proveedores SMTP con **Brevo SMTP** (`smtp-relay.brevo.com:587` con STARTTLS) como primario (`RN-27`). | 
| **Validación DNS / MX** | `DnsClient` | `1.8.0` | Consulta asíncrona de registros DNS/MX en el registro de cuentas (encapsulada tras `IDnsMxValidator`) para rechazar dominios inexistentes (`RN-01`, `CA-02`). | 
| **Procesamiento de Imágenes** | `SixLabors.ImageSharp` | `4.1.4` | Validación, redimensionado, límite de dimensiones (mitigación de bombas de descompresión) y eliminación de metadatos EXIF en fotos de productos (`3.2`). *(Licencia Split License gratuita para proyectos académicos/independientes con ingresos* $< 1\text{ millón USD}$*.)* | 
| **Logging Estructurado** | `Serilog.AspNetCore` | `10.0.0` | Logs estructurados en JSON hacia `stdout` (estándar de contenedores Docker, con timestamp UTC, nivel, `request_id`, usuario y módulo) para API, `BackgroundService` y envíos de `email_outbox`. | 
| **Healthchecks PostgreSQL** | `AspNetCore.HealthChecks.NpgSql` | `9.0.0` | Verificación real de conectividad PostgreSQL expuesta en `GET /api/v1/health/` y consumida por el `HEALTHCHECK` de Docker. | 
| **OpenAPI (Solo Desarrollo)** | `Microsoft.AspNetCore.OpenApi` + `Scalar.AspNetCore` | `10.0.0` / `3.4.3` | Generación nativa de especificación OpenAPI 3.1 y explorador interactivo habilitado **únicamente en entorno `Development`**. | 

### 3.2 Capacidades Nativas de ASP.NET Core 10 Utilizadas (Cero Paquetes Extra)

Para mantener el stack ligero (**KISS / YAGNI**), las siguientes piezas se implementan directamente con el framework base de `.NET 10`:

* **Autenticación y Sesiones:** `Microsoft.AspNetCore.Authentication.Cookies` + `ITicketStore` personalizado sobre PostgreSQL (cookies `HttpOnly`, `Secure`, `SameSite=Lax`, revocación inmediata al cambiar o restablecer contraseña o aprobar baja ARCO).

* **Protección CSRF:** `IAntiforgery` nativo (`X-CSRF-TOKEN` entregado al arrancar la PWA).

* **Cifrado de cookies y secretos TOTP:** ASP.NET Core Data Protection nativo, con el anillo de llaves persistido en un volumen dedicado (`/app/keys`) para que las sesiones sobrevivan reinicios del contenedor; cifra las cookies de sesión y de dispositivo verificado y los secretos TOTP guardados en PostgreSQL.

* **Limitación de Peticiones (*Rate Limiting*):** `Microsoft.AspNetCore.RateLimiting` nativo (cuotas diferenciadas para login, segundo factor, registro/OTP, recuperación de contraseña, creación de órdenes y canjes, con valores en `politica-seguridad-harrys.md`, protegiendo además la cuota diaria gratuita de los proveedores de correo).

* **Tareas Programadas y Outbox:** `BackgroundService` (`IHostedService`) + `PeriodicTimer` nativo para:

  1. Procesamiento cada 15–30 s de la tabla `email_outbox` (`SELECT ... FOR UPDATE SKIP LOCKED`, `RN-27`) en orden de prioridad, enviando por el primer proveedor de la cadena con cuota disponible (**Brevo SMTP** primero) y reprogramando sin consumir intentos cuando todos agotaron su cuota (ADR-11).

  2. Tareas programadas, revisadas cada minuto, bajo `TimeZoneInfo.FindSystemTimeZoneById("America/Mexico_City")` (instalando `tzdata` en la imagen Alpine) para apertura/cierre diario, expiración 1–2 h post-cierre (`RN-16`) depuración de cuentas no verificadas tras 24–48 h (`RN-01`) y del contenido de correos tras 30 días (configurable); el contenido y destinatario del correo de confirmación de baja ARCO se depuran en cuanto se envía (`RN-01`).

* **Exactitud Financiera:** Tipo nativo `decimal` (128 bits, precisión exacta en base 10) en C#, sin librerías externas de aritmética decimal.

* **Reloj Testeable:** `System.TimeProvider` nativo de .NET (implementa nuestro patrón *Adapter* de reloj para probar ventanas, gracia de 5 min y expiraciones sin esperar al reloj real).

### 3.3 Referencia de `backend/Directory.Packages.props`

```
<Project>
  <PropertyGroup>
    <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
  </PropertyGroup>
  <ItemGroup>
    <!-- Persistence -->
    <PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="10.0.4" />
    <PackageVersion Include="Microsoft.EntityFrameworkCore.Design" Version="10.0.0" />
    <PackageVersion Include="Dapper" Version="2.1.100" />
    <!-- Validation, security, email and images -->
    <PackageVersion Include="FluentValidation" Version="12.2.0" />
    <PackageVersion Include="FluentValidation.DependencyInjectionExtensions" Version="12.2.0" />
    <PackageVersion Include="Otp.NET" Version="1.4.1" />
    <PackageVersion Include="Isopoh.Cryptography.Argon2" Version="2.0.0" />
    <PackageVersion Include="MailKit" Version="5.1.0" />
    <PackageVersion Include="DnsClient" Version="1.8.0" />
    <PackageVersion Include="SixLabors.ImageSharp" Version="4.1.4" />
    <!-- Observability and development OpenAPI -->
    <PackageVersion Include="Serilog.AspNetCore" Version="10.0.0" />
    <PackageVersion Include="AspNetCore.HealthChecks.NpgSql" Version="9.0.0" />
    <PackageVersion Include="Microsoft.AspNetCore.OpenApi" Version="10.0.0" />
    <PackageVersion Include="Scalar.AspNetCore" Version="3.4.3" />
    <!-- Tests -->
    <PackageVersion Include="xunit.v3" Version="4.0.4" />
    <PackageVersion Include="xunit.runner.visualstudio" Version="4.0.2" />
    <PackageVersion Include="Microsoft.AspNetCore.Mvc.Testing" Version="10.0.0" />
    <PackageVersion Include="NetArchTest.Rules" Version="1.3.2" />
  </ItemGroup>
</Project>

```

## 4. Dependencias y Librerías del Frontend (`frontend/`)

El frontend es una **única aplicación SPA + PWA en Vue 3** compilada a archivos estáticos por Vite dentro de una etapa de compilación Docker (*multi-stage build*), utilizando *lazy-loading* (`import()`) para que los visitantes y estudiantes nunca descarguen el código del panel administrativo (`/admin/*`).

### 4.1 Dependencias de Producción (`dependencies`)

| Categoría | Paquete npm | Versión Aprobada | Propósito Exacto en Harry'S | 
| ----- | ----- | ----- | ----- | 
| **Framework UI** | `vue` | `^3.5.47` | Componentes reactivos con `<script setup lang="ts">` (Composition API). | 
| **Enrutamiento** | `vue-router` | `^5.7.1` | Navegación SPA, *guards* de UX por rol (`Visitante`, `Cliente`, `Admin`) y carga diferida de `/admin/*`. | 
| **Estado Global** | `pinia` | `^4.1.0` | Gestión tipada de sesión, carrito (líneas Regular + Remate), estado de la tienda y avisos *in-app*. | 
| **Iconografía** | `lucide-vue-next` | `^1.0.0` | Set ligero de iconos SVG con *tree-shaking* (catálogo, remate, alertas de stock, *strikes*, panel admin). | 

> **Cliente HTTP y Formateo (Sin Dependencias Extra):** Las peticiones a `/api/v1/` se implementan mediante un *wrapper* tipado sobre **`fetch` nativo** (`src/shared/api/client.ts`) con `credentials: 'include'`, cabecera `X-CSRF-TOKEN` y manejo uniforme del sobre `{code, message, details}`. Las fechas en `America/Mexico_City` y montos en MXN se formatean con las APIs estándar del navegador **`Intl.DateTimeFormat`** e **`Intl.NumberFormat`**. **Importes en centavos enteros:** la API envía y recibe importes como enteros en centavos (`1250` = $\$12.50$ MXN); el frontend suma, resta y multiplica solo con enteros (sin punto flotante ni librerías decimales) y divide entre 100 únicamente al formatear con `Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })`.

### 4.2 Dependencias de Construcción, Estilos y PWA (`devDependencies`)

| Categoría | Paquete npm | Versión Aprobada | Propósito Exacto en Harry'S | 
| ----- | ----- | ----- | ----- | 
| **Empaquetador** | `vite` | `^8.4.4` | Servidor de desarrollo HMR (proxy `/api/v1/` y `/media/`) y *build* estático de producción. | 
| **Plugin Vue** | `@vitejs/plugin-vue` | `^6.1.1` | Compilación de Single-File Components (`.vue`). | 
| **Capacidades PWA** | `vite-plugin-pwa` | `^2.0.0` | Generación automática del Web App Manifest y Service Worker (**Workbox v7**) para instalación móvil y caché offline de consulta (catálogo y códigos cortos con leyenda *"Actualizado el \[fecha y hora\]"*, `3.7`). | 
| **Estilos CSS** | `tailwindcss` + `@tailwindcss/vite` | `^4.3.5` | Diseño responsivo *mobile-first* ($\ge 360\text{ px}$) usando el motor CSS-first de Tailwind v4 con integración directa en Vite (sin PostCSS extra). | 
| **Verificación de Tipos** | `typescript` + `vue-tsc` + `@vue/tsconfig` | `^6.0.x` / `^3.4.1` / `^0.9.1` | Compilación y chequeo estricto de tipos en `.ts` y plantillas `.vue`. | 

## 5. Base de Datos y Estrategia de Persistencia

| Componente / Regla | Configuración Específica | Justificación en Harry'S | 
| ----- | ----- | ----- | 
| **Motor y Versión** | **PostgreSQL `18.7`** (`postgres:18-alpine` con volumen persistente) | Transacciones ACID estrictas, `NUMERIC(10,2)` exacto, `TIMESTAMPTZ` en UTC y bloqueos por fila. | 
| **Fuente Única de Verdad** | **Migraciones de EF Core** (`dotnet ef migrations`) | Evita desincronización entre código C# y BD; scripts en `database/` solo como respaldo documental. | 
| **Separación de Roles SQL** | `harrys_owner` (migraciones/DDL) y `harrys_app` (runtime DML) | Principio de menor privilegio: `harrys_app` no puede alterar tablas ni ejecutar `UPDATE`/`DELETE` sobre `registro_auditoria` ni `movimiento_inventario` (`3.6`, `RN-09`). | 
| **Concurrencia Crítica** | `SELECT ... FOR UPDATE` con `lock_timeout` de 2 s (HTTP) y `SKIP LOCKED` (*workers*) | Garantiza 0% de sobreventa en la última unidad (`CA-01`) y evita bloqueos en el procesamiento de `email_outbox` y expiraciones. | 
| **Sembrado Inicial (*Seeds*)** | Comando CLI integrado (`dotnet run -- seed-base`, `seed-demo`, `admin-bootstrap`, `admin-reset-totp`) | Crea el primer `ADMIN`, configuración inicial L–V, categorías base y datos de prueba reproducibles; `admin-bootstrap` y `admin-reset-totp` emiten el código de arranque y reinician el TOTP del `ADMIN` (PS-39, PS-46). | 
| **Respaldos** | `pg_dump --format=custom` ejecutado sobre el contenedor `postgres` (cron diario) y cifrado en el host con **`age`** (clave pública en el servidor, clave privada fuera de él) | Cumple objetivo de recuperación (`3.7`) con prueba mensual de restauración (`pg_restore`); retención y respaldo separado de las llaves de Data Protection según `politica-seguridad-harrys.md` (PS-29, PS-45). | 

## 6. Arquitectura de Contenedores y Servicios Externos

### 6.1 Contenedores en Desarrollo Local (`docker-compose.yml`)

| Contenedor / Servicio | Imagen / Base | Puertos Locales | Propósito | 
| ----- | ----- | ----- | ----- | 
| **`postgres`** | `postgres:18-alpine` | `127.0.0.1:5432` | Base de datos principal de desarrollo y pruebas de integración (volumen `pgdata_dev`); en el primer arranque, `database/dev-init/01-roles.sh` crea los roles `harrys_owner` y `harrys_app`. | 
| **`mailpit`** | `axllent/mailpit:v1.34.0` | `127.0.0.1:1025` (SMTP) / `127.0.0.1:8025` (Web UI) | Capturador SMTP local que reemplaza a Brevo en desarrollo para inspeccionar códigos OTP, correos de recuperación, avisos de puntos negativos y movimientos de fiado sin consumir cuota real. | 
| **`api`** *(perfil `app`; alternativa: `dotnet watch` en el host)* | `backend/Dockerfile.dev` sobre `mcr.microsoft.com/dotnet/sdk:10.0` (+ `dotnet-ef 10.0.0`, usuario no-root) | `127.0.0.1:8080` | Backend con `dotnet watch` apuntando a `postgres` y `mailpit`; volúmenes de caché NuGet, `/app/media` y `/app/keys`. | 
| **`frontend`** *(perfil `app`; alternativa: Vite en el host)* | `frontend/Dockerfile.dev` sobre `node:24-alpine` (usuario `node`) | `127.0.0.1:5173` | Servidor Vite con HMR y proxy de `/api/v1/` y `/media/` hacia `VITE_API_PROXY_TARGET` (`http://api:8080` en contenedor, `http://localhost:8080` en el host) bajo el mismo origen. | 

### 6.2 Contenedores y Servicios en Producción (`docker-compose.prod.yml`)

En producción se despliega una **topología de 3 contenedores** conectados mediante una red privada Docker (`harrys_net`), exponiendo hacia internet únicamente el contenedor `nginx` (puertos `80` y `443`):

| Contenedor / Servicio | Imagen / Proveedor | Detalle Operativo y Seguridad | 
| ----- | ----- | ----- | 
| **Contenedor `nginx`** | *Multi-stage build*: `node:24-alpine` (compila Vue PWA) $\rightarrow$ `nginx:1.28-alpine` | Sirve el *build* estático de la PWA (`/`), entrega `/media/productos/` (volumen solo lectura) con `nosniff` + `CSP`, aplica *rate limiting* perimetral, termina **TLS 1.2/1.3** (Certbot) y hace proxy de `/api/v1/` hacia `api:8080`. **Sin Node.js en ejecución.** | 
| **Contenedor `api`** | *Multi-stage build*: `dotnet/sdk:10.0` $\rightarrow$ `dotnet/aspnet:10.0-alpine` (+ `tzdata`) | Corre como usuario **no-root**, ejecuta ASP.NET Core 10 (API REST + `BackgroundService` de `email_outbox` y tareas horarias en `America/Mexico_City`), monta los volúmenes persistentes `/app/media` y `/app/keys` (llaves de Data Protection) en escritura y expone `HEALTHCHECK` en `/api/v1/health/`. | 
| **Contenedor `postgres`** | `postgres:18-alpine` | Accesible **solo en `harrys_net`** (sin puerto `5432` expuesto al exterior), con volumen persistente `pgdata_prod` y respaldos automáticos diarios vía `pg_dump`. | 
| **Servicio de Correo: Brevo** | **Brevo SMTP Relay** (`smtp-relay.brevo.com`, puerto `587` STARTTLS) | **Proveedor primario de producción** (capa gratuita de hasta **300 correos/día**). Encapsulado tras `IEmailSender` + tabla `email_outbox` para garantizar envío no bloqueante (`RN-27`). |
| **Proveedores secundarios de correo** | Capa gratuita con SMTP, en este orden tras Brevo: **Mailjet** (200/día, 6,000/mes; agrega su logo), **Mailtrap** (150/día, 4,000/mes; 1 dominio de envío), **Mailgun** (100/día, 3,000/mes; 1 dominio de envío) y **Resend** (`smtp.resend.com`; 100/día, 3,000/mes; exige dominio verificado, por lo que se habilita al contar con dominio propio). Límites tomados de las páginas oficiales de precios el 2026-12-16. | Se activan en cascada cuando el proveedor anterior agota su cuota diaria o mensual (ADR-11). Sin planes de pago. Cada proveedor requiere verificar el remitente y, con dominio propio, sus registros **SPF y DKIM**. | 
| **Política de Remitente (`no-reply`)** | `SMTP__FROM` verificado en cada proveedor de la cadena | **Con dominio propio (recomendado):** usar `no-reply@<tudominio>` tras verificar registros DNS **SPF, DKIM y DMARC** en Brevo y en cada proveedor secundario (máxima entregabilidad y claridad de buzón automático). **Etapa inicial sin dominio propio:** usar un correo dedicado verificado en Brevo como remitente temporal con nombre visible `Harry'S (No responder)` hasta adquirir dominio propio. | 
| **Hospedaje / Certificados / Backups** | VPS Linux (Ubuntu 24.04 LTS, 1–2 vCPU, 2 GB RAM, 25+ GB SSD; primera etapa reproducible en PC local con Docker Desktop/WSL2) + **Let's Encrypt (Certbot)** + respaldo cifrado externo | HTTPS obligatorio para instalar la PWA y proteger cookies `Secure`; política `restart: unless-stopped` y límites de memoria (`mem_limit`) por contenedor. | 

## 7. Stack de Pruebas, Calidad de Código y CI/CD

### 7.1 Pruebas Automatizadas

| Nivel | Herramienta / Paquete | Versión | Alcance Específico en Harry'S | 
| ----- | ----- | ----- | ----- | 
| **Unitarias y Dominio (Backend)** | `xunit.v3` + `xunit.runner.visualstudio` | `4.0.4` / `4.0.2` | Fórmulas puras: costo promedio ponderado (`RN-10`), estrategias de Remate $2 \times 1$ (`RN-13`), aritmética de sobrantes y puntos negativos (`RN-15`, `RN-21`), clasificación de ventanas (`RN-03`) y máquinas de estado (`RN-25`). | 
| **Integración y Concurrencia (Backend)** | `Microsoft.AspNetCore.Mvc.Testing` (`WebApplicationFactory`) + PostgreSQL 18 en Docker | `10.0.0` | Pruebas reales de endpoints `/api/v1/`, permisos RBAC/anti-IDOR y simulación de concurrencia real (`Task.WhenAll`) validando `CA-01` a `CA-09`. | 
| **Reglas Arquitectónicas (ADP)** | `NetArchTest.Rules` | `1.3.2` | Equivalente en .NET a `import-linter`: falla el build si un módulo base importa un módulo de dominio o si se viola el orden acíclico de capas. | 
| **Componentes y Stores (Frontend)** | `vitest` + `@vue/test-utils` + `jsdom` | `^5.1.x` / `^2.6.0` | Pruebas de carrito (mezcla Regular + Remate y tope configurable por producto, 5 por defecto), visualización de avisos *in-app* y manejo de caché offline. | 
| **Extremo a Extremo (E2E)** | `@playwright/test` | `^1.66.0` | Flujos críticos puntuales en navegador móvil/escritorio (registro OTP capturado en Mailpit, orden anticipada, venta directa y anulación del mismo día). | 

### 7.2 Calidad Estática y CI/CD

| Herramienta | Versión / Configuración | Ejecución en GitHub Actions (`.github/workflows/ci.yml`) | 
| ----- | ----- | ----- | 
| **Roslyn Analyzers + `dotnet format`** | Integrados en `.NET 10 SDK` (`<TreatWarningsAsErrors>` en dominio/CI) | Verifica estilo C#, nulabilidad estricta (`<Nullable>enable</Nullable>`) y advertencias de seguridad. | 
| **ESLint + Prettier** | `eslint ^9.x`, `eslint-plugin-vue`, `prettier ^3.x`, `eslint-config-prettier ^10.2.0` | Linting y formato consistente en `frontend/src/`. | 
| **Chequeo de Tipos Frontend** | `vue-tsc --noEmit` (`3.4.1`) | Bloquea el *merge* ante cualquier error de tipos en TypeScript o plantillas Vue. | 
| **Validación de Imágenes Docker** | `docker build` (backend y nginx/frontend) | Verifica que los `Dockerfile` multi-etapa compilen sin errores antes de fusionar a `main`. | 
| **Auditoría de Vulnerabilidades** | `dotnet list package --vulnerable --include-transitive` + `npm audit --audit-level=high` | Control de seguridad de dependencias en CI. |
| **Escaneo de Imágenes Docker** | `Trivy` (acción oficial en CI, sin instalación en el servidor) | Analiza las imágenes `nginx`, `api` y `postgres` construidas y falla el *pipeline* ante vulnerabilidades altas o críticas con corrección disponible. | 

## 8. Incorporación Progresiva de Dependencias por Entrega

Para evitar instalar o configurar paquetes antes de necesitarlos (**YAGNI**):

| Entrega | Semanas | Paquetes y Servicios que se Activan | 
| ----- | ----- | ----- | 
| **Entrega 1: Operar** | Sem 1–2 | `.NET 10`, `EF Core 10 / Npgsql 10.0.4`, `Dapper 2.1.100`, `FluentValidation 12.2.0`, `Argon2 2.0.0`, `Otp.NET 1.4.1`, `MailKit 5.1.0`, `DnsClient 1.8.0`, `ImageSharp 4.1.4`, `Serilog 10.0.0`, contenedores `postgres` + `mailpit` + `api` y `frontend` de desarrollo (perfil `app`), `Trivy` en CI (y `Brevo` configurado para pruebas de staging), `Vue 3`, `Pinia`, `Vue Router`, `Tailwind 4`, `Lucide`, `xUnit v3`, `NetArchTest`, `BackgroundService` (`OutboxWorker`, depuración de cuentas y correos), despliegue `docker-compose.prod.yml` (Nginx + API + Postgres) con HTTPS y respaldos. |
| **Entrega 2: Ordenar** | Sem 3–4 | `vite-plugin-pwa 2.0.0` (Workbox offline con marca de tiempo), tareas horarias en `BackgroundService` (`America/Mexico_City`) para apertura/cierre y expiración post-cierre, y pruebas de concurrencia `CA-01` / `CA-04`. | 
| **Entrega 3: Fidelizar** | Sem 5–6 | Sin nuevas dependencias de infraestructura: se reutilizan EF Core, `decimal` nativo, Dapper, `email_outbox` (cadena de proveedores SMTP), el despliegue productivo de la Entrega 1 y `Playwright 1.66.0` para validación E2E de cierre del proyecto. | 

## 9. Exclusiones Tecnológicas Explícitas (Anti-Sobreingeniería)

Las siguientes tecnologías quedan **explícitamente excluidas** del proyecto para proteger el plazo de 6 semanas y el principio **KISS / YAGNI**:

| Tecnología Excluida | Motivo Técnico de Exclusión en Harry'S | Alternativa Adoptada | 
| ----- | ----- | ----- | 
| **Kubernetes / Docker Swarm** | Complejidad operativa desproporcionada para un servidor único con 3 contenedores. | **Docker Compose** en servidor único (`nginx`, `api`, `postgres`). | 
| **Redis / Memcached** | Agrega un contenedor y servicio extra en memoria innecesario para decenas de estudiantes universitarios. | PostgreSQL 18 (sesiones + `email_outbox`) y `RateLimiter` en memoria del proceso único. | 
| **Hangfire / Quartz.NET / RabbitMQ / MassTransit** | Sobredimensionados para 1 contenedor monolítico con 3 tareas programadas simples y una cola de correos ligera. | `BackgroundService` + `PeriodicTimer` nativo de .NET 10 + tabla `email_outbox` con `SKIP LOCKED`. | 
| **MediatR / AutoMapper** | Introducen indirección, reflexión innecesaria y complejidad de depuración en un monolito individual. | Servicios directos por módulo (`Services/`) y métodos de mapeo explícitos en C# (fáciles de rastrear). | 
| **SignalR / WebSockets** | No se requiere actualización en milisegundos de mapas masivos; agrega complejidad de estado de conexiones. | API REST JSON estándar con recarga bajo demanda y `FOR UPDATE` con `lock_timeout` al confirmar. | 
| **Axios / Moment.js / Day.js** | Pesos innecesarios cuando el navegador ya provee `fetch` e `Intl.*` de forma nativa. | *Wrapper* propio ligero sobre `fetch` + `Intl.DateTimeFormat` / `Intl.NumberFormat`. | 
| **SDKs de Pasarelas (Stripe, Mercado Pago)** | Fuera del alcance `4.4` (todos los cobros son presenciales y físicos). | Registro de método físico (efectivo, terminal externa, transferencia manual, fiado). | 
| **Librerías de QR, PDF o Excel (`QuestPDF`, `EPPlus`, `html5-qrcode`)** | Fuera del alcance `4.2` y `RN-23` (identificación por código corto sin QR y sin exportación de reportes). | Código corto único alfanumérico visible en PWA/offline (sin envío por correo electrónico). | 
| **OAuth / Proveedores de Identidad Externos (Auth0, Google Auth)** | Fuera del alcance `4.3`. | Cookies `HttpOnly` + Argon2id + validación DNS/MX y OTP propio. | 

## 10. Política de Bloqueo de Versiones y Variables de Entorno

1. **Reproducibilidad exacta:**

   * En `backend/`, todas las versiones quedan centralizadas en `Directory.Packages.props` y bloqueadas mediante `packages.lock.json` (`<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>`).

   * En `frontend/`, se comitea siempre `package-lock.json` y se ejecuta `npm ci` en CI y en el `Dockerfile` multi-etapa.

   * En contenedores, se fijan la versión mayor o menor de las imágenes base (`postgres:18-alpine`, `nginx:1.28-alpine`, `axllent/mailpit:v1.34.0`, `dotnet/aspnet:10.0-alpine`) y, en producción, también su *digest* (`@sha256:`). En desarrollo se aceptan etiquetas que reciben parches (`postgres:18-alpine`, `node:24-alpine`, `dotnet/sdk:10.0`).

2. **Aislamiento de secretos (`.env.example`):**

   * El repositorio incluirá únicamente `.env.example` documentando las claves requeridas sin valores reales:

     * Base de datos: `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`, `HARRYS_OWNER_PASSWORD`, `HARRYS_APP_PASSWORD` (roles creados por `database/dev-init/01-roles.sh` en desarrollo), `CONNECTION_STRINGS__DEFAULT` (con rol `harrys_app`) y `CONNECTION_STRINGS__MIGRATIONS` (con rol `harrys_owner`).

     * Correo (cadena de proveedores; en local un único proveedor Mailpit): por cada proveedor `N` en orden de prioridad (`0` = Brevo), `SMTP__PROVIDERS__N__NAME`, `SMTP__PROVIDERS__N__HOST` (`mailpit` en dev / `smtp-relay.brevo.com` en prod para `0`), `SMTP__PROVIDERS__N__PORT` (`1025` en dev / `587` en prod), `SMTP__PROVIDERS__N__USE_STARTTLS`, `SMTP__PROVIDERS__N__USER`, `SMTP__PROVIDERS__N__PASS`, `SMTP__PROVIDERS__N__DAILY_LIMIT` (`300` Brevo, `200` Mailjet, `150` Mailtrap, `100` Mailgun, `100` Resend), `SMTP__PROVIDERS__N__MONTHLY_LIMIT` (vacío en Brevo; `6000`, `4000`, `3000` y `3000` en los secundarios) y `SMTP__PROVIDERS__N__QUOTA_RESET` (hora y zona de reinicio de cuota); globales: `SMTP__P1_RESERVE` (correos reservados para prioridad 1), `SMTP__FROM` (`no-reply@<dominio>` o remitente verificado en cada proveedor) y `SMTP__FROM_NAME` (`Harry'S`).

     * Aplicación: `TZ=America/Mexico_City`, `APP__TIMEZONE=America/Mexico_City`, `APP__MEDIA_ROOT=/app/media`, `APP__KEYS_ROOT=/app/keys`, `AUTH__COOKIE_SECURE`, `ADMIN_SEED__EMAIL`, `ADMIN_SEED__USERNAME` y `ADMIN_SEED__PASSWORD`; frontend: `VITE_API_PROXY_TARGET`.

   * Los archivos `.env` reales y `appsettings.Development.json` con secretos locales quedarán excluidos en `.gitignore`.

   * **Secretos como archivos (S-19):** En producción, los valores secretos (`POSTGRES_PASSWORD`, contraseñas de `harrys_owner` y `harrys_app`, `SMTP__PROVIDERS__N__PASS`, `ADMIN_SEED__PASSWORD` y el certificado que protege las llaves de Data Protection) no viajan como variables de entorno: se montan como *secrets* de Docker Compose en `/run/secrets/` (solo lectura) y ASP.NET Core los lee con el proveedor de configuración *key-per-file* incluido en el *framework*. Las variables de entorno quedan para configuración no secreta. La política de seguridad (`politica-seguridad-harrys.md`) define permisos y rotación.

## 11. Historial de Cambios

* **1.7:** cifrado de respaldos con `age`, volumen `/app/keys`, escaneo de imágenes con `Trivy`, `Otp.NET` en la Entrega 1, límites del segundo factor (auditorías del 2026-12-16) y contenedores de desarrollo `api` y `frontend` con perfil `app`; fila de `dotnet-ef`, comandos `admin-bootstrap` y `admin-reset-totp`, certificado de Data Protection como *secret* y *digest* de imágenes en producción (re-auditorías v3 y v4).
* **1.6:** `Otp.NET 1.4.1` para la verificación en dos pasos y llaves de Data Protection persistidas.
* **1.5:** secretos de producción como archivos montados (*secrets* de Docker).
* **1.4 y anteriores:** cadena de proveedores de correo, importes en centavos y alineación de versiones de paquetes.