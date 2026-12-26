---
name: "Harry´S — Modo claro Gipsy Danger"
description: "Sistema de diseño industrial-táctico sobre lienzo hueso con placas blindadas navales, acento ámbar y señalética holográfica cian para la tienda estudiantil y consola administrativa de Harry´S."
colors:
  amber-core: "#ffae55"
  amber-hot: "#ffd08a"
  amber-deep: "#a85312"
  amber-bone: "#9a4b04"
  holo-cyan: "#8ee8ff"
  cyan-signal: "#79cfd1"
  cyan-neon: "#5ef0f5"
  cyan-bone: "#0e6274"
  naval-hull: "#11263b"
  naval-hull-elevated: "#1a3550"
  armor-plate: "#0f2134"
  midnight-chassis: "#0b1826"
  void-console: "#060e18"
  bone-canvas: "#f4f0e5"
  bone-well: "#e6e0d2"
  bone-note: "#eae4d6"
  ink-bone: "#11263b"
  muted-bone: "#465866"
  mist-dark: "#9ab0bd"
  ok-dark: "#4fd1a5"
  ok-bone: "#166534"
  alert-dark: "#ff5c78"
  alert-bone: "#a61b34"
typography:
  display:
    fontFamily: "'Big Shoulders Stencil Display', 'Arial Narrow', Impact, sans-serif"
    fontSize: "2.5rem"
    fontWeight: 900
    lineHeight: 0.9
    letterSpacing: "0.04em"
  headline:
    fontFamily: "'Big Shoulders Stencil Display', 'Arial Narrow', Impact, sans-serif"
    fontSize: "1.75rem"
    fontWeight: 800
    lineHeight: 1.0
    letterSpacing: "0.05em"
  title:
    fontFamily: "'Big Shoulders Stencil Display', 'Arial Narrow', Impact, sans-serif"
    fontSize: "1.5rem"
    fontWeight: 800
    lineHeight: 1.0
    letterSpacing: "0.05em"
  body:
    fontFamily: "'Chakra Petch', 'Segoe UI', system-ui, sans-serif"
    fontSize: "0.875rem"
    fontWeight: 400
    lineHeight: 1.45
    letterSpacing: "0em"
  label:
    fontFamily: "'JetBrains Mono', Consolas, monospace"
    fontSize: "0.6875rem"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "0.14em"
  mono:
    fontFamily: "'JetBrains Mono', Consolas, monospace"
    fontSize: "0.875rem"
    fontWeight: 700
    lineHeight: 1.2
    letterSpacing: "0.04em"
rounded:
  none: "0px"
  chamfer-sm: "8px"
  chamfer-md: "10px"
  chamfer-lg: "14px"
  full: "50%"
spacing:
  xs: "4px"
  sm: "8px"
  md: "12px"
  base: "16px"
  lg: "24px"
  xl: "32px"
components:
  button-primary:
    backgroundColor: "{colors.amber-core}"
    textColor: "{colors.void-console}"
    typography: "{typography.body}"
    rounded: "{rounded.chamfer-md}"
    padding: "0 22px"
    height: "44px"
  button-secondary:
    backgroundColor: "{colors.naval-hull-elevated}"
    textColor: "{colors.bone-canvas}"
    typography: "{typography.body}"
    rounded: "{rounded.chamfer-md}"
    padding: "0 22px"
    height: "44px"
  button-outline:
    backgroundColor: "transparent"
    textColor: "{colors.holo-cyan}"
    typography: "{typography.body}"
    rounded: "{rounded.chamfer-md}"
    padding: "0 22px"
    height: "44px"
  button-danger-outline:
    backgroundColor: "transparent"
    textColor: "{colors.alert-bone}"
    typography: "{typography.body}"
    rounded: "{rounded.chamfer-md}"
    padding: "0 22px"
    height: "44px"
  button-ghost:
    backgroundColor: "transparent"
    textColor: "{colors.ink-bone}"
    typography: "{typography.body}"
    rounded: "{rounded.chamfer-md}"
    padding: "0 22px"
    height: "44px"
  plate-card:
    backgroundColor: "{colors.armor-plate}"
    textColor: "{colors.bone-canvas}"
    rounded: "{rounded.chamfer-lg}"
    padding: "16px 20px"
  tag-amber:
    backgroundColor: "{colors.amber-core}"
    textColor: "{colors.void-console}"
    typography: "{typography.label}"
    rounded: "{rounded.none}"
    padding: "4px 11px"
  tag-cyan:
    backgroundColor: "{colors.naval-hull}"
    textColor: "{colors.holo-cyan}"
    typography: "{typography.label}"
    rounded: "{rounded.none}"
    padding: "4px 11px"
  input-search:
    backgroundColor: "{colors.bone-well}"
    textColor: "{colors.ink-bone}"
    typography: "{typography.body}"
    rounded: "{rounded.none}"
    padding: "0 14px"
    height: "44px"
  topbar-admin:
    backgroundColor: "{colors.naval-hull}"
    textColor: "{colors.bone-canvas}"
    padding: "0 28px"
    height: "72px"
