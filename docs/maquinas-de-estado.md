# Máquinas de Estado UML — Harry'S

| Campo | Detalle |
| :--- | :--- |
| **Versión** | `1.0` |
| **Estándar** | UML `2.5.1` (`trigger [guard] / effect`, líneas rectas u ortogonales a `90°`) |
| **Fuentes de verdad** | [Alcance v2.12](./alcance-harrys.md) (`RN-01`–`RN-27`), [Arquitectura](./arquitectura-harrys.md), [Política de Seguridad v1.2](./politica-seguridad-harrys.md), [Modelo de Datos](./modelado-de-datos/modelo-datos.md) |
| **Diagramas `.puml`** | [SM01 Orden](./maquinas-de-estado/SM01_orden.puml) · [SM02 Canje](./maquinas-de-estado/SM02_canje.puml) · [SM03 Pago](./maquinas-de-estado/SM03_pago.puml) · [SM04 Cuenta](./maquinas-de-estado/SM04_cuenta_acceso.puml) · [SM05 Strikes](./maquinas-de-estado/SM05_modalidad_strikes.puml) · [SM06 Email Outbox](./maquinas-de-estado/SM06_email_outbox.puml) |

---

## 1. Principios de Diseño (`RN-25` y Zona Horaria)

* **Ciclos independientes:** El estado operativo de una **Orden** (`estado_orden`), el de un **Canje** (`estado_canje`) y el estado financiero del **Pago** (`estado_pago`) son máquinas independientes para permitir ventas fiadas, rescates de órdenes expiradas y reversas contables del mismo día sin estados inconsistentes (`RN-25`).
* **Reloj determinista:** Toda guarda temporal (`ahora >= ...`, `mismo_dia`, `mismo_dia_pago`) se evalúa en **`America/Mexico_City`** sobre `TimeProvider` (`RNF-16`).
* **Atomicidad:** Todas las transiciones que modifican stock, saldos o estados críticos se ejecutan dentro de transacciones ACID con la jerarquía global `SELECT ... FOR UPDATE` (`cliente` → `ventana_entrega` → `orden`/`canje` → `producto id ASC` → `cupo_demanda_dia`).

---

## 2. Máquina 1: Orden (`orden.estado_orden`)

Diagrama: [SM01_orden.puml](./maquinas-de-estado/SM01_orden.puml)

