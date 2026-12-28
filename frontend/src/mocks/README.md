# Mocks aislados de frontend (`frontend/src/mocks/`)

Esta carpeta contiene mocks en memoria para los módulos actuales del frontend. Están completamente desacoplados de vistas, stores y clientes API, y **no se incluyen en el build de producción** (se cargan con `import()` dinámico solo cuando `import.meta.env.DEV && import.meta.env.VITE_USE_MOCKS === 'true'`).

## Activar todos los mocks

En PowerShell:

```powershell
$env:VITE_USE_MOCKS='true'; npm run dev
```

O creando `frontend/.env.local` (ignorado por Git):

```env
VITE_USE_MOCKS=true
```

## Activar solo algunos módulos

Define `VITE_MOCK_MODULES` con una lista separada por comas. Las rutas de los módulos no listados pasan directo al backend real.

```env
VITE_USE_MOCKS=true
VITE_MOCK_MODULES=catalogo,auth,admin-inventario,admin-horarios,admin-cuentas,admin-reportes,admin-ventas
```

Módulos disponibles:

- `catalogo` — `/api/v1/catalogo`, `/estado-tienda`, `/datos-bancarios`
- `auth` — `/api/v1/auth/*` (iniciar sesión con cualquier identificador que contenga `admin` entra como `ADMIN`; cualquier otro entra como `CLIENTE`)
- `admin-ventas` — `/api/v1/admin/ventas-directas*`
- `admin-inventario` — `/api/v1/admin/inventario/*`
- `admin-horarios` — `/api/v1/admin/horarios*`
- `admin-configuracion` — `/api/v1/admin/configuracion*`
- `admin-cuentas` — `/api/v1/admin/cuentas*`
- `admin-reportes` — `/api/v1/admin/reportes/*`
- `admin-avisos` — `/api/v1/admin/avisos/outbox`

## Desactivar los mocks

Quita `VITE_USE_MOCKS` (o pon `VITE_USE_MOCKS=false`) y reinicia `npm run dev`.
