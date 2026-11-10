# Catálogo inicial de casos de prueba QA — SICAFIN

**Documento relacionado:** [Plan Maestro](<Plan Maestro de Pruebas QA — SICAFIN.md>)
**Versión:** 1.0
**Estado:** Catálogo inicial; datos y oráculos deben completarse antes de ejecución formal
**Fecha:** 29 de octubre de 2026

## 1. Cómo utilizar este catálogo

1. Registre versión, commit, ambiente, fecha y ejecutor.
2. Prepare únicamente datos sintéticos.
3. Ejecute cada paso en orden y anote el resultado real.
4. Adjunte evidencia con el ID del caso.
5. Marque `Aprobado`, `Fallido`, `Bloqueado` o `No aplica`.
6. Si falla, cree un defecto y vincúlelo; no cambie el resultado esperado para lograr que pase.

Los textos exactos de mensajes y los valores límite que aún no constan en una especificación deberán validarse con el responsable funcional antes de convertirlos en oráculo definitivo.

## 2. Datos sintéticos base

Antes de ejecutar cada caso, registrar identificadores concretos, saldos, importes, fechas, tasas, precisión y resultado calculado por una fuente independiente. Los nombres D-* son plantillas de datos, no semillas ya creadas. Si falta un valor necesario para decidir el resultado, marcar el caso como Bloqueado. Separar cada acción de los pasos resumidos en el registro de ejecución y conservar el orden.

| ID | Descripción |
|---|---|
| D-ADMIN | Usuario Administrador activo con permisos completos |
| D-GER | Usuario Gerente activo |
| D-CON | Usuario Contador activo |
| D-CAJ | Usuario Cajero activo y caja asignada |
| D-SOC-A | Socio activo con identificación sintética válida |
| D-SOC-P | Socio pendiente sin productos |
| D-AHO-A | Cuenta de ahorro activa de D-SOC-A con saldo conocido |
| D-CRE-A | Crédito activo con cronograma, saldo y cuota vencida conocidos |
| D-PER-A | Periodo contable abierto |
| D-PER-C | Periodo contable cerrado |

## 3. Seguridad

### CP-SEG-001 — Inicio de sesión válido

- **Traza:** COB-SEG-01 / SRC-README Seguridad.
- **Prioridad:** P0.
- **Precondiciones:** ambiente QA iniciado; D-ADMIN activo y no bloqueado.
- **Pasos:**
  1. Abra SICAFIN.
  2. Ingrese el usuario de D-ADMIN.
  3. Ingrese su contraseña válida.
  4. Active la acción de inicio de sesión.
- **Resultado esperado:** se muestra la pantalla principal; la identidad corresponde a D-ADMIN; el menú refleja sus permisos; se registra el ingreso sin exponer la contraseña.

### CP-SEG-002 — Credenciales inválidas y bloqueo

- **Traza:** COB-SEG-01 / SRC-README Seguridad.
- **Prioridad:** P0.
- **Precondiciones:** usuario sintético activo y contador de intentos reiniciado.
- **Pasos:**
  1. Ingrese el usuario válido.
  2. Ingrese una contraseña inválida.
  3. Intente iniciar sesión hasta alcanzar el límite configurado.
  4. Ingrese la contraseña válida.
- **Resultado esperado:** cada intento inválido es rechazado sin revelar si la contraseña era parcialmente correcta; al alcanzar el límite la cuenta queda bloqueada; el acceso posterior se rechaza; la auditoría conserva actor/contexto sin secretos.

### CP-SEG-003 — Cierre de sesión

- **Traza:** COB-SEG-01 / SRC-README Seguridad.
- **Prioridad:** P0.
- **Precondiciones:** sesión válida iniciada.
- **Pasos:**
  1. Active la acción de cerrar sesión.
  2. Intente volver a una ruta protegida mediante navegación disponible.
- **Resultado esperado:** la sesión se elimina, se muestra el login y no se accede a contenido protegido sin autenticarse otra vez.

### CP-SEG-004 — Autorización denegada por rol

- **Traza:** COB-SEG-02 / SRC-README Seguridad.
- **Prioridad:** P0.
- **Precondiciones:** matriz rol–permiso aprobada; sesión D-CAJ.
- **Pasos:**
  1. Intente abrir una ruta administrativa no asignada al Cajero.
  2. Intente ejecutar directamente la operación protegida por el medio disponible en la aplicación.
