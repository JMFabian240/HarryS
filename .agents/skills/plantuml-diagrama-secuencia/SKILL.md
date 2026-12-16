---
name: plantuml-diagrama-secuencia
description: Reglas UML 2.5.1 para crear, revisar y verificar diagramas de secuencia en PlantUML a partir de los casos de uso, diagramas de robustez y reglas de Harry´S. Úsala siempre que se cree, edite, revise o renderice un diagrama de secuencia, de interacción o de flujo de mensajes entre actor, interfaz, controlador, entidades y servicios externos (SMTP/API, Cron), en docs/diagramas-uml/diagramas-de-secuencia/ o en cualquier .puml con lifelines, aunque el usuario solo diga "flujo", "interacción" o "secuencia".
---

# Diagramas de secuencia UML 2.5.1 en PlantUML — Harry´S

Un diagrama de secuencia muestra **quién envía qué mensaje a quién y en qué orden** para cumplir un caso de uso o regla de negocio. En Harry´S sigue el flujo ICONIX posterior al diagrama de robustez: cada objeto del diagrama de robustez se convierte en una *lifeline* y cada controlador en uno o más mensajes. Nunca contradice `docs/alcance-harry_s.md`.

## 1. Fuentes y ubicación

| Qué | Dónde |
| :-- | :-- |
| Casos de uso / flujos a modelar | `docs/diagramas-uml/diagramas-de-caso-uso/NN_*.puml` (si existen) o flujos de `docs/alcance-harry_s.md` |
| Objetos participantes | `docs/diagramas-uml/diagramas-de-robustez/RBNN_*.puml` (mismo `NN`) |
| Contratos API (cuando existan) | `docs/api/` |
| Arquitectura y stack (cuando existan) | `docs/arquitectura.md`, `docs/stack-tecnologico.md` |
| Estados y transiciones | `docs/alcance-harry_s.md` (`RN-25`) y `docs/maquinas-de-estado.md` (cuando exista) |
| Reglas de negocio y criterios | `docs/alcance-harry_s.md` (`RN-01`–`RN-27`, `CA-01`–`CA-08`) |
| Salida | `docs/diagramas-uml/diagramas-de-secuencia/SDNN_<tema>.puml` con `@startuml SDNN_<tema>` |

- `NN` coincide con el diagrama de casos de uso o robustez de origen (`01` → `SD01_registro_y_cuentas.puml`).
- **No inventes** funcionalidades fuera del alcance (Sección 4 de `docs/alcance-harry_s.md`, como pasarelas en línea, QR/barras o push nativas). Si aún no existe contrato de API en `docs/api/`, modela las operaciones lógicas de servicio y deja una `note` indicando que el endpoint queda por definir.
- Solo se versiona el `.puml`; los PNG/SVG de verificación van a `$env:TEMP\puml-out`.

## 2. Participantes (de izquierda a derecha)

Ordena las *lifelines* según el flujo, para que las flechas avancen a la derecha y regresen a la izquierda:

| Orden | Tipo | PlantUML | En Harry´S |
| :-- | :-- | :-- | :-- |
| 1 | Actor primario | `actor "Cliente registrado" as C` | Visitante, Cliente registrado, Administrador, Planificador Cron |
| 2 | Interfaz | `boundary "CarritoView" as UI` | Vistas públicas o del panel administrativo (`TiendaView`, `PanelAdminView`, etc.) |
| 3 | Control | `control "OrdenesService" as CTL` | Servicios/casos de uso del dominio (`CuentasService`, `OrdenesService`, `InventarioService`, `FidelidadService`, `FiadoService`) |
| 4 | Entidades | `entity "Orden" as ORD` | Entidades de `docs/alcance-harry_s.md` / `diagrama-clases-dominio.puml` |
| 5 | Sistemas externos / asíncronos | `participant "DNS/MX" as DNS <<sistema>>`, `queue "ColaCorreo" as Q`, `participant "Correo SMTP/API" as MAIL <<sistema>>` | Siempre a la derecha |

- Usa los **mismos nombres** que el diagrama de robustez del mismo `NN`.
- Un actor solo intercambia mensajes con una **boundary** (nunca con control o entidades). Los disparadores programados (`Planificador Cron`) entran también por su boundary de tarea programada.
- Agrupa por frontera con `box "Vista Pública" #FFFFFF ... end box` y `box "Consola Admin"` cuando el diagrama mezcle ambos flujos.

## 3. Mensajes (notación UML 2.5.1)

| Mensaje | Notación UML | PlantUML | Uso |
| :-- | :-- | :-- | :-- |
| Síncrono | Línea continua, punta rellena | `A -> B : op()` | Petición de vista/API, llamada a servicio, lectura/escritura transaccional |
| Asíncrono | Línea continua, punta abierta | `A ->> B : evento` | Encolar correo transaccional no bloqueante (`RN-27`), registrar aviso in-app |
| Respuesta | Línea discontinua, punta abierta | `B --> A : resultado` | Respuesta de operación, código corto o error de negocio |
| Creación | Mensaje a la cabecera de la nueva lifeline | `A -> B ** : create` | Objeto creado durante la interacción (opcional) |
| Destrucción | X al final de la lifeline | `destroy B` | Raro; solo si la fuente lo describe (ej. depuración 24–48 h) |
| Mensaje a sí mismo | Bucle sobre la lifeline | `CTL -> CTL : calcular promedio ponderado` | Validación o cálculo interno |