---

# Design System: Harry´S — Modo claro Gipsy Danger

## Overview

**Creative North Star: "Consola Jaeger a Luz de Día"**

Harry´S combina la claridad de un lienzo claro tipo papel hueso (`#f4f0e5`) con la precisión operativa de placas blindadas en acero naval (`#11263b` / `#0f2134` / `#060e18`), acentos ámbar para decisiones y dinero, y líneas holográficas cian reservadas para foco, estado activo y códigos cortos. La base visual oficial surge de `docs/design/mockups/harrys-gipsy/05-admin-gipsy-claro.html` (panel administrativo) y `docs/design/mockups/harrys-gipsy/06-tienda-gipsy-claro.html` (tienda estudiantil).

El sistema sirve a dos superficies bajo el modo **Operate**: una tienda ágil para estudiantes en móvil (`360px+`) y desktop, y una consola administrativa de alta densidad para operar entregas por ventana, venta directa, inventario y finanzas. Ninguna decoración compite con la lectura rápida de precios en `MXN`, stock disponible o códigos cortos de entrega.

**Estrategia multi-tema:** Todo color, superficie y borde debe consumirse mediante propiedades CSS semánticas mapeadas en `@theme` de Tailwind CSS 4 (`frontend/src/app/style.css`). Las demás propuestas en `docs/design/mockups/` (`03`/`04` oscuro, `harrys-crimson`, `harrys-karasuno`, `harrys-tacit-ronin`, `harrys-gipsy-v2`) quedan reservadas como futuros temas intercambiables sin reescribir componentes Vue.

**Key Characteristics:**
- Lienzo hueso de alto descanso visual con componentes de datos encapsulados en placas oscuras biseladas.
- Doble juego de tintas semánticas: brillantes sobre placa oscura y oscurecidas (`*-bone`) sobre lienzo hueso para garantizar WCAG AA (`≥ 4.5:1`).
- Geometría angular con chaflanes en esquina (`clip-path`), trazos rectos de `2px` en íconos y corchetes HUD de `1px` únicamente en paneles clave.
- Ámbar reservado para acciones primarias, totales y puntos; cian reservado para foco, navegación activa y códigos cortos.

## Colors

La paleta separa estrictamente el **lienzo claro** de las **placas operativas oscuras** y asigna tintas dedicadas por fondo para mantener contraste AA en toda la interfaz.

### Primary
- **Ámbar Núcleo (`amber-core`)**: Acción primaria (CTA de confirmar, cobrar, entregar), totales en dinero `MXN`, saldo de puntos y medidores de consumo sobre superficies oscuras.
- **Ámbar Tinta sobre Hueso (`amber-bone`)**: Equivalente de alto contraste (`≥ 4.5:1`) para precios, etiquetas destacadas y avisos sobre lienzo hueso (`#f4f0e5`).
- **Ámbar Caliente (`amber-hot`) / Profundo (`amber-deep`)**: Reservados para el degradado del emblema del reactor (`.core`) y estados activos de botones primarios.

### Secondary
- **Cian Holográfico (`holo-cyan`)**: Indicador de selección activa (pestaña, tarjeta centrada del abanico, ventana en curso), códigos cortos de entrega y corchetes HUD en placas oscuras.
- **Cian Señal (`cyan-signal`) / Neón (`cyan-neon`)**: Metadatos técnicos, costuras translúcidas (`rgba(121, 207, 209, 0.12)`) e íconos informativos sobre fondo oscuro.
- **Cian Tinta sobre Hueso (`cyan-bone`)**: Equivalente AA para encabezados técnicos, bordes de foco e íconos informativos directos sobre lienzo hueso.