- **Resultado esperado:** la ruta no se ofrece o se deniega; el backend también rechaza la operación; no cambia ningún dato; el rechazo queda trazable según la política.

## 4. Socios

### CP-SOC-001 — Registro con identificación válida

- **Traza:** COB-SOC-01 / SRC-README Socios.
- **Prioridad:** P1.
- **Precondiciones:** D-CAJ con permiso de registro; identificación sintética válida y no registrada.
- **Pasos:** abra el registro; complete cada campo obligatorio; confirme el registro; consulte el socio creado.
- **Resultado esperado:** se crea una sola ficha en el estado inicial definido; la identificación se conserva; los datos consultados coinciden con la entrada; existe auditoría.

### CP-SOC-002 — Identificación inválida o duplicada

- **Traza:** COB-SOC-01 / SRC-README Socios.
- **Prioridad:** P1.
- **Precondiciones:** identificación inválida y otra ya registrada.
- **Pasos:** intente registrar primero la inválida; corrija e ingrese la duplicada; confirme cada intento.
- **Resultado esperado:** ambos intentos son rechazados con causa observable; no se crea una segunda ficha ni quedan datos parciales.

### CP-SOC-003 — Transición de estado no permitida

- **Traza:** COB-SOC-01 / SRC-README Socios.
- **Prioridad:** P1.
- **Precondiciones:** socio con productos/saldos que impiden el cierre según regla documentada.
- **Pasos:** consulte el socio; solicite su cierre; confirme la acción.
- **Resultado esperado:** se rechaza la transición indicando la condición pendiente; estado y productos permanecen sin cambio.

## 5. Ahorros

### CP-AHO-001 — Apertura de cuenta

- **Traza:** COB-AHO-01 / SRC-README Ahorros.
- **Prioridad:** P0.
- **Precondiciones:** D-SOC-A elegible; producto habilitado con mapeos contables completos.
- **Pasos:** seleccione el socio; seleccione el producto; complete los términos; confirme la apertura.
- **Resultado esperado:** se crea una sola cuenta con número único, estado y términos correctos; la operación queda auditada.

### CP-AHO-002 — Depósito contabilizado atómicamente

- **Traza:** COB-AHO-01, COB-CON-01 / SRC-README Ahorros y Contabilidad.
- **Prioridad:** P0.
- **Precondiciones:** D-AHO-A; turno D-CAJ abierto; periodo abierto; saldo inicial conocido.
- **Pasos:** capture el saldo inicial; registre un depósito conocido; confirme; consulte saldo, movimiento, caja y asiento.
- **Resultado esperado:** saldo final = saldo inicial + depósito; existe un único movimiento; caja refleja el importe; asiento balanceado y vinculado; todos los efectos comparten la confirmación.

### CP-AHO-003 — Retiro sin saldo suficiente

- **Traza:** COB-AHO-01 / SRC-README Ahorros.
- **Prioridad:** P0.
- **Precondiciones:** D-AHO-A con saldo disponible conocido; turno abierto.
- **Pasos:** capture estados iniciales; solicite un retiro superior al disponible; confirme; vuelva a consultar.
- **Resultado esperado:** rechazo con causa; saldo, libro, caja y contabilidad permanecen iguales; no existe efecto parcial.

### CP-AHO-004 — Transferencia entre cuentas

- **Traza:** COB-AHO-02 / SRC-README Ahorros.
- **Prioridad:** P0.
- **Precondiciones:** dos cuentas activas con saldos conocidos.
- **Pasos:** registre la transferencia; confirme; consulte ambas cuentas y la contabilidad.
- **Resultado esperado:** origen disminuye y destino aumenta exactamente por el mismo importe; movimientos vinculados; asiento balanceado; sin creación o pérdida de valor.

### CP-AHO-005 — Interés y redondeo

- **Traza:** COB-AHO-02 / SRC-README Ahorros.
- **Prioridad:** P1.
- **Precondiciones:** cuenta y fechas con resultado calculado independientemente según regla vigente.
- **Pasos:** ejecute el cálculo/capitalización para el periodo; consulte detalle y saldo.
- **Resultado esperado:** días, base, tasa, importe y redondeo coinciden con el oráculo aprobado; se contabiliza una sola vez.

