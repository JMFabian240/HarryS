# Informe de Revisión Adversarial Dual — Robustez y Secuencia (Ronda 1)

- **Fecha:** `2026-12-19`
- **Método:** Judgment Day (dos jueces ciegos independientes en solo lectura: `jd-judge-a` y `jd-judge-b`)
- **Estado / Veredicto:** **`JUDGMENT: ESCALATED ⚠️`** (Ronda 1 — requiere decisión antes de iniciar correcciones)
- **Alcance congelado (16 archivos):**
  - `docs/diagramas-uml/robustez/RB01..RB07*.puml` (7 archivos)
  - `docs/diagramas-uml/secuencia/SD01a..SD07*.puml` (9 archivos)
- **Manifiesto SHA-256:** `F32C2D7BCD8A183A29AECD15B30B9AD2F7129802253303B06E97F2E8ED87817A`
- **Skills cargadas por ambos jueces:**
  - `.agents/skills/plantuml-diagrama-robustez/SKILL.md`
  - `.agents/skills/plantuml-diagrama-secuencia/SKILL.md`
- **Fuentes de verdad contrastadas:**
  - [alcance-harrys.md](../../alcance-harrys.md) (v2.12)
  - [arquitectura-harrys.md](../../arquitectura-harrys.md) (v3.6)
  - [politica-seguridad-harrys.md](../../politica-seguridad-harrys.md) (v1.2)
  - [requisitos-funcionales.md](../../requisitos/requisitos-funcionales.md) (`RF-01`–`RF-118`)
  - [maquinas-de-estado.md](../../maquinas-de-estado.md) (`SM01`–`SM06`)
  - [diagrama-clases-base.puml](../../diagramas-uml/clases/diagrama-clases-base.puml) y [diagrama-clases-dominio.puml](../../diagramas-uml/clases/diagrama-clases-dominio.puml)
  - [esquema-referencia-postgresql.sql](../../modelado-de-datos/esquema-referencia-postgresql.sql)

---

## 1. Resumen de Conteos

| Categoría | Cantidad | Nota |
| :--- | :---: | :--- |
| **`CRITICAL` confirmados (ambos jueces)** | **23** | `JD-RS-01` a `JD-RS-23` |
| **`SUSPECT` (1 juez `CRITICAL`, otro `WARNING`/no reportado)** | **7** | `JD-SUS-01` a `JD-SUS-07` |
| **Contradicciones entre jueces** | **0** | Ningún conflicto lógico entre `A` y `B` |
| **`INFO` / `WARNING` / `SUGGESTION`** | **8** | `JD-INFO-01` a `JD-INFO-08` (incluye 1 hallazgo preexistente en SQL) |

> **Aspectos positivos confirmados por ambos jueces:**
> - Ningún diagrama incluye funcionalidades excluidas de la Sección 4 de `alcance-harrys.md` (sin pasarelas en línea, QR/barras, OAuth, push nativas, WhatsApp/SMS, correos masivos, fines de semana ni comprobantes por correo de orden/canje).
> - El orden **purga previa → encolar confirmación ARCO** en `SD01b` (`email_outbox`) está correctamente preservado (`PS-28`).
> - La matriz sustantivo–verbo de `RB01`–`RB07` y los fragmentos balanceados en `SD01a`–`SD07` pasan `check_robustness.py` y `check_sequence.py`.

---

## 2. Hallazgos `CRITICAL` Confirmados (`JD-RS-01` a `JD-RS-23`)