| Origen | Evento (`trigger`) | Guarda (`[guard]`) | Efecto (`/ effect`) | Destino | Regla |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `[*]` | `confirmar_orden_app` | `[cliente_verificado and <= max_ordenes_activas and <= max_uds_app and corte_ok and cupo_ok and sin_bloqueo_modalidad and stock_o_demanda_ok]` | Congelar precios/COGS/puntos, reservar stock o `cupo_demanda_dia`, fijar `gracia_hasta` | `CONFIRMADA` | `RN-03`–`RN-08`, `RN-19` |
| `[*]` | `registrar_venta_directa` | `[stock_libre >= solicitado]` | Descontar stock al instante, congelar precios/COGS, crear `pago` | `ENTREGADA` | `RN-09`, `RN-19` |
| `CONFIRMADA` | `reprogramar` *(transición interna/auto)* | `[(dia_inhabil or pausa_activa) and not (pausa_activa and pausa_elige_cancelar) and desplazamiento <= max_dias_reprog]` | Actualizar fecha/ventana (`ventana_original_id`, `fecha_original` si null), `reprogramada = TRUE`, avisar y encolar correo | `CONFIRMADA` | `RN-06`, `RF-106` |
| `CONFIRMADA` | `entregar_y_cobrar` | `[stock_valido and limite_fiado_si_aplica]` | Registrar `pago` (`PAGADO` o `FIADO`), acreditar puntos/rehab si contado | `ENTREGADA` | `RN-19`, `RN-20` |
| `CONFIRMADA` | `cancelar_cliente` | `[antes_de_limite_cancelacion or ahora <= gracia_hasta or reprogramada]` | Liberar stock/`cupo_demanda_dia`, cerrar `pago` como `REVERTIDO` | `CANCELADA_CLIENTE` | `RN-06`, `RN-15` |
| `CONFIRMADA` | `cancelar_admin` | `[motivo != null]` | Liberar stock/`cupo_demanda_dia` (sin *strike*), aviso *in-app* y correo, auditar | `CANCELADA_ADMIN` | `RN-06`, `RN-15` |
| `CONFIRMADA` | `cancelar_por_reprogramacion_o_pausa` | `[((dia_inhabil or pausa_activa) and desplazamiento > max_dias_reprog) or (pausa_activa and pausa_elige_cancelar)]` | Liberar stock/`cupo_demanda_dia` (sin *strike*), aviso *in-app* y correo | `CANCELADA_ADMIN` | `RN-06`, `RF-36`, `RF-106` |
| `CONFIRMADA` | `expirar_cron` | `[fecha_entrega == hoy and ahora >= cierre(fecha_entrega) + expiracion_horas and not pausa_activa and not revertida]` | Liberar stock/cupo, sumar 1 *strike* en modalidad, encolar correo | `EXPIRADA` | `RN-16`, `RF-83` |
| `CONFIRMADA` | `cerrar_revertida_fin_dia` | `[revertida and fin_del_dia]` | Liberar stock sin generar *strike* | `CANCELADA_ADMIN` | `RN-15` |
| `EXPIRADA` | `rescatar_admin` | `[mismo_dia and stock_libre >= requerido]` | Descontar stock, revertir 1 *strike*, registrar pago, encolar corrección | `ENTREGADA` | `RN-16` |
| `ENTREGADA` | `revertir_admin` | `[mismo_dia and modalidad != 'VENTA_DIRECTA' and motivo != null]` | Marcar `revertida = TRUE`, volver `pago` a `PENDIENTE`, reservar stock, revertir puntos/rehab | `CONFIRMADA` | `RN-15` |
| `ENTREGADA` | `anular_venta_directa` | `[mismo_dia and modalidad == 'VENTA_DIRECTA' and motivo != null]` | Restablecer stock, marcar `pago = REVERTIDO`, revertir fiado/puntos/rehab | `ANULADA` | `RN-15` |

**Invariantes:**
* Si el stock libre es insuficiente al intentar `rescatar_admin`, la transición se rechaza con `409 STOCK_INSUFICIENTE_RESCATE`.
* Una orden `CONFIRMADA` con `revertida = TRUE` nunca pasa a `EXPIRADA`.

---

## 3. Máquina 2: Canje (`canje.estado_canje`)

Diagrama: [SM02_canje.puml](./maquinas-de-estado/SM02_canje.puml)

| Origen | Evento (`trigger`) | Guarda (`[guard]`) | Efecto (`/ effect`) | Destino | Regla |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `[*]` | `crear_canje` | `[cliente_verificado and saldo_puntos >= costo and sin_canje_confirmado and stock_regular_libre]` | Descontar puntos, reservar stock regular (sin consumir cupo de ventana) | `CONFIRMADO` | `RN-08`, `RN-22` |
| `CONFIRMADO` | `reprogramar` *(transición interna/auto)* | `[(dia_inhabil or pausa_activa) and not (pausa_activa and pausa_elige_cancelar) and desplazamiento <= max_dias_reprog]` | Fijar `ventana_original_id` y `fecha_original` (si null), `reprogramado = TRUE`, avisar y encolar correo | `CONFIRMADO` | `RN-06`, `RF-106` |
| `CONFIRMADO` | `entregar_canje` | `[sustitucion_valida_si_aplica]` | Congelar `cogs_unitario_congelado` del entregado, ajustar diferencia de puntos si hubo sustitución | `ENTREGADO` | `RN-24` |
| `CONFIRMADO` | `cancelar_cliente` | `[antes_de_limite_cancelacion or reprogramado]` | Devolver puntos, liberar stock regular (sin *strike*) | `CANCELADO_CLIENTE` | `RN-15`, `RN-22` |
| `CONFIRMADO` | `cancelar_admin` | `[motivo != null]` | Devolver puntos, liberar stock regular, avisar *in-app* y correo | `CANCELADO_ADMIN` | `RN-06`, `RN-22` |
| `CONFIRMADO` | `cancelar_por_reprogramacion_o_pausa` | `[((dia_inhabil or pausa_activa) and desplazamiento > max_dias_reprog) or (pausa_activa and pausa_elige_cancelar)]` | Devolver puntos, liberar stock regular (sin *strike*), avisar *in-app* y correo | `CANCELADO_ADMIN` | `RN-06`, `RF-36`, `RF-106` |
| `CONFIRMADO` | `expirar_cron` | `[fecha_entrega == hoy and ahora >= cierre(fecha_entrega) + expiracion_horas and not pausa_activa]` | Devolver puntos, liberar stock regular (nunca suma *strike*), encolar correo | `EXPIRADO` | `RN-16`, `RN-22`, `RF-83` |
| `ENTREGADO` | `revertir_admin` | `[mismo_dia and motivo != null]` | Devolver puntos, restablecer stock regular, retirar costo de recompensas | `REVERTIDO` | `RN-15` |