### CP-AHO-006 — Reverso de movimiento

- **Traza:** COB-AHO-02, COB-CON-02 / SRC-README Inmutabilidad.
- **Prioridad:** P0.
- **Precondiciones:** movimiento reversible confirmado; usuario autorizado.
- **Pasos:** capture el estado; solicite el reverso; confirme; consulte operación original, reverso, saldo y asientos.
- **Resultado esperado:** el original no se edita ni elimina; existe operación inversa vinculada; saldo retorna al valor esperado; asiento espejo balanceado y auditado.

## 6. Crédito

### CP-CRE-001 — Solicitud y evaluación

- **Traza:** COB-CRE-01 / SRC-README Crédito.
- **Prioridad:** P0.
- **Precondiciones:** socio elegible; producto habilitado; datos financieros sintéticos completos.
- **Pasos:** registre la solicitud; complete la evaluación; consulte estado e información persistida.
- **Resultado esperado:** solicitud única, cálculo reproducible, estado permitido y trazabilidad de actor/fecha.

### CP-CRE-002 — Principio de cuatro ojos

- **Traza:** COB-CRE-01 / SRC-README Crédito.
- **Prioridad:** P0.
- **Precondiciones:** solicitud creada por un usuario sujeto a segregación.
- **Pasos:** con el mismo usuario intente aprobar; con un usuario autorizado distinto repita la aprobación.
- **Resultado esperado:** autoaprobación rechazada sin cambios; aprobación independiente permitida si cumple reglas; ambos intentos trazables.

### CP-CRE-003 — Tabla de amortización francesa

- **Traza:** COB-CRE-02 / SRC-README Crédito.
- **Prioridad:** P0.
- **Precondiciones:** capital, tasa, plazo y fechas con tabla calculada por oráculo independiente.
- **Pasos:** genere el cronograma; exporte/consulte cuotas; compare cada componente y totales.
- **Resultado esperado:** fechas, capital, interés, cuota, saldo y redondeo coinciden con el oráculo; saldo final es cero dentro de la precisión aprobada.

### CP-CRE-004 — Desembolso contabilizado

- **Traza:** COB-CRE-02, COB-CON-01 / SRC-README Crédito y Contabilidad.
- **Prioridad:** P0.
- **Precondiciones:** crédito aprobado; periodo abierto; mapeos completos; turno cuando aplique efectivo.
- **Pasos:** capture estados; desembolse; consulte crédito, caja/cuenta destino y asiento.
- **Resultado esperado:** crédito pasa al estado correcto; importe se entrega una vez; asiento balanceado y vinculado; no hay efecto parcial.

### CP-CRE-005 — Pago y orden de imputación

- **Traza:** COB-CRE-02 / SRC-README Crédito.
- **Prioridad:** P0.
- **Precondiciones:** D-CRE-A con mora, cargos, interés y capital conocidos.
- **Pasos:** registre un pago menor que la deuda total; confirme; consulte aplicación y saldos.
- **Resultado esperado:** el importe se imputa en orden Mora → Cargos → Interés → Capital; suma aplicada = importe recibido; contabilidad y caja coinciden.

### CP-CRE-006 — Calificación y provisión de mora

- **Traza:** COB-CRE-03 / SRC-README Crédito.
- **Prioridad:** P1.
- **Precondiciones:** cartera sintética en límites de la política de calificación versionada y fecha operativa fija. A1–E solo se utiliza al comprobar la implementación actual; para aceptación RF-13/RNF-23 se requiere la política aprobada de la entrega y resolución de N-02.
- **Pasos:** ejecute la calificación; consulte categorías; ejecute provisión mensual; consulte asiento.
- **Resultado esperado:** cada crédito recibe la categoría del rango aprobado; provisión coincide con el cálculo independiente; se genera un único asiento balanceado.

### CP-CRE-007 — Reestructuración autorizada

- **Traza:** COB-CRE-03 / SRC-README Crédito.
- **Prioridad:** P1.
- **Precondiciones:** crédito elegible; solicitante y aprobador distintos.
- **Pasos:** solicite reestructuración; apruebe con usuario distinto; consulte cronogramas histórico y vigente.
- **Resultado esperado:** se conserva la fotografía histórica; el nuevo cronograma queda vigente; no se borra historial; se cumple segregación.

