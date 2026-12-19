---
name: plantuml-diagrama-robustez
description: Reglas ICONIX/UML (estereotipos boundary, control, entity) para crear, revisar y verificar diagramas de robustez en PlantUML a partir de los casos de uso y alcance de Harry´S. Úsala siempre que se cree, edite, revise o renderice un diagrama de robustez, análisis de robustez, diagrama BCE/ECB (entidad-control-interfaz) o el paso de casos de uso a diseño preliminar, en docs/diagramas-uml/diagramas-de-robustez/ o en cualquier .puml con boundary/control/entity, aunque el usuario no mencione ICONIX.
---

# Diagramas de robustez (ICONIX) en PlantUML — Harry´S

El diagrama de robustez es el **puente entre el caso de uso / regla de negocio (qué) y el diagrama de secuencia (cómo)**. Usa los estereotipos de análisis `«boundary»`, `«control»` y `«entity»` (perfil UML de Jacobson, adoptado por ICONIX) sobre una vista de objetos. No es uno de los 14 diagramas normativos de UML 2.5.1: es una vista de análisis que reutiliza su notación de estereotipos. Sirve para detectar pasos faltantes, nombres ambiguos y objetos del dominio que el caso de uso olvidó.

## 1. Fuentes y ubicación

| Qué | Dónde |
| :-- | :-- |
| Casos de uso / flujos a analizar | `docs/diagramas-uml/casos-de-uso/NN_*.puml` (si existen) o flujos en `docs/alcance-harrys.md` |
| Entidades (nombres exactos) | `docs/diagramas-uml/clases/diagrama-clases-dominio.puml`, `docs/diagramas-uml/clases/diagrama-clases-base.puml` y `docs/modelado-de-datos/modelo-datos.md` |
| Interfaces (vistas y prototipos) | `design/harrys-gipsy/design.json` (`01-tienda.html`, `02-admin.html`) y `docs/arquitectura-harrys.md` |
| Controladores y contratos | `docs/arquitectura-harrys.md` y `docs/api/` (cuando exista) |
| Reglas, ventanas y estados | `docs/alcance-harrys.md` (`RN-01`–`RN-27`, `CA-01`–`CA-09`) y `docs/maquinas-de-estado.md` (cuando exista) |
| Salida | `docs/diagramas-uml/diagramas-de-robustez/RBNN_<tema>.puml` con `@startuml RBNN_<tema>` |

- `NN` coincide con el diagrama de casos de uso de origen (o numeración correlativa por módulo/flujo). Dibuja primero el de robustez y después el de secuencia (`SDNN`), que reutiliza los mismos nombres.
- **No inventes** entidades ni funciones fuera de alcance (Sección 4 de `docs/alcance-harrys.md`): usa solo conceptos respaldados por las fuentes. Si falta algo, repórtalo como laguna.
- Solo se versiona el `.puml`.

## 2. Elementos

| Elemento | Representa | Gramática | PlantUML | Nombres en Harry´S |
| :-- | :-- | :-- | :-- | :-- |
| Actor | Rol externo humano o sistema | — | `actor "Administrador" as A` | Visitante, Cliente registrado, Administrador, Planificador Cron (`America/Mexico_City`) |
| Boundary | Interfaz entre actor y sistema (vista, formulario, tarea o salida externa) | Sustantivo | `boundary "PanelAdminView" as B1` | Vistas públicas/admin (`TiendaView`, `PanelAdminView`, `CarritoView`, `RegistroOTPView`), `Tarea programada`, `Correo SMTP/API` |
| Control | Lógica que coordina un paso del caso de uso | **Verbo** | `control "Reservar stock libre" as K1` | Verbo + complemento (validar ventana, verificar DNS/MX, reservar stock, liquidar fiado, registrar merma) |
| Entity | Objeto persistente del dominio | Sustantivo | `entity "Orden" as E1` | Clases/entidades del dominio (`Cuenta`, `Producto`, `Stock`, `Orden`, `CanjeRecompensa`, `Fiado`, `Strike`, `Bitacora`) |

## 3. Reglas de conexión (sustantivo–verbo)

1. **Sustantivo ↔ sustantivo: prohibido.** Boundary–boundary, boundary–entity y entity–entity no se conectan.
2. **Sustantivo ↔ verbo: permitido.** Boundary–control y entity–control.
3. **Verbo ↔ verbo: permitido.** Control–control.
4. **Actor ↔ boundary únicamente.** Un actor nunca toca un control ni una entidad.