### Módulo 01 — Acceso, Cuentas, 2FA y ARCO (`RB01`, `SD01a`, `SD01b`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-01` | `SD01a:43-59` | Registro viola `PS-13(a)`, `PS-06`, `PS-33` y `PS-34`: omite `409 USUARIO_NO_DISPONIBLE`, no diferencia correo duplicado (correo informativo al titular) vs teléfono duplicado (supresión silenciosa), y omite `429 Retry-After` (incl. techo 40 % anónimo). | `politica-seguridad-harrys.md:28,40,111`, `arquitectura-harrys.md:430,451-452` |
| `JD-RS-02` | `SD01a:63-78` | Verificación OTP viola `PS-10`, `PS-13(b)(d)` y `PS-52`: lectura y actualización separadas sin `UPDATE ... WHERE usado_en IS NULL AND intentos_fallidos < 5` (o bloqueo), incrementa intentos agotados (`>= 5`) devolviendo `400` en vez de `429 Retry-After`, omite contador sombra y usa `identificador` en lugar de `email`. | `politica-seguridad-harrys.md:37,40,58`, `arquitectura-harrys.md:431,453-455` |
| `JD-RS-03` | `SD01a:83-90` | Login viola `PS-07` y `PS-08`: mezcla cuentas no verificadas en `401 CREDENCIALES_INVALIDAS` en lugar de `403 CUENTA_NO_VERIFICADA` tras validar contraseña, omite Argon2id ficticio constante, omite bloqueo por 5 fallos/15 min (`(IP, identificador)` sin cookie de dispositivo o por cuenta con dispositivo verificado) y alerta in-app de bloqueo `ADMIN`. | `politica-seguridad-harrys.md:29-30`, `arquitectura-harrys.md:438` |
| `JD-RS-04` | `SD01a:96-126` | 2FA y arranque `ADMIN` violan `PS-39`, `PS-38`, `PS-40`, `PS-44`, `PS-47` y `PS-52`: `ADMIN` sin TOTP omite `codigo_arranque` de `admin-bootstrap` y sesión restringida (`403 TOTP_REQUERIDO`), falta exclusividad TOTP vs correo, falta `UPDATE ... WHERE totp_ultimo_paso < @paso` y consumo atómico, fallo 2FA no incrementa `Sesion2FA.intentos_fallidos` ni alimenta `PS-07`, omite alertas (dispositivo nuevo / uso de respaldo) y devuelve `202` en vez de `200 {requiere_segundo_factor: true, metodo}`. | `politica-seguridad-harrys.md:47-50,53,56,58`, `requisitos-funcionales.md:19`, `arquitectura-harrys.md:436,438` |
| `JD-RS-05` | `RB01:32-43`, `SD01a`, `SD01b` | Entidad `CodigoRecuperacionTotp` ausente en `RB01`, `SD01a` y `SD01b` pese a ser requerida en recuperación 2FA (`PS-40`), reinicio cliente/CLI (`PS-46`) y purga ARCO (`PS-28`). | `diagrama-clases-base.puml:73-78`, `esquema-referencia-postgresql.sql:82-91` |
| `JD-RS-06` | `SD01b:34-52` | Recuperación manual cliente (`UC3`) viola `PS-43`, `PS-46`, `PS-47`, `RF-26` y `RF-27`: no registra `EventoSeguridad` en fallo (sin PII ni TOTP), omite verificación presencial y guarda `rol == CLIENTE`, omite `debe_cambiar_password = true`, desactivar TOTP del cliente, borrar `CodigoRecuperacionTotp` y revocar `Sesion2FA` (`reiniciar-totp` devuelve `204`). | `politica-seguridad-harrys.md:47,52,55,56`, `arquitectura-harrys.md:443-444` |
| `JD-RS-07` | `RB01:86-89`, `SD01b:54-64` | CLI `admin-reset-totp` (`UC4`) viola `PS-43`, `PS-46` y `RF-28`: omite revocar `DispositivoVerificado` (y `Sesion2FA`), borrar explícitamente `CodigoRecuperacionTotp`, y registrar usuario del SO en `registro_auditoria.actor_sistema` (+ `admin-bootstrap` en siguiente login). | `politica-seguridad-harrys.md:48,52,55`, `requisitos-funcionales.md:37` |
| `JD-RS-08` | `RB01:91-98`, `SD01b:66-86` | Baja ARCO (`UC5`) viola `ck_solicitud_arco_estado`, `PS-28`, `SM04` y `RF-29`: escribe `estado = COMPLETADA` (inválido; CHECK solo permite `'PENDIENTE'`, `'APROBADA'`, `'RECHAZADA'`), omite precondiciones bloqueantes (`sin_ordenes_activas`, `sin_canjes_activos`, `adeudo_fiado == 0`, `saldo_puntos >= 0` + alerta strikes activos), omite borrado físico de `Sesion2FA` y `CodigoVerificacion`, y atribuye erróneamente anonimización de PII a `Usuario` (aplica a `Cliente`). | `esquema-referencia-postgresql.sql:18-26,55-66,180-182`, `politica-seguridad-harrys.md:93`, `maquinas-de-estado.md:100` |