### Neutral
- **Lienzo Hueso (`bone-canvas`)**: Fondo principal de aplicación en desktop y PWA.
- **Pozo Hueso (`bone-well`) / Nota Hueso (`bone-note`)**: Contenedores de controles segmentados, buscadores y avisos directos sobre hueso.
- **Casco Naval (`naval-hull`)**: Barra superior (`topbar`), cabecera PWA (`phead`) y chips activos sobre hueso.
- **Casco Elevado (`naval-hull-elevated`)**: Botones secundarios, etiquetas neutras sólidas y segmentos activos en modo oscuro.
- **Placa Blindada (`armor-plate`)**: Superficie estándar de tarjetas KPI, tablas, tarjetas de orden y recompensas.
- **Chasis Medianoche (`midnight-chassis`) / Consola Vacío (`void-console`)**: Superficies de mayor profundidad para paneles de cobro, carrito lateral, barra inferior PWA (`bnav`), barra de pago (`paybar`) y encabezado del sistema.
- **Tinta sobre Hueso (`ink-bone`) / Secundaria (`muted-bone`)**: Texto principal y secundario directo sobre hueso.
- **Niebla (`mist-dark`)**: Texto secundario, encabezados de tabla y metadatos sobre placas oscuras.

### Semánticos de Estado
- **Operativo / Stock OK**: `ok-dark` sobre placa oscura; `ok-bone` sobre lienzo hueso.
- **Alerta / Stock Bajo / Destructivo / Negativo**: `alert-dark` sobre placa oscura; `alert-bone` sobre lienzo hueso.

### Named Rules
- **Regla de la Doble Tinta.** Nunca usar `amber-core`, `holo-cyan`, `ok-dark` ni `alert-dark` como texto directo sobre `bone-canvas`; sobre fondo claro usar siempre sus pares `amber-bone`, `cyan-bone`, `ok-bone` y `alert-bone`.
- **Regla del Acento Único.** El ámbar señala dinero, puntos y la acción principal de la pantalla (`≤ 10%` del área visible); el cian señala estado activo y telemetría. No mezclar ambos en el mismo botón.

## Typography

**Display / Headline Font:** `Big Shoulders Stencil Display` (fallback: `'Arial Narrow', Impact, sans-serif`)  
**Body / UI Font:** `Chakra Petch` (fallback: `'Segoe UI', system-ui, sans-serif`)  
**Label / Mono Font:** `JetBrains Mono` (fallback: `Consolas, monospace`)

**Character:** Esténcil condensado e industrial para títulos y cifras de alto impacto, emparejado con una sans geométrica legible (`Chakra Petch`) para operación diaria y monoespaciada (`JetBrains Mono`) para códigos cortos, horarios, cantidades e importes tabulares.

### Hierarchy
- **Display** (`900`, `40px` / `2.5rem` desktop y `28px` móvil, `line-height: 0.9`, `uppercase`, `tracking: 0.04em`): Título principal de pantalla (`h1`), KPIs (`38px` / `30px` móvil) y totales de cobro (`44px`–`48px`).
- **Headline / Title** (`800`, `24px`–`28px`, `line-height: 1.0`, `uppercase`, `tracking: 0.05em`): Encabezados de panel (`h2`), palabra de marca y título de producto centrado en el abanico.
- **Body** (`400`–`600`, `14px` / `0.875rem`, `line-height: 1.45`): Nombres de productos, filas de tabla, descripciones, notas y formularios.
- **Label** (`700`, `11px` / `0.6875rem`, `uppercase`, `tracking: 0.14em`, `JetBrains Mono`): Sobretítulos de contexto (fecha, horario, corte), encabezados de tabla (`th`), tags y metadatos.
- **Mono** (`700`, `14px`–`18px`, `JetBrains Mono`): Códigos cortos de entrega (hasta `84px` en pantalla de comprobante), columnas numéricas, precios unitarios y relojes de ventana.

### Named Rules
- **Regla de Cifras Tabulares.** Todo importe en `MXN` (formateado con `Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })`), stock, contador de tiempo y código corto debe renderizarse en `JetBrains Mono` o con `font-variant-numeric: tabular-nums` y alineación a la derecha en tablas.

## Layout

- **Baseline móvil obligatoria:** Toda vista debe operar sin desbordamiento horizontal desde **`360px`** (`min-w-0` en hijos flex/grid, sin anchos fijos en contenedores).
- **Desktop (`≥ 1024px`, referencia `1440px`):**
  - Barra superior fija de `72px` (`topbar-admin` / navegación de tienda) con línea inferior bicolor (ámbar en el bloque de marca, cian en el resto).
  - Cabecera de página (`pagebar`, padding `22px 32px 14px`) con título, subtítulo operativo y barra de herramientas/filtros.
  - Cuerpo principal (`padding: 8px 32px 24px`, `gap: 16px`): cuadrícula de 4 KPIs cuando aplica y vista dividida `minmax(0, 1fr) 360px` (contenido principal + panel lateral de carrito, cobro o ventanas).