---

## 4. Máquina 3: Pago y Fiado (`pago.estado_pago`)

Diagrama: [SM03_pago.puml](./maquinas-de-estado/SM03_pago.puml)

| Origen | Evento (`trigger`) | Guarda (`[guard]`) | Efecto (`/ effect`) | Destino | Regla |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `[*]` | `crear_orden_app` | — | Crear `pago` `1:1` con `monto_centavos` congelado | `PENDIENTE` | `RN-25` |
| `[*]` | `venta_directa_contado` | `[metodo_pago IN ('EFECTIVO','TARJETA_TERMINAL','TRANSFERENCIA')]` | Fijar `pagado_en = NOW()`, acreditar puntos/rehab (si tiene cuenta) | `PAGADO` | `RN-19`, `RN-26` |
| `[*]` | `venta_directa_fiado` | `[cliente_verificado and fiado_activo and adeudo + monto <= limite_vigente]` | Registrar `movimiento_fiado (CARGO)` y encolar correo | `FIADO` | `RN-20`, `RN-27` |
| `PENDIENTE` | `cobrar_contado` | `[metodo_pago valido]` | Fijar `pagado_en = NOW()`, acreditar puntos/sobrantes y progreso rehab | `PAGADO` | `RN-19`, `RN-21` |
| `PENDIENTE` | `registrar_fiado` | `[cliente_verificado and fiado_activo and adeudo + monto <= limite_vigente]` | Crear `movimiento_fiado (CARGO)` sin `pagado_en`, encolar correo | `FIADO` | `RN-20`, `RN-26` |
| `PENDIENTE` | `cancelar_o_expirar_orden` | — | Cerrar registro financiero sin cobro | `REVERTIDO` | `RN-25` |
| `FIADO` | `liquidar_fiado` | `[metodo_pago valido]` | Fijar `pagado_en = NOW()`, `movimiento_fiado (LIQUIDACION)`, acreditar puntos/rehab, encolar correo | `PAGADO` | `RN-20`, `RN-26` |
| `FIADO` | `condonar_admin` | `[motivo != null]` | Fijar `condonado_en = NOW()`, `movimiento_fiado (CONDONACION)`, encolar correo | `CONDONADO_INCOBRABLE` | `RN-20`, `RN-26` |
| `FIADO` | `revertir_entrega_orden` | `[mismo_dia and modalidad != 'VENTA_DIRECTA' and motivo != null]` | `movimiento_fiado (REVERSA)`, liberar adeudo | `PENDIENTE` | `RN-15`, `RF-76` |
| `FIADO` | `anular_venta_directa` | `[mismo_dia and modalidad == 'VENTA_DIRECTA' and motivo != null]` | `movimiento_fiado (REVERSA)`, revertir fiado | `REVERTIDO` | `RN-15`, `RF-70` |
| `REVERTIDO` | `rescatar_contado` | `[mismo_dia and orden_expirada and metodo_pago valido]` | Fijar `pagado_en = NOW()`, acreditar puntos/rehab (actualiza fila `1:1` existente) | `PAGADO` | `RN-16`, `RF-84` |
| `REVERTIDO` | `rescatar_fiado` | `[mismo_dia and orden_expirada and cliente_verificado and fiado_activo and adeudo + monto <= limite_vigente]` | `movimiento_fiado (CARGO)`, encolar correo (actualiza fila `1:1` existente) | `FIADO` | `RN-16`, `RN-20`, `RF-84` |
| `PAGADO` | `revertir_entrega_orden` | `[mismo_dia and modalidad != 'VENTA_DIRECTA' and motivo != null]` | Limpiar `pagado_en`, revertir recaudación/puntos/rehab (saldo negativo si ya se gastó) | `PENDIENTE` | `RN-15` |
| `PAGADO` | `revertir_liquidacion` | `[mismo_dia_de_pago_pagado_en and origen_fue_fiado and motivo != null]` | Limpiar `pagado_en`, `movimiento_fiado (REVERSA)`, revertir puntos/rehab | `FIADO` | `RN-15` |
| `PAGADO` | `anular_venta_directa` | `[mismo_dia and modalidad == 'VENTA_DIRECTA' and motivo != null]` | Revertir recaudación/puntos/rehab | `REVERTIDO` | `RN-15` |