### Módulo 02 — Horarios, Contingencias y Reprogramación (`RB02`, `SD02`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-09` *(renumerado `JD-RS-10` en cruce)* | `RB02:58-65`, `SD02:75-100` | Contingencia/reprogramación (`UC3`) viola `RN-06`, `RF-37`, `RF-106`, `SM01`–`SM03` y jerarquía global de bloqueos: faltan `Pago` (`REVERTIDO`), `Producto`, `CupoDemandaDia`, `MovimientoInventario`, `SaldoPuntos`, `MovimientoPuntos` y `ConfiguracionSistema` (`max_dias_reprogramacion`); no mueve `CupoDemandaDia` ni marca `reprogramada`/`reprogramado = true` ni `ventana_original_id`/`fecha_original`; omite desactivar `PausaEmergencia` (`RF-37`). | `arquitectura-harrys.md:295,301-302`, `maquinas-de-estado.md:31,35,55,59`, `requisitos-funcionales.md:51,140` |

### Módulo 03 — Catálogo, Inventario y Costeo (`RB03`, `SD03`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-10` | `RB03:56-61`, `SD03:52-71` | Entrada de surtido y preparación del día (`UC2`) viola `ck_entrada_surtido_tipo`, `RN-10`, `RN-11` y `RF-52..54`: inserta `EntradaSurtido` también para `PREPARACION_DIA` (CHECK solo admite `'PAQUETE'`, `'MIX'`), usa tipo `'ENTRADA'` inválido en `MovimientoInventario`, omite `CupoDemandaDia`, prorrateo `MIX`, entrada de `Insumo`, `MovimientoInventario` (`sub_stock = 'INSUMO'`), costo sugerido y bloqueo `FOR UPDATE (id ASC)`. | `esquema-referencia-postgresql.sql:488-497,788-792`, `alcance-harrys.md:104-109`, `requisitos-funcionales.md:71-73` |
| `JD-RS-11` | `RB03:63-68`, `SD03:76-95` | Remate y bajas/ajustes (`UC3`) violan `RN-09`, `RN-13`, `RN-14` y `RF-55..60`: `configurarRemate` muta stock sin `MovimientoInventario` ni `RegistroAuditoria` y omite `promo_tipo` (`NX1`/`N_POR_PRECIO`) y modificar/desactivar (`RF-56..57`); `registrarBajaInventario` omite ajustes positivos, alerta sobre unidades reservadas (`RF-58`) y excluir `Insumo.es_consumible_menor = true` de `Pérdida por merma` (`RN-14`), además de `lock_timeout=2s` / `FOR UPDATE (id ASC)`. | `alcance-harrys.md:102,113-116`, `requisitos-funcionales.md:74-79`, `arquitectura-harrys.md:362,488` |