## 7. Aportes, caja y contabilidad

### CP-APO-001 — Compra de certificado y dividendo

- **Traza:** COB-APO-01 / SRC-README Aportes.
- **Prioridad:** P1.
- **Precondiciones:** socio y producto elegibles; mapeos completos.
- **Pasos:** compre un certificado; liquide un dividendo de prueba; consulte cuenta, movimientos y asientos.
- **Resultado esperado:** titularidad e importes correctos; dividendo aplicado una sola vez; efectos contables balanceados.

### CP-CAJ-001 — Operación sin turno

- **Traza:** COB-CAJ-01 / SRC-README Regla de Ventanilla.
- **Prioridad:** P0.
- **Precondiciones:** D-CAJ sin turno abierto; D-AHO-A.
- **Pasos:** capture saldo; intente un retiro en efectivo; confirme; consulte saldo, caja y contabilidad.
- **Resultado esperado:** operación rechazada; todos los estados permanecen iguales; no existe movimiento parcial.

### CP-CAJ-002 — Apertura y movimiento de caja

- **Traza:** COB-CAJ-01 / SRC-README Caja.
- **Prioridad:** P0.
- **Precondiciones:** D-CAJ sin otro turno abierto y fondo inicial conocido.
- **Pasos:** abra turno; registre una operación de efectivo válida; consulte el turno.
- **Resultado esperado:** turno único con fondo correcto; movimiento vinculado al cajero/caja; saldo teórico actualizado.

### CP-CAJ-003 — Arqueo y cierre con diferencia

- **Traza:** COB-CAJ-01 / SRC-README Caja.
- **Prioridad:** P0.
- **Precondiciones:** turno abierto con saldo teórico conocido.
- **Pasos:** capture efectivo contado diferente; ejecute arqueo; confirme cierre; consulte diferencia y auditoría.
- **Resultado esperado:** sobrante/faltante calculado exactamente; cierre registra responsable y valores; el turno no admite nuevas operaciones.

### CP-CON-001 — Rechazo de asiento descuadrado

- **Traza:** COB-CON-01 / SRC-README Integridad Contable.
- **Prioridad:** P0.
- **Precondiciones:** usuario autorizado; periodo abierto.
- **Pasos:** prepare un asiento donde débitos ≠ créditos; intente publicarlo; consulte diario.
- **Resultado esperado:** publicación rechazada; no queda asiento publicado ni saldo parcial; causa observable y trazable.

### CP-CON-002 — Mapeo contable faltante

- **Traza:** COB-CON-01 / SRC-README Contabilidad.
- **Prioridad:** P0.
- **Precondiciones:** producto de prueba sin un rol contable obligatorio.
- **Pasos:** intente ejecutar una operación financiera que requiera el rol; consulte estados relacionados.
- **Resultado esperado:** operación completa rechazada antes de persistir efectos; se identifica el mapeo faltante sin crear movimiento/asiento parcial.

### CP-CON-003 — Operación sobre periodo cerrado

- **Traza:** COB-CON-02 / SRC-README Contabilidad.
- **Prioridad:** P0.
- **Precondiciones:** D-PER-C; datos iniciales capturados.
- **Pasos:** intente registrar una operación con fecha valor del periodo cerrado; consulte diario y producto.
- **Resultado esperado:** rechazo; no se reabre el periodo; no cambian saldos, movimientos ni asientos.

### CP-CON-004 — Reverso mediante asiento espejo

- **Traza:** COB-CON-02 / SRC-README Inmutabilidad.
- **Prioridad:** P0.
- **Precondiciones:** asiento publicado reversible; usuario autorizado; periodo permitido.
- **Pasos:** solicite reverso; confirme; consulte original y nuevo asiento.
- **Resultado esperado:** original permanece inmutable; nuevo asiento invierte débitos/créditos, está balanceado, vinculado y auditado.

## 8. Reportes, datos y ambiente

### CP-REP-001 — PDF conciliado