**Invariante:** Bajo `uq_pago_orden UNIQUE (orden_id)`, `REVERTIDO` solo cierra como terminal al cumplirse `[fin_de_dia or orden_cancelada or orden_anulada]`; un rescate del mismo día reutiliza la misma fila `pago` mediante `rescatar_contado` o `rescatar_fiado`.

---

## 5. Máquina 4: Cuenta de Acceso y Baja ARCO (`cuenta_acceso`)

Diagrama: [SM04_cuenta_acceso.puml](./maquinas-de-estado/SM04_cuenta_acceso.puml)

| Origen | Evento (`trigger`) | Guarda (`[guard]`) | Efecto (`/ effect`) | Destino | Regla |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `[*]` | `registrar_cuenta` | `[dominio_dns_mx_ok and campos_unicos_disponibles]` | Crear `usuario`, `cuenta_acceso` (`correo_verificado = FALSE`), `cliente`, encolar OTP | `PENDIENTE_VERIFICACION` | `RN-01` |
| `PENDIENTE_VERIFICACION` | `verificar_otp` | `[otp_valido and intentos_fallidos < 5 and usado_en == null and ahora <= otp_expira]` | Marcar `correo_verificado = TRUE` (no abre sesión ni verifica dispositivo) | `ACTIVA` | `RN-01`, `PS-09`, `PS-10`, `PS-13`, `PS-52` |
| `PENDIENTE_VERIFICACION` | `cancelar_o_depurar_cron` | `[cancelado_por_usuario or ahora > verificacion_expira_en]` | Eliminar físicamente registros liberando `username`, `email` y `telefono` | `ELIMINADA_PENDIENTE` | `RN-01` |
| `ACTIVA` | `aprobar_baja_arco` | `[solicitud_arco == 'PENDIENTE' and sin_ordenes_activas and sin_canjes_activos and adeudo_fiado == 0 and saldo_puntos >= 0]` | Alerta visual si existen *strikes* activos; **primero** purgar contenido y destinatario de correos previos en `email_outbox` del cliente, desvincular `evento_seguridad.cuenta_acceso_id = NULL`, purgar `cuenta_acceso`/`credencial_totp`/`sesion_2fa`/sesiones/dispositivos/códigos, fijar `usuario.activo = FALSE`, anonimizar `cliente` (`nombre_completo = 'baja-<id>'`, `identificador_escolar = NULL`) y **después** encolar el correo de confirmación ARCO | `BAJA_ARCO` | `RN-01`, `PS-28`, `RF-29` |

---

## 6. Máquina 5: Modalidad por *Strikes* (`contador_strikes` por modalidad)

Diagrama: [SM05_modalidad_strikes.puml](./maquinas-de-estado/SM05_modalidad_strikes.puml)