### Módulo 04 — Carrito, Órdenes y Venta Directa (`RB04`, `SD04`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-12` | `RB04:42-54`, `SD04:45-70` | `confirmarOrden` viola `CA-01`, `RN-03`, `RN-04`, `RN-07`, `RN-11` y `PS-16`: faltan `Cliente`, `HorarioDia`, `DiaInhabil`, `PausaEmergencia` y `RemateConfig`; valida `max_ordenes_activas` sin consultar `Orden`; omite tope combinado regular+remate (`RN-07`), excepción de viernes (`RN-04`), `es_del_dia` (`RN-11`) y revalidación de remate (`PS-16`); revisa strikes antes de clasificar modalidad; bloquea `ContadorStrikes` en vez de `Cliente`; falta `Idempotency-Key`. | `arquitectura-harrys.md:295,400-401,466`, `politica-seguridad-harrys.md:65,114`, `alcance-harrys.md:77-98,109` |
| `JD-RS-13` | `RB04:70`, `SD04:97` | `buscarCompromiso` (`RF-67`) promete buscar órdenes o canjes, pero ni `RB04` ni `SD04` declaran la entidad `Canje` (solo consultan `E_ORD`). | `RB04_carrito_ordenes_y_venta_directa.puml:23-32,70`, `SD04_ordenes_cancelacion_y_venta_directa.puml:96-97` |
| `JD-RS-14` | `RB04:71-81`, `SD04:96-126` | Venta directa y anulación del mismo día (`UC3`) violan `RN-15`, `RN-18`, `RN-20`, `RN-21`, `RN-27`, `CA-05`, `SM01` y `SM03`: `registrarVentaDirecta` bloquea `E_PRD` antes de `Cliente`, omite `Idempotency-Key`, permite `FIADO` sin cliente verificado/`fiado_activo`/límite/`MovimientoFiado (CARGO)`/correo P2 y omite `SaldoPuntos`/`MovimientoPuntos` + rehabilitación paralela de strikes; `anularVentaDirecta` omite guardas `modalidad`/`estado`, reversa de `MovimientoFiado`, puntos (saldo negativo + correo `ESTATUS_PUNTOS_NEGATIVOS`), rehabilitación y orden global de bloqueos. | `arquitectura-harrys.md:295,400,481-482`, `maquinas-de-estado.md:29,40,72-73,80,85`, `alcance-harrys.md:123-126,140,148-152,251` |

### Módulo 05 — Cobros, Fiado, Reversas, Expiración, Rescate y Strikes (`RB05`, `SD05a`, `SD05b`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-15` | `RB05:66`, `SD05a:86` | Condonación de fiado viola `ck_pago_estado`, `SM03`, `RN-20` y `RF-82`: usa `CONDONADO` en vez de `'CONDONADO_INCOBRABLE'`, y omite validar `estado_pago == 'FIADO'`, `motivo` obligatorio y `RegistroAuditoria`. | `esquema-referencia-postgresql.sql:591-593`, `maquinas-de-estado.md:77-78`, `alcance-harrys.md:150` |
| `JD-RS-16` | `RB05:53-77`, `SD05a:39-115` | Pre-cobro, cobro y reversas en `SD05a` violan `RN-15`, `RN-19`, `RN-20`, `RN-21`, `RN-27`, `CA-05`, `SM01` y `SM03`: faltan `Producto`, `CupoDemandaDia`, `MovimientoInventario`, `MovimientoPuntos` y `ConfiguracionSistema`; `cobrarOrden` omite descuento físico + `VENTA`, `fiado_activo`/adeudo e `Idempotency-Key`; `revertirMismoDia` no distingue entrega (`RF-76`) vs liquidación (`RF-81` por `pago.pagado_en`), no limpia `pagado_en = NULL`, no re-reserva stock ni inserta `MovimientoFiado (REVERSA)` ni encola correo P2 `ESTATUS_PUNTOS_NEGATIVOS` si saldo queda negativo. | `arquitectura-harrys.md:238-240,295,400,477-479,484`, `maquinas-de-estado.md:32,39,74-75,79,83-84`, `alcance-harrys.md:123-126,146,148,183` |
| `JD-RS-17` | `RB05:79-84`, `SD05b:27-55` | Expiración automática (`UC1`) viola `RN-16`, `RN-22`, `RF-83` y `SM02`: omite por completo expirar `Canje` (devolución de puntos, stock regular, sin strike, correo P2), omite `PausaEmergencia`, `ConfiguracionSistema.expiracion_horas`, `MovimientoInventario (LIBERACION)`, liberación de `CupoDemandaDia` (incl. `revertida = true`) y orden global de bloqueos. | `maquinas-de-estado.md:36-37,60`, `requisitos-funcionales.md:112`, `arquitectura-harrys.md:295` |
| `JD-RS-18` | `RB05:86-95`, `SD05b:57-93` | Rescate y strikes (`UC2–UC3`) violan `ck_mov_strikes_tipo`, `SM01`, `SM03`, `RF-84` y `RF-88`: usa `'RESCATE'` (debe ser `'REVERSION_RESCATE'`) y `'REACTIVACION'` (CHECK solo admite `SUMA_EXPIRACION`, `REVERSION_RESCATE`, `PROGRESO_REHAB`, `DESBLOQUEO_REHAB`, `AJUSTE_ADMIN`, `REINICIO_SEMESTRAL`); `rescatarOrden` bloquea `E_PRD` antes de `cliente -> orden`, devuelve `409 STOCK_INSUFICIENTE` en vez de `409 STOCK_INSUFICIENTE_RESCATE`, omite `MovimientoInventario (VENTA)`, `RegistroAuditoria` y flujo `FIADO`/`CONTADO`; `UC3` omite `REINICIO_SEMESTRAL` (`RF-88`) y auto-bloqueo/correo al sumar strike manual. | `esquema-referencia-postgresql.sql:716-718`, `maquinas-de-estado.md:38,43,81-82`, `arquitectura-harrys.md:295,480,538` |