| Desde \ Hacia | Actor | Boundary | Control | Entity |
| :-- | :-: | :-: | :-: | :-: |
| **Actor** | ✗ | ✓ | ✗ | ✗ |
| **Boundary** | ✓ | ✗ | ✓ | ✗ |
| **Control** | ✗ | ✓ | ✓ | ✓ |
| **Entity** | ✗ | ✗ | ✓ | ✗ |

Pautas ICONIX:
- Un **control por cada verbo** relevante del flujo básico y de los alternos (validar ventana/corte, verificar stock libre, congelar costo/precio, acreditar puntos, enviar correo no bloqueante). Entre 2 y 12 controles por caso de uso; más indica que el caso de uso debe dividirse.
- Cubre los **cursos alternos** (stock insuficiente `CA-01`, ventana cerrada/en corte `RN-03`/`RN-04`, límite de 5 unidades `RN-07`, bloqueo por *strikes* `RN-17`, tope de fiado `RN-20`, falla no bloqueante de correo `RN-27`) con controles propios o anotaciones en la flecha.
- La dirección de la flecha indica el sentido del flujo; etiqueta solo si aporta (`: stock insuficiente`).
- Los efectos asíncronos (correos transaccionales de `RN-27`, avisos in-app, bitácora) son controles enlazados a su boundary/entidad (`Enviar correo transaccional` → `Correo SMTP/API`).
- Las tareas programadas en `America/Mexico_City` (apertura, cierre, expiración 1–2 h post-cierre, depuración 24–48 h) entran por el actor `Planificador Cron` → boundary `Tarea programada <nombre>` → control.

## 4. Plantilla base

```plantuml
@startuml RB03_orden_y_entrega
skinparam shadowing false
skinparam defaultTextAlignment center
left to right direction
title RB03 · Confirmar orden en ventana (Compra / Apartado / Pedido)

actor "Cliente registrado" as C
boundary "CarritoView" as B1
boundary "Correo SMTP/API" as B2
control "Validar ventana, corte y cupo" as K1
control "Reservar stock libre atómico" as K2
control "Enviar comprobante (no bloqueante)" as K3
entity "VentanaEntrega" as E1
entity "Producto" as E2
entity "Orden" as E3

C --> B1
B1 --> K1
K1 --> E1
K1 --> K2
K2 --> E2
K2 --> E3
K2 --> B1 : código corto
K2 --> K3
K3 --> B2
@enduml
```

- Separa varios casos de uso del mismo diagrama con `package "UCn · Nombre" { ... }` (elementos compartidos fuera de los paquetes) o crea un archivo por caso de uso si supera ~25 elementos.
- Usa `left to right direction`: actores a la izquierda, boundaries, controles, entidades a la derecha.

## 5. Verificación

```powershell
# Reglas sustantivo–verbo, actores, elementos huérfanos y declaraciones
python .agents/skills/plantuml-diagrama-robustez/scripts/check_robustness.py docs/diagramas-uml/diagramas-de-robustez/*.puml
# Renderizado (requiere Graphviz; reutiliza el script de la skill de clases)
powershell -File .agents/skills/plantuml-diagrama-clases/scripts/render_puml.ps1 docs/diagramas-uml/diagramas-de-robustez/RB03_orden_y_entrega.puml -Format png
```

`check_robustness.py` falla si una conexión viola la matriz, un enlace usa un alias no declarado, un elemento queda huérfano o una boundary no tiene ningún control. Después abre el PNG y revisa legibilidad.

## 6. Lista de verificación

- [ ] Cada caso de uso del flujo/diagrama `NN` aparece (paquete o archivo propio) y respeta `docs/alcance-harrys.md`.
- [ ] Entidades con nombres exactos del dominio; boundaries con nombres reales de vistas/interfaces.
- [ ] Controles nombrados con verbo; cursos alternos y envíos de correo no bloqueantes cubiertos.
- [ ] Ninguna conexión sustantivo–sustantivo ni actor–control/entidad.
- [ ] `check_robustness.py` → `OK` y PlantUML renderiza sin errores.
- [ ] Los nombres se reutilizan como lifelines en `SDNN`.