Aplica de forma independiente a **`Compras`** (`strikes_compras`, `bloqueo_compras`, `progreso_rehab_compras`) y **`Apartados y Pedidos`** (`strikes_apartados_pedidos`, `bloqueo_apartados_pedidos`, `progreso_rehab_apartados`).

| Origen | Evento (`trigger`) | Guarda (`[guard]`) | Efecto (`/ effect`) | Destino | Regla |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `[*]` | `crear_cliente` | — | Inicializar `strikes = 0`, `progreso = 0`, `bloqueo = FALSE` | `HABILITADA` | `RN-17` |
| `HABILITADA` | `sumar_strike` | `[nuevo_strikes >= configuracion.limite_strikes]` | Activar `bloqueo = TRUE`, `movimiento_strikes`, encolar correo de bloqueo | `BLOQUEADA` | `RN-17` |
| `BLOQUEADA` | `completar_rehab` | `[progreso >= configuracion.meta_rehabilitacion_strikes]` | Reiniciar `strikes = 0` y `progreso = 0`, `bloqueo = FALSE`, encolar correo de reactivación | `HABILITADA` | `RN-18` |
| `BLOQUEADA` | `reactivar_admin_o_semestral` | `[motivo != null]` | Reiniciar `strikes = 0` y `progreso = 0`, `bloqueo = FALSE`, registrar `movimiento_strikes`, auditar | `HABILITADA` | `RN-17` |

**Nota de transición interna:** Con `BLOQUEADA` activa, cada operación elegible liquidada sin completar la meta incrementa `progreso` en `+1` sin cambiar de estado (`VENTA_DIRECTA` suma en ambas modalidades en paralelo; `COMPRA` en app suma solo en `Apartados/Pedidos`). Con `HABILITADA`, la reversión por rescate resta `-1` al contador de *strikes* (`>= 0`).

---

## 7. Máquina 6: Cola de Correo (`email_outbox.estado`)

Diagrama: [SM06_email_outbox.puml](./maquinas-de-estado/SM06_email_outbox.puml)

| Origen | Evento (`trigger`) | Guarda (`[guard]`) | Efecto (`/ effect`) | Destino | Regla |
| :--- | :--- | :--- | :--- | :--- | :--- |
| `[*]` | `encolar_en_tx` | — | Insertar fila en la misma transacción de negocio | `PENDIENTE` | `RN-27` |
| `PENDIENTE` | `evaluar_vigencia` | `[expira_en != null and ahora >= expira_en]` | Limpiar cuerpo `P1`, marcar vencido sin enviar | `EXPIRADO` | `RN-27`, `PS-49` |
| `PENDIENTE` | `enviar_smtp` | `[cuota_disponible and envio_smtp_ok]` | Fijar `email_proveedor_uso_id`, `enviado_en`, incrementar contadores; purgar cuerpo inmediatamente si `P1`, y purgar **contenido y destinatario** inmediatamente tras enviarse si es confirmación ARCO (`P2`) | `ENVIADO` | `RN-01`, `RN-27`, `PS-49`, `RF-110` |
| `PENDIENTE` | `agotar_reintentos` | `[fallo_temporal and intentos + 1 >= 5]` | Registrar último error sin destinatario, purgar cuerpo si `P1` | `FALLIDO` | `RN-27`, `PS-49` |

**Transiciones internas sobre `PENDIENTE`:**
* **Fallo temporal con reintentos disponibles (`intentos + 1 < 5`):** `intentos += 1`, recalcular `proximo_intento_en` (`1, 5, 15, 15 min`), permanece `PENDIENTE`.
* **Cuota agotada en toda la cadena:** diferir `proximo_intento_en` al próximo reinicio de cuota **sin consumir `intentos`**, permanece `PENDIENTE`.
* **Retención general (`30 días`):** La tarea programada (`depurar_30d`) purga contenido y destinatario en `ENVIADO`, `EXPIRADO` y `FALLIDO` al cumplirse el plazo configurable de 30 días (`RF-111`).