### Módulo 06 — Fidelidad, Canjes y Outbox SMTP (`RB06`, `SD06`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-19` | `RB06:45-60`, `SD06:45-88` | Canjes (`UC1–UC2`) violan `RN-07`, `RN-22`, `RN-24` y `SM02`: nunca actualizan `SaldoPuntos.puntos_actuales` (solo `MovimientoPuntos`), omiten `cantidad <= max_unidades_por_producto_app`, `costo * cantidad`, `VentanaEntrega` (sin cupo), `MovimientoInventario`, conflicto `ux_canje_activo_cliente`, saldo insuficiente en sustitución, guardas de reversa/mismo día y orden global de bloqueos (`cliente -> canje -> producto id ASC`). | `arquitectura-harrys.md:295,362`, `maquinas-de-estado.md:54,56-58,61`, `alcance-harrys.md:154,158-162` |
| `JD-RS-20` | `SD06:93-115` | `OutboxWorker` (`UC3`) viola `PS-49`, `PS-26`, `PS-34`, `SM06` y `RF-110`: no purga `cuerpo_texto` de `P1` al pasar a `EXPIRADO` o `FALLIDO` (solo en `ENVIADO`), omite `WHERE proximo_intento_en <= NOW()`, `email_proveedor_uso_id`, failover en cascada/`cuota_agotada_hasta` y limpieza de destinatario en `ultimo_error`. | `politica-seguridad-harrys.md:91,95,111`, `maquinas-de-estado.md:131-133,136`, `arquitectura-harrys.md:190,193,383-384` |

### Módulo 07 — Reportes y Auditoría (`RB07`, `SD07`)