Reglas:
- Si ya existe contrato en `docs/api/`, etiqueta las peticiones con ruta y payload (`POST /... {datos}`) y respuestas con código y clave (`201 {codigo_corto}`, `409 STOCK_INSUFICIENTE`); si aún no existe contrato, usa nombres claros de operación (`confirmarOrden(items, ventanaId)`).
- Usa `autonumber` siempre. Activa con `++` al enviar y desactiva con `--` al responder; no actives cada micro-paso.
- Importes monetarios en `MXN` (aritmética exacta, sin punto flotante) e instantes evaluados en zona horaria oficial **`America/Mexico_City`** (anótalo cuando aplique, sin repetirlo en cada flecha).

## 4. Fragmentos combinados

| Operador | Semántica UML 2.5.1 | PlantUML |
| :-- | :-- | :-- |
| `alt` | Alternativas excluyentes; cada operando con guarda | `alt [stock libre >= cantidad]` … `else [stock insuficiente]` … `end` |
| `opt` | Se ejecuta solo si la guarda es verdadera | `opt [incluye línea de remate]` … `end` |
| `loop` | Repetición con guarda o límites | `loop [por cada línea de la orden]` … `end` |
| `break` | Termina el fragmento envolvente (error temprano) | `break [ventana en tiempo de corte]` … `end` |
| `par` | Operandos concurrentes | `par` … `else` … `end` |
| `critical` | Región atómica (transacción de BD) | `critical [transacción atómica · 0% sobreventa CA-01]` … `end` |
| `ref` | Uso de interacción definida en otro diagrama | `ref over UI, CTL : SD01 · Iniciar sesión` |

- **Guardas obligatorias** entre corchetes en `alt`, `else`, `opt`, `break` y `loop`.
- Usa `critical` en toda operación que modifique stock libre, órdenes, canjes, saldos de puntos o adeudos fiados (`CA-01`, `RN-09`, `RN-15`, `RN-20`).
- Usa `opt` o `alt` explícito para el envío **asíncrono y no bloqueante** de correo transaccional (`RN-27`): si el proveedor falla, la venta/operación se completa y el fallo se registra para reintento.
- Usa `break` para rechazos tempranos (`fuera de horario`, `ventana en corte`, `límite de 5 unidades`, `bloqueo por strikes`, `tope de fiado`) y `alt` cuando ambas ramas continúan.
- Si un diagrama supera ~40 mensajes, separa el caso secundario en su propia sección o archivo y referencíalo con `ref`.
- Separa cada caso de uso dentro del mismo archivo con `== UCn · Nombre del caso de uso ==`.

## 5. Plantilla base

```plantuml
@startuml SD03_confirmar_orden
skinparam shadowing false
skinparam sequenceMessageAlign left
skinparam responseMessageBelowArrow true
skinparam ParticipantPadding 12
skinparam BoxPadding 8
hide footbox
autonumber
title SD03 · Confirmar orden en ventana (CA-01 / RN-03 / RN-27)

actor "Cliente registrado" as C
boundary "CarritoView" as UI
control "OrdenesService" as CTL
entity "Producto" as PROD
entity "Orden" as ORD
participant "Correo SMTP/API" as MAIL <<sistema>>

== UC3 · Confirmar orden anticipada ==
C -> UI : Confirma orden en ventana
UI -> CTL ++ : confirmarOrden(clienteId, ventanaId, lineas)
CTL -> CTL : validar modalidad, corte y strikes (America/Mexico_City)
critical [transacción atómica · 0% sobreventa CA-01]
  CTL -> PROD : verificar y descontar stock libre (regular / remate)
  alt [stock libre suficiente]
    CTL -> ORD : crear orden congelando precio, costo promedio y tasa puntos
  else [stock insuficiente]
    CTL --> UI : error STOCK_INSUFICIENTE
  end
end
opt [orden creada]
  CTL ->> MAIL : enviar comprobante con código corto (no bloqueante RN-27)
  CTL --> UI -- : comprobante {codigo_corto, gracia_5min}
end
@enduml
```

## 6. Verificación

```powershell
# Reglas de esta skill (participantes, mensajes, guardas y fragmentos balanceados)
python .agents/skills/plantuml-diagrama-secuencia/scripts/check_sequence.py docs/diagramas-uml/diagramas-de-secuencia/*.puml
# Renderizado (reutiliza el script de la skill de clases)
powershell -File .agents/skills/plantuml-diagrama-clases/scripts/render_puml.ps1 docs/diagramas-uml/diagramas-de-secuencia/SD03_confirmar_orden.puml -Format png
```

`check_sequence.py` falla si: falta `autonumber`; un mensaje usa una lifeline no declarada; un actor se comunica con algo distinto de una boundary; una boundary habla directo con una entidad; dos entidades se envían mensajes; un `alt/else/opt/break/loop` no tiene guarda `[...]`; o los fragmentos no cierran con `end`. Después abre el PNG y revisa legibilidad.

## 7. Lista de verificación

- [ ] Cada caso de uso/flujo tiene su sección `== UCn ==` o un `ref` justificado y respeta `docs/alcance-harry_s.md`.
- [ ] Lifelines consistentes con `RBNN`; actores solo hablan con boundaries.
- [ ] Mensajes síncronos/asíncronos/respuesta con la punta correcta; `autonumber` activo.
- [ ] Guardas en todos los operandos; `critical` en transacciones atómicas sobre stock o saldos (`CA-01`).
- [ ] Correos transaccionales (`RN-27`) modelados como asíncronos y no bloqueantes ante fallos.
- [ ] `check_sequence.py` → `OK` y PlantUML renderiza sin errores.