- **Traza:** COB-REP-01 / SRC-README Reportes.
- **Prioridad:** P1.
- **Precondiciones:** conjunto sintético cerrado con totales conocidos.
- **Pasos:** genere el PDF para el corte; abra el archivo; compare encabezado, rango, filas y totales con la consulta fuente.
- **Resultado esperado:** archivo legible, periodo/entidad correctos y todos los valores iguales a la fuente; sin datos fuera del filtro.

### CP-REP-002 — Excel conciliado

- **Traza:** COB-REP-01 / SRC-README Reportes.
- **Prioridad:** P1.
- **Precondiciones:** mismo conjunto de CP-REP-001.
- **Pasos:** exporte Excel; abra el archivo; compare estructura, tipos, filas y totales.
- **Resultado esperado:** archivo abre sin reparación; datos y totales coinciden; fechas/números mantienen tipo utilizable.

### CP-DAT-001 — Respaldo y restauración

- **Traza:** COB-DAT-01 / SRC-README Integridad.
- **Prioridad:** P0.
- **Precondiciones:** base QA con conjunto controlado y hash/conteos registrados.
- **Pasos:** cree respaldo; restaure en ubicación aislada; abra con la clave autorizada; ejecute comprobación de integridad; compare datos y auditoría.
- **Resultado esperado:** restauración utilizable; `integrity_check` satisfactorio; conteos, saldos y registros críticos coinciden; original no se modifica.

### CP-DAT-002 — Protección del archivo cifrado

- **Traza:** COB-DAT-01 / SRC-README Cifrado; SRC-ENV.
- **Prioridad:** P0.
- **Precondiciones:** base QA cerrada y copia aislada.
- **Pasos:** intente abrir la copia sin clave; intente con clave incorrecta; abra con clave correcta.
- **Resultado esperado:** los dos primeros intentos no permiten leer datos; la clave correcta permite acceso; ninguna clave aparece en logs.

### CP-ENV-001 — Separación de ambientes

- **Traza:** COB-ENV-01 / SRC-ENV.
- **Prioridad:** P0.
- **Precondiciones:** Development y QA configurados con registros distintivos.
- **Pasos:** inicie Development y consulte el marcador; cierre; inicie QA y consulte el marcador y ruta efectiva.
- **Resultado esperado:** cada ambiente usa configuración y base propias; ningún registro de Development aparece en QA ni viceversa.

### CP-ENV-002 — Falla segura sin secretos

- **Traza:** COB-ENV-01 / SRC-ENV.
- **Prioridad:** P0.
- **Precondiciones:** proceso aislado en QA sin variables de clave.
- **Pasos:** inicie la aplicación; capture el resultado y logs sanitizados.
- **Resultado esperado:** inicio se detiene de forma controlada; no usa claves de desarrollo; el mensaje orienta configuración sin revelar secretos.

## 9. Interfaz y accesibilidad

### CP-UI-001 — Recorrido crítico solo con teclado

- **Traza:** COB-UI-01 / SRC-TEST; supuesto A-03.
- **Prioridad:** P1.
- **Precondiciones:** Windows soportado; D-CAJ; Narrador disponible.
- **Pasos:** inicie sesión sin mouse; navegue hasta una operación permitida; complete campos; corrija una validación; confirme; cierre sesión.
- **Resultado esperado:** orden de foco lógico y visible; todos los controles accionables; etiquetas/nombres anunciados; error asociado al campo y comprensible; no existe trampa de teclado.

### CP-UI-002 — Tema, escala y resolución

- **Traza:** COB-UI-01 / SRC-TEST; supuestos A-01/A-03.
- **Prioridad:** P1.
- **Precondiciones:** matriz aprobada de resolución y escalas 100 %, 125 %, 150 % y 200 %.
- **Pasos:** abra login, shell y formularios críticos en cada combinación; cambie tema claro/oscuro; inspeccione acciones y mensajes.
- **Resultado esperado:** contenido esencial legible y operable; sin recortes o superposición que impidan operar; foco, contraste y estados visibles en ambos temas.

## 10. Registro de ejecución

| Caso | Estado | Defecto | Evidencia | Ejecutor | Fecha |
|---|---|---|---|---|---|
| CP-SEG-001 | No ejecutado | — | — | — | — |

Copie una fila por cada caso ejecutado. El informe final debe contabilizar resultados por prioridad y no únicamente un porcentaje global.