| ID | Ubicación | Defecto confirmado | Referencias de prueba |
| :--- | :--- | :--- | :--- |
| `JD-RS-21` | `RB07:39-44`, `SD07:38-42,50` | Reportes financieros y ranking violan `RN-14`, `RN-26` y `RF-113..114`: atribuyen `condonado_en`/incobrables a `OrdenLinea` en vez de `Pago.condonado_en` (`CONDONADO_INCOBRABLE`), omiten costo de recompensas canjeadas y fórmula de ganancia neta, omiten `Insumo.es_consumible_menor` en merma, y `calcularRankingRotacion` no cruza `Orden` para excluir canceladas/anuladas/expiradas. | `esquema-referencia-postgresql.sql:460,550-563,577-586`, `alcance-harrys.md:116,172-179` |
| `JD-RS-22` | `RB07:17`, `SD07:66-69` | Evaluación de alertas viola `RF-118`, `PS-07` y `PS-47`: confunde `"bloqueo por strikes"` de cliente con bloqueo de cuenta `ADMIN` (`PS-07`), y combina fallos de login + 2FA en vez de contar `>= 10` fallos de segundo factor de una cuenta en 1 hora (alcance privado `ADMIN`). | `requisitos-funcionales.md:157`, `politica-seguridad-harrys.md:29,56` |

*(Nota: la numeración total de `CRITICAL` confirmados asciende a **22** ítems consolidados — originalmente agrupados en 23 al separar `JD-RS-09` depuración `Usuario`, que pasa abajo a `SUSPECT` por diferencia de severidad `CRITICAL`/`WARNING` entre jueces.)*

---

## 3. Hallazgos `SUSPECT` (1 juez `CRITICAL`, otro `WARNING`/no reportado)

| ID | Ubicación | Hallazgo | Clasificación A / B |
| :--- | :--- | :--- | :--- |
| `JD-SUS-01` | `RB01:100-102`, `SD01b:91-97` | Depuración automática borra `CuentaAcceso` y `Cliente` sin borrar la fila padre `Usuario` (`cliente.usuario_id ON DELETE RESTRICT`) ni leer `ConfiguracionSistema.depuracion_cuentas_horas`. | A: `WARNING` / B: `CRITICAL` |
| `JD-SUS-02` | `RB03:16,45,51-54`, `SD03:18` | `K_CRUD` declarado sin mensajes en `SD03` (`RF-42..51` e imágenes WebP `PS-24`/`PS-25` sin modelar). | A: `CRITICAL` / B: `WARNING` |
| `JD-SUS-03` | `RB06:37,42-43`, `SD06:39-43` | `Visitante` marcando avisos como leídos (viola `RF-104` / RBAC; solo `CLIENTE` autenticado marca leídos). | A: no aislado / B: `CRITICAL` |
| `JD-SUS-04` | `RB06:21-22,53,62-69`, `SD06` | `K_ADM` y `K_PTS` declarados en `RB06` pero ausentes en `SD06`, y alertas `PS-34` 80 %/40 % sin modelar. | A: `CRITICAL` / B: `WARNING` |
| `JD-SUS-05` | `SD04:81-91` | `cancelarOrdenCliente` omite orden global de bloqueos, anti-IDOR `404`, `409 CANCELACION_FUERA_DE_PLAZO` y emite `LIBERACION` incluso en `bajo_demanda`. | A: `WARNING` / B: `CRITICAL` |
| `JD-SUS-06` | `SD04:66` | Devuelve `total_mxn` en lugar de `total_centavos` (`arquitectura-harrys.md:401,466`). | A: `WARNING` / B: `CRITICAL` (dentro de `JD-RS-12`) |
| `JD-SUS-07` | `SD06:93-96` | Cierre de `critical [FOR UPDATE SKIP LOCKED]` antes del envío SMTP (riesgo de duplicación o agotamiento de pool / `idle_in_transaction_session_timeout`). | A: no aislado / B: `CRITICAL` |

---

## 4. `INFO` / `WARNING` / `SUGGESTION`