- **Móvil / PWA (`360px`–`767px`, referencia `390px`):**
  - Cabecera compacta en `naval-hull` (`phead`) con franja de estado operativo o modo offline.
  - Cuerpo con `padding: 14px 16px 18px` y `gap: 12px`; tarjetas KPI en 2 columnas (`1fr 1fr`).
  - Barra de navegación inferior fija (`bnav`, `80px` incluyendo `safe-area-inset-bottom`, máximo 5 destinos) sobre `void-console` con línea superior `holo-line`.
  - Barra pegajosa de acción/cobro (`paybar` / `cartbar`) por encima del `bnav` cuando hay ítems activos.

## Elevation & Depth

El sistema es **plano por capas tonales** (sin sombras difusas ambientales sobre elementos internos). La jerarquía se construye por contraste de superficie:

1. **Nivel 0 (Lienzo):** `bone-canvas` (`#f4f0e5`) y `bone-well` (`#e6e0d2`).
2. **Nivel 1 (Estructura):** `naval-hull` (`#11263b`) para navegación y `armor-plate` (`#0f2134`) para tarjetas y tablas, delimitadas con borde interior de `1px` (`seam`).
3. **Nivel 2 (Consola crítica):** `void-console` (`#060e18`) para carrito, cobro, barra inferior PWA y panel de ventanas.
4. **Nivel 3 (Foco y estado activo):** Borde `1px` en `holo-cyan` con resplandor contenido (`0 0 12px rgba(142, 232, 255, 0.18)`) y línea lateral de `2px` en filas o tarjetas resaltadas.

### Named Rules
- **Regla de Profundidad por Tono, No por Sombra.** No aplicar `drop-shadow` ni sombras grises genéricas a tarjetas sobre hueso; la placa oscura con costura de `1px` ya establece el plano. Reservar el brillo (`holo-glow`) únicamente para el ítem activo, el código corto y los corchetes HUD.

## Shapes

- **Sin esquinas redondeadas genéricas (`border-radius: 0`):** Los contenedores, botones, inputs y tarjetas usan **chaflanes diagonales a 45°** mediante `clip-path`:
  - Botones: chaflán diagonal en esquina superior izquierda e inferior derecha (`10px`).
  - Placas (`plate`): chaflán único en esquina superior derecha (`14px` desktop, `10px`–`12px` móvil, `8px` tarjetas compactas).
  - Avatares: chaflán de `8px`.
- **Círculos reservados:** Solo el emblema del reactor (`.core`) y la retícula de comprobante (`.reticle`) usan `border-radius: 50%`.
- **Íconos:** Geometría angular con trazo de `2px`, `stroke-linecap: square` y `stroke-linejoin: miter` (`20px` estándar, `16px` en topbar, `22px` en bottom nav).
- **Franja de peligro (`.hazard`):** Patrón diagonal de `3px`–`8px` alternando `void-console` y `amber-core`, permitido **exclusivamente** en la barra de cobro (`paybar`) o alertas críticas de pausa de emergencia.

## Components

### Buttons
Táctiles, de alto contraste y área mínima accesible (`min-height: 44px`, variante compacta `34px` solo en listas densas de desktop).
- **Shape:** Chaflán diagonal de `10px` en esquinas opuestas (`clip-path`).
- **Primary:** Fondo `amber-core`, texto `void-console`, `Chakra Petch 700 13px uppercase tracking 0.1em`.
- **Secondary:** Fondo `naval-hull-elevated`, texto `bone-canvas`.
- **Outline (sobre placa oscura):** Transparente con borde interior `1px` `holo-line` y texto `holo-cyan`. Sobre hueso usar fondo `rgba(17, 38, 59, 0.05)`, texto `ink-bone` y borde `1.5px` `naval-hull`.
- **Danger Outline:** Sobre hueso usa texto y borde `1.5px` `alert-bone` con tintado `rgba(166, 27, 52, 0.08)`; sobre placa oscura usa `alert-dark`.
- **States:** `:hover` incrementa luminosidad o borde `holo-cyan`; `:focus-visible` muestra anillo visible de alto contraste (`2px solid cyan-bone` sobre hueso, `holo-cyan` sobre oscuro); `:disabled` reduce contraste manteniendo legibilidad y `cursor: not-allowed`.

### Tags & Status Chips
Etiquetas rectangulares sin radio (`4px 11px`, `JetBrains Mono 700 11px uppercase`).
- **Estados:** `amber` (acción/destacado), `cyan` (ventana activa/filtro seleccionado), `ok` (entregada/stock sano), `danger` (expirada/stock crítico/strike), `steel` (categoría/neutro sólido), `neutral` (borde sutil).

