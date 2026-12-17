# Re-verificación documental de sincronización de contratos — Harry'S

| Campo | Detalle |
| ----- | ----- |
| **Fecha** | 16 de diciembre de 2026 |
| **Tipo** | Re-verificación documental de contratos de autenticación, administración de cuentas y correo transaccional |
| **Alcance** | Solo documentación; no se inspeccionó ni modificó una aplicación ejecutable |
| **Documentos rectores** | [Alcance v2.12](../../alcance-harrys.md), [Arquitectura v3.6](../../arquitectura-harrys.md) y [Política de Seguridad v1.2](../../politica-seguridad-harrys.md) |
| **Antecedentes** | [Auditoría documental v4](./auditoria-docs-harrys-2026-12-16-v4.md) y [re-auditoría de seguridad v3](../seguridad/auditoria-diseno-seguridad-2026-12-16-v3.md) |

## 1. Objetivo y método

Se releyeron los tres documentos rectores y se contrastaron sus descripciones paralelas, tablas de contratos, historial vigente y referencias cruzadas. La comprobación se limitó a afirmaciones observables en Markdown mediante búsquedas y aserciones de solo lectura; no prueba que exista protección equivalente en tiempo de ejecución.

No se incrementaron versiones: las correcciones sincronizan y precisan contratos ya aprobados en v2.12, v3.6 y v1.2, sin cambiar valores numéricos de seguridad, agregar eventos de producto ni ampliar el alcance. Los historiales vigentes dejan constancia de la precisión en el mismo corte documental.

## 2. Resultado de los cinco hallazgos

| ID | Resultado documental | Evidencia sincronizada y límite |
| :---- | :---- | :---- |
| C-01 | Verificado | El OTP de registro solo confirma el correo y activa la cuenta. No crea sesión ni dispositivo verificado; el primer login normal conserva el segundo factor exigido por `RN-01`. La verificación independiente no señaló defectos en este punto. |
| C-02 | Verificado | El restablecimiento manual de contraseña y el reinicio del TOTP de un cliente exigen identidad presencial, motivo y TOTP propio del `ADMIN`; documentan auditoría, revocaciones y rechazo sin mutación. La recuperación del TOTP del `ADMIN` queda exclusivamente en `admin-reset-totp` del servidor. La verificación independiente no señaló defectos en este punto. |
| C-03 | Corregido y re-verificado en texto | PS-13, PS-33, PS-34, la sección 9.1 y los contratos REST ahora conservan los límites numéricos y hacen observable `429` + `Retry-After` de forma equivalente para claves reales o sombra: cuarto registro por correo/teléfono por hora, *cooldown* de 60 s, sexto envío diario, solicitudes posteriores al agotamiento de 5 intentos OTP, cuarto intento de recuperación y topes globales/IP. Se distinguen los primeros cinco fallos OTP (`200` genérico, contador compartido, invalidación en el quinto) del límite público posterior. Se preservaron `400 DOMINIO_CORREO_INVALIDO`, `409 USUARIO_NO_DISPONIBLE`, aviso al correo existente, fallo genérico por teléfono y recuperación uniforme exista o no la cuenta. Falta comprobarlo en ejecución. |
| C-04 | Corregido y re-verificado en texto | No se envían comprobantes, códigos ni detalles de canje por correo. Sí se conserva el inventario completo de avisos autorizado por `RN-06`, `RN-16` y `RN-27`: pausa de emergencia, día inhábil, reprogramación, cancelación administrativa o automática y expiración de órdenes/canjes. La mención de expiración en `RN-27` sincroniza el inventario con el mandato ya existente de `RN-16`; no agrega un evento nuevo. Falta comprobarlo en ejecución. |
| C-05 | Corregido y re-verificado en texto | El Outbox garantiza encolado durable y atómico, no entrega ni terminación universal. Una falla SMTP temporal consume como máximo 5 intentos antes de `FALLIDO`; solo los mensajes con vigencia pasan a `EXPIRADO` cuando corresponde. Los diferidos por cuota no consumen intentos y pueden permanecer `PENDIENTE` hasta que haya capacidad o venza su vigencia. Falta comprobarlo en ejecución. |

## 3. Comprobaciones reproducibles ejecutadas

### RED de corrección C-03/C-04/C-05

Comando de solo lectura, ejecutado antes de corregir los textos:

```bash
python -c 'from pathlib import Path; p=Path("docs/politica-seguridad-harrys.md").read_text(encoding="utf-8"); a=Path("docs/arquitectura-harrys.md").read_text(encoding="utf-8"); s=Path("docs/alcance-harrys.md").read_text(encoding="utf-8"); r=Path("docs/reportes/documentacion/auditoria-sincronizacion-contratos-2026-12-16.md").read_text(encoding="utf-8"); checks={"C03 limites 429 universales": "independientemente de que exista una cuenta" in p and "60 s" in p and "quinto intento fallido" in p, "C03 recovery uniforme": "recuperación de contraseña" in p and "exista o no la cuenta" in p, "C03 baseline duplicados y dominio": "DOMINIO_CORREO_INVALIDO" in a and "teléfono ya registrado" in a, "C04 inventario completo": "expiración automática de órdenes y canjes" in s and "día inhábil" in s and "pausa de emergencia" in s, "C04 reporte no restringe": "Se preservan únicamente" not in r, "C05 pendientes por cuota": "pueden permanecer `PENDIENTE`" in s and "puede permanecer `PENDIENTE`" in a, "C05 sin estado final universal": all(x not in s+a+r for x in ["cada mensaje termina", "termina explícitamente", "El Outbox alcanza `FALLIDO` o `EXPIRADO`"])}; print("\n".join("{}: {}".format(k,"PASS" if v else "FAIL") for k,v in checks.items())); raise SystemExit(0 if all(checks.values()) else 1)'
```

Resultado observado: código 1; 7/7 comprobaciones `FAIL`.

### GREEN de corrección C-03/C-04/C-05

Se repitió exactamente el comando anterior tras las correcciones. Resultado observado: código 0; 7/7 comprobaciones `PASS`.

### PRESERVE

Comando de solo lectura:

```bash
python -c 'from pathlib import Path; p=Path("docs/politica-seguridad-harrys.md").read_text(encoding="utf-8"); a=Path("docs/arquitectura-harrys.md").read_text(encoding="utf-8"); s=Path("docs/alcance-harrys.md").read_text(encoding="utf-8"); checks={"PS10 cinco fallos": "Tras 5 intentos fallidos" in p, "PS11 60s y cinco envios": "espera de 60 s y tope de 5 envíos" in p, "Registro tres por hora": "3 por hora por correo normalizado y 3 por hora por teléfono normalizado" in p, "Recovery tres por hora": "3 solicitudes por hora por correo normalizado" in p, "Username publico": "409 USUARIO_NO_DISPONIBLE" in a, "Dominio publico": "400 DOMINIO_CORREO_INVALIDO" in a, "Aviso correo duplicado": "correo existente recibe un aviso" in a, "Telefono generico": "teléfono ya registrado falla internamente sin correo" in a, "RN16 expiracion": "Las órdenes y canjes del día no recogidos expiran" in s, "Versiones": "**Versión** | 2.12" in s and "versión 3.6" in a and "**Versión** | 1.2" in p}; print("\n".join("{}: {}".format(k,"PASS" if v else "FAIL") for k,v in checks.items())); raise SystemExit(0 if all(checks.values()) else 1)'
```

Resultado observado: código 0; 10/10 comprobaciones `PASS`.

También se ejecutó `git diff --check`; resultado observado: código 0, con advertencias informativas LF→CRLF y sin errores de espacios.

## 4. Pruebas futuras necesarias

Cuando exista implementación ejecutable, las afirmaciones anteriores deben verificarse con pruebas de integración que comparen código HTTP, cuerpo, temporización dentro de tolerancias definidas, filas de `email_outbox`, contadores reales/sombra, sesiones, dispositivos y auditoría antes y después de cada caso. En particular:

1. OTP correcto activa sin emitir sesión ni cookie de dispositivo; el login posterior exige segundo factor.
2. Los primeros cinco OTP inválidos responden uniformemente, comparten contabilidad e invalidan en el quinto; solicitudes posteriores reciben `429` equivalente para desafío real o sombra.
3. Registro, reenvío, corrección y recuperación aplican cada `429` documentado sin revelar existencia; las supresiones internas conservan cuerpo y tiempo externos equivalentes.
4. Restablecimientos administrativos fallidos no mutan contraseña, TOTP, códigos, sesiones ni dispositivos; los exitosos aplican todas las revocaciones y auditoría.
5. Los avisos de pausa, inhábil, reprogramación, cancelación y expiración se encolan solo en los casos autorizados por `RN-06`, `RN-16` y `RN-27`, sin comprobantes de canje.
6. El Outbox marca `FALLIDO` tras cinco fallos SMTP temporales, `EXPIRADO` solo cuando existe vigencia aplicable y mantiene `PENDIENTE` los diferidos por cuota sin consumir intentos.

## 5. Veredicto

La **coherencia textual** de C-01 a C-05 queda comprobada por las aserciones reproducibles anteriores. El reporte no cierra ni certifica implementación, temporización real, persistencia de contadores, despacho SMTP, despliegue o protección efectiva en ejecución; esos puntos permanecen pendientes de las pruebas de integración indicadas.