- **`JD-INFO-01`** — Flechas asíncronas `->>` usadas para escrituras síncronas en transacción (`RegistroAuditoria`, `EventoSeguridad`, `MovimientoInventario`) en `SD01a/01b/02/03` (`RF-115`).
- **`JD-INFO-02`** — Barras `++`/`--` desbalanceadas o respuestas HTTP emitidas dentro de `critical` antes del commit (`SD01a`, `SD02`, `SD04`, `SD05a`), y `K_AUTH`/`K_2FA` activos entre dos peticiones HTTP separadas en `SD01a`.
- **`JD-INFO-03`** — Paridad `RBNN`/`SDNN` menor: `CorreoSMTP` (`B_MAIL`) declarado en `RB01/02/05` y omitido en `SD01a/01b/02/05a/05b`; `RB01` omite `K_AUD -> E_SEG`, `K_2FA -> K_MAIL` y `K_ARCO -> E_SES/E_DISP/E_TOTP/E_S2FA/E_COD`; `RB07`/`SD07` `K_REG`/`K_SEG` sin caller externo.
- **`JD-INFO-04`** — `SD02`: etiquetas exactas `RN-04` (`Abierta`, `Fuera de horario (Solo pedidos)`, `Cerrada / Modo consulta`), `RF-31` datos bancarios solo `CLIENTE`, `RF-34` vía `ConfiguracionSistema.excepcion_viernes_activa`, `K_AUTO` leer `ConfiguracionSistema` y `VentanaEntrega`.
- **`JD-INFO-05`** — `SD06`: `4` esperas de backoff (`1, 5, 15, 15 min`, 5° fallo → `FALLIDO`), `ConfiguracionSistema.depuracion_correos_dias` (en lugar de `30` fijo), `AvisoInApp` solo en cancelación admin (`RF-101`), y nota de línea 36 alineada a `RN-06`/`RN-16`/`RN-27`.
- **`JD-INFO-06`** — `SD07`: allowlist Dapper (`PS-18`), filtro por ID interno (`RN-01`), nota `America/Mexico_City`, exclusión de `CONFIRMADA`/`EXPIRADA` en ranking. **Hallazgo preexistente de esquema SQL:** `canje` en [esquema-referencia-postgresql.sql](../../modelado-de-datos/esquema-referencia-postgresql.sql#L600-L616) no tiene columna `entregado_en` para atribución exacta de periodo del costo de recompensas canjeadas.
- **`JD-INFO-07`** — `SD03`: rama `else [evaluar alertas de stock bajo]` sin flecha de actor inicial; redacción `"vínculo ProductoInsumo"` en lugar de `"receta ProductoInsumo"` (`RN-11`).
- **`JD-INFO-08`** — `SD05b`: loop de expiración envuelto en un único `critical` etiquetado `"por registro"` (ubicar `critical` dentro del `loop`).

---

## 5. Bloque de Veredicto Judgment Day

```yaml
target_identity: F32C2D7BCD8A183A29AECD15B30B9AD2F7129802253303B06E97F2E8ED87817A
round: 1
confirmed: 22
suspect: 7
contradictions: 0
info: 8
fix_work_units: []
scoped_rejudgment: not_run
terminal_state: escalated
skill_resolution: paths-injected — .agents/skills/plantuml-diagrama-robustez/SKILL.md, .agents/skills/plantuml-diagrama-secuencia/SKILL.md
```

**`JUDGMENT: ESCALATED ⚠️`**

---

## 6. Siguiente paso requerido

Decidir si se ejecuta la **Ronda 1 de correcciones** sobre:
- Los **22 `CRITICAL` confirmados** (`JD-RS-01`–`JD-RS-22`), y
- Opcionalmente los **`SUSPECT` fácticos** (`JD-SUS-01` a `JD-SUS-07`, especialmente `Usuario` huérfano en `SD01b`, `Visitante` marcando avisos leídos en `RB06`/`SD06`, `K_CRUD`/`K_ADM`/`K_PTS`, `total_centavos`, `cancelarOrdenCliente` y cierre de `SKIP LOCKED` en `SD06`).

Tras aplicar los cambios, se re-ejecutarán `check_robustness.py`, `check_sequence.py`, render PNG y la **Ronda 2** de re-juicio ciego (`-v2.md`).