### Cards / Armor Plates (`.plate`)
Superficie contenedora principal en `armor-plate` (`#0f2134`) con chaflán superior derecho (`14px`) y costura interior de `1px`.
- **Variante `.plate.hud`:** Agrega corchetes de `14px × 14px` en `holo-cyan` en las esquinas superior izquierda e inferior derecha. Usarla solo en paneles protagonistas (comprobante, resumen de operación, tarjeta destacada), no en cada fila de lista.

### Inputs, Search & Segmented Controls
- **Search / Text Inputs:** Altura `44px`, sin bordes redondeados; sobre hueso usan fondo `rgba(17, 38, 59, 0.06)` con línea inferior de `2px` en `naval-hull`; sobre oscuro usan fondo transparente con línea inferior `1px` en `holo-line`.
- **Segmented Control (`.seg`):** Contenedor con borde `1px`, opción activa con fondo `naval-hull` (sobre hueso) o `naval-hull-elevated` (sobre oscuro) e indicador inferior de `2px` en `holo-cyan`.
- **Stepper:** Controles `- / cantidad / +` de `34px × 34px` (`44px` en táctil móvil) con divisores internos de `1px` y número en `JetBrains Mono`.

### Navigation
- **Desktop Topbar (`72px`):** Fondo `naval-hull`, marca a la izquierda, enlaces en `Chakra Petch 600 12px uppercase` con línea inferior `2px` en `holo-cyan` en el enlace activo, y controles de estado/cuenta a la derecha.
- **PWA Bottom Nav (`80px`):** Fondo `void-console`, borde superior `1px` `holo-line`, ícono `22px` + etiqueta `11px uppercase`; pestaña activa marcada con línea superior `2px` en `holo-cyan`.

### Signature Components
- **Catálogo en Abanico (`.fan`):** Carrusel semicircular donde tocar una tarjeta lateral la centra y tocar la tarjeta central agrega `1` unidad al carrito (respetando tope de `5` piezas por producto, `RN-07`). Tarjetas agotadas aplican escala de grises + etiqueta `alert` y bloquean selección. Soporta navegación por teclado y enfoque visible (`:focus-visible`).
- **Medidor Segmentado (`.meter`):** Barra de `4px` de altura en celdas discretas (`6px` llenos, `2px` vacíos) en variantes ámbar (capacidad/puntos), cian (tiempo de gracia) o alerta (riesgo/stock bajo).
- **Comprobante de Código Corto (`.codepanel`):** Panel `.plate.hud` centrado con retícula (`.reticle.big`), código en `JetBrains Mono 700` a gran escala (`84px` desktop, escalado fluido en `360px`), barra de tiempo de expiración por ventana (`v2.13`) y acciones permitidas (reasignar o cancelar).

## Do's and Don'ts

### Do:
- **Do** consumir todos los colores mediante variables CSS semánticas en `@theme` para permitir los temas futuros (`gipsy-oscuro`, `crimson`, `karasuno`, `tacit-ronin`) sin editar componentes.
- **Do** verificar contraste WCAG AA (`≥ 4.5:1`) por separado en elementos sobre hueso (`*-bone`) y elementos sobre placas oscuras.
- **Do** mantener toda pantalla usable desde `360px` de ancho sin scroll horizontal y con áreas táctiles mínimas de `44px × 44px` en acciones primarias.
- **Do** mostrar siempre la leyenda *"Actualizado el [fecha y hora]"* en la franja offline (`strip.offline`) cuando el usuario consulte catálogo o códigos cortos sin conexión.
- **Do** formatear todo importe en `MXN` con `Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' })` y evaluar horarios/ventanas en `America/Mexico_City`.

### Don't:
- **Don't** usar `border-radius` redondeados genéricos (`rounded-lg`, `rounded-xl`) en tarjetas, botones o inputs; el lenguaje de forma del tema es biselado/angular.
- **Don't** colocar texto en `amber-core` (`#ffae55`) o `holo-cyan` (`#8ee8ff`) directamente sobre el lienzo hueso (`#f4f0e5`): falla contraste AA.
- **Don't** abusar de la franja diagonal `.hazard` ni de los corchetes `.plate.hud`; pierden señalética si aparecen en cada componente.
- **Don't** inventar controles fuera del alcance de `docs/alcance-harrys.md` §4 (botones de pago en línea, códigos QR/barras, inicio con Google/OAuth, switches de notificaciones push o selector de múltiples administradores).
- **Don't** usar `v-html` en Vue ni hardcodear hexadecimales fuera del archivo central de tokens.
