# SICAFIN · Diseño objetivo del núcleo financiero

Este contrato fija el comportamiento que deben implementar las secuencias de ahorro, autorización, reverso, prevención de lavado, cierre y apertura. Se aplica a la solución objetivo de los ADR-034 a ADR-038. El modelo físico entregado y `caja-inicial.db` son la línea base que deben transformar las unidades de esquema.

- [Secuencias de ejecución](C_comportamiento/diagramas-secuencia-caja-ahorro.drawio)
- [Estados de autorización, transacción y cierre](C_comportamiento/diagramas-estados-caja-ahorro.drawio)
- [Clases y contratos del dominio](A_requisitos_y_dominio/diagrama-clases-caja-ahorro.drawio)
- [Modelo físico y extensiones objetivo](D_persistencia/modelo-bd-caja-ahorro.drawio)

## 1. Límites de ejecución

- **Escritorio.** Envía comandos a gRPC con identificador estable y consulta resultados cuando desconoce si una operación se confirmó. La sesión autenticada identifica al actor. Un reintento recupera el comprobante original. La entrega física de efectivo corresponde al cajero y se verifica con el comprobante y el arqueo.
- **Aplicación.** Lee fecha operativa, agregados, parámetros y acumulados dentro de la unidad de trabajo cuando de ellos depende una escritura. Invoca al dominio con esos datos, ordena las persistencias y clasifica los rechazos que exigen evidencia. Una consulta preliminar de pantalla puede quedar desactualizada y debe revalidarse antes de confirmar.
- **Dominio.** Calcula y valida sin SQLite, gRPC ni reloj del sistema. Prepara entidades, partidas y movimientos en memoria. Usa centavos enteros en persistencia, fechas de negocio explícitas y reglas de redondeo de cada cálculo.
- **Infraestructura.** Usa una conexión y una transacción SQLite por comando de escritura. Mantiene restricciones y disparadores de integridad, incluida la partida doble y la inmutabilidad. Las decisiones de negocio pasan al dominio mediante el traspaso controlado de U-02 y la unidad propietaria.

## 2. Escritura financiera y reversos

1. Autenticar y autorizar antes del acceso al resultado. En `BEGIN IMMEDIATE`, buscar el comando procesado antes de modificar datos. La coincidencia exige el mismo actor estable, operación e intención. Un identificador reutilizado con otro contenido se rechaza. La renovación de sesión del mismo usuario permite recuperar el resultado si mantiene acceso.
2. Cargar estado y reglas para la fecha operativa. Validar que el contexto sea ejecutable y construir los efectos en memoria.
3. Para un asiento automático, cambiar temporalmente a la sesión técnica definida en ADR-032. Insertar cabecera en BORRADOR, guardar partidas y aprobar el asiento. Verificar partida doble, valor y fecha. Restaurar la sesión previa en `finally`, incluso si falla la aprobación.
4. Insertar la transacción vigente con su comprobante y el identificador del asiento aprobado. Incluir turno para efectivo y el aprobador y la solicitud cuando corresponde. Insertar después los movimientos y las imputaciones que referencian esa transacción. Guardar el resultado del comando en la misma unidad de trabajo y confirmar una vez.
5. Emitir el resultado únicamente después del `COMMIT`. Cualquier fallo previo revierte asiento, transacción, efectos y resultado. Si se pierde la respuesta tras confirmar, repetir con el mismo identificador recupera el resultado sin crear otra operación. Un fallo al imprimir permite reimprimir el mismo comprobante.

En un reverso se valida que la original siga vigente, que sea reversible y que el supervisor sea distinto de quien la registró. La ejecución crea y aprueba el asiento espejo en el período abierto, inserta el reverso vinculado a la original, inserta las compensaciones y solo entonces marca la original como revertida. El vínculo único al original protege contra dos reversos. Si el reverso requiere doble firma por la regla de su tipo, la unidad verifica previamente la autorización y la consume con el reverso. Para efectivo se usa el turno habilitado de la operación de reverso. Un desembolso se corrige mediante su flujo de anulación.

## 3. Doble firma y efectivo

| Comando | Escritura confirmada | Controles |
|---|---|---|
| Solicitar retiro | Cuando se requiere doble firma, guarda solicitud PENDIENTE e intención financiera inmutable. Devuelve el identificador de solicitud. | El sistema valida preliminarmente turno, monto, saldo disponible, bloqueos, saldo mínimo y PLA. Libera la transacción antes de la espera. |
| Resolver solicitud | Guarda la resolución APROBADA o RECHAZADA y su evidencia. | El supervisor tiene permiso, es distinto del solicitante y solo resuelve una solicitud pendiente. El rechazo registra motivo. |
| Ejecutar retiro autorizado | Guarda asiento, transacción, débito, datos de autorización y resultado definitivo juntos. La transacción referencia una sola solicitud. | El solicitante presenta la solicitud aprobada con otro identificador de comando. El servicio valida coincidencia exacta y revalida turno, fecha, permisos, cuenta, bloqueos, disponibilidad, parámetros, formulario y PLA. |

La intención conserva versión, tipo, cuenta y componente, monto en centavos, turno, fecha operativa y solicitante. Su representación canónica permite comprobar coincidencia exacta. Un cambio de monto, destino, turno o fecha requiere otra solicitud. El consumo se demuestra por una referencia única e inmutable desde la transacción a la solicitud aprobada. Si el asiento o el movimiento falla, se revierte ese consumo con el resto. Una resolución rechazada o pendiente nunca autoriza la entrega de efectivo.

La clasificación del tipo determina si la operación afecta efectivo. El contrato objetivo admite `turno_id` nulo para operaciones sin efectivo y exige turno abierto y autorizado para las de efectivo. El cierre de turno, los arqueos y los reportes de efectivo computan exclusivamente movimientos que afectan efectivo. Un desembolso abonado en cuenta o una capitalización pueden contabilizarse en la fecha operativa sin inventar un turno.

## 4. Límites y alertas tras rechazo

La aplicación carga los acumulados y las versiones vigentes relativas a la misma fecha operativa. El dominio devuelve un resultado tipado de permiso, requisito de formulario o rechazo, con la señal aplicable. Las reglas distinguen el acumulado mensual para licitud, la ventana de efectivo y el alcance de RESU. El aviso del 90 % se registra según SCRUM-85 sin bloquear los casos que todavía cumplen sus límites. Las excepciones, incluida la capitalización del interés adeudado según DEC-75, conservan su tratamiento y trazabilidad.

Cuando el rechazo requiere una alerta, la aplicación revierte la unidad financiera antes de abrir otra. En la segunda verifica que el comando aún no tenga resultado, resuelve el oficial vigente y confirma juntos la alerta PENDIENTE y el resultado del rechazo. Si la evidencia no se puede persistir, responde con una incidencia técnica recuperable y conserva el rechazo de la operación financiera. El cliente conserva el mismo identificador al reintentar. Un rechazo funcional que anuncia una alerta solo se devuelve tras confirmarla. Si el proceso cae entre ambas unidades de trabajo, la recuperación requiere reenvío del comando sin respuesta confirmada. El procesamiento secuencial no implica atomicidad entre ambas unidades.

## 5. Cierres y fecha operativa

### Cierre diario

1. `TimeProvider` dispara un intento. El planificador toma la fecha operativa persistida y reclama una sola ejecución de cierre para ella. Bajo bloqueo de escritura verifica que la caja esté lista para cortar y marca la fecha EN_CIERRE. La fecha sigue vigente y las escrituras ordinarias sobre ella quedan bloqueadas. El servicio mantiene disponibles las consultas y los comandos autorizados de recuperación.
2. Generar o verificar el respaldo cifrado vinculado a la ejecución antes de procesar efectos. Si falla, registrar el estado y conservar la fecha. El operador puede reintentar sobre la misma ejecución.
3. Ejecutar los procesos habilitados para el corte en orden de dependencias: devengo y mora cuando correspondan, procesos de fin de mes cuando procedan, cuadres y sello de auditoría. Cada lote confirma sus efectos y su punto de reanudación juntos. La clave del efecto por fecha, proceso y entidad evita duplicaciones al recuperar un lote. Los fallos se identifican por elemento, incluso si se procesan otros elementos del lote.
4. Cuando se cumplen los procesos requeridos y el cuadre, confirmar en una escritura el cierre de la fecha, la apertura de la siguiente y la finalización de la ejecución. El siguiente día se resuelve por el calendario operativo configurado y solo avanza al finalizar ese cierre. Un fallo pendiente que compromete el cuadre bloquea el avance. Un fallo informativo permitido queda registrado en el resultado.

### Cierre mensual

El contador inicia el cierre del período, genera un respaldo cifrado previo y vuelve a verificar bajo `BEGIN IMMEDIATE` que el corte y el período sean válidos, que los auxiliares cuadren y que los asientos requeridos estén aprobados. En esa misma unidad guarda los saldos y cortes congelados, cierra el período y abre el siguiente cuando corresponde. Diciembre delega la apertura al cierre de ejercicio. La fecha operativa diaria sigue su propio flujo. Si el respaldo falla, el período permanece abierto. Si falla el cuadre o una escritura, se revierte el cierre completo.

## 6. Carga de apertura

- **Ensayo.** Valida estructura, duplicados y conciliación esperada con datos sintéticos o anonimizados. Entrega errores por fila y diferencias por cuenta o auxiliar. La operación queda en ensayo mientras la caja carezca de fuentes oficiales verificables.
- **Preparación definitiva.** La caja identifica las fuentes oficiales y fija una fecha de corte común. El contador valida el cuadre y el representante legal suscribe el acta del mismo lote. Se vinculan fecha, versión de plantilla, huella del lote, totales de control, fuentes y acta. `SISTEMAS` aporta referencia funcional.
- **Ejecución.** Verificar respaldo cifrado y correspondencia lote-acta. Una unidad de trabajo comprueba que la apertura siga disponible, valida el lote, inserta saldos y movimientos iniciales, concilia contra los totales autorizados y guarda acta, cierre de apertura y resultado. Un error de fila, diferencia o fallo de persistencia revierte el conjunto. Identificador repetido recupera el resultado. Otro comando después del cierre no vuelve a abrir.

## 7. Contratos de datos pendientes de construcción

| Artefacto objetivo | Invariante | Unidad responsable |
|---|---|---|
| `tes_transaccion` y tipo de operación | Turno según efectivo. Asiento aprobado, de mismo importe y fecha, obligatorio y único. Referencia de aprobación única e inmutable si aplica. Reverso único por original. | U-02 prepara el contrato de esquema. SCRUM-83, SCRUM-50 y flujos consumidores verifican su uso. |
| `aud_solicitud_aprobacion` y `aud_intencion_financiera` | La intención financiera se fija al solicitar. Una sola resolución. Solicitante y aprobador distintos. Una solicitud aprobada puede respaldar a lo sumo una transacción. La tabla de intención se vincula uno a uno cuando la solicitud corresponde a un hecho financiero. | SCRUM-50 y SCRUM-47 coordinan el cambio de esquema y contrato. |
| `reg_fecha_operativa` y `aud_ejecucion_proceso` | Identificador de fecha UUIDv7 y fecha de negocio única. Una sola fecha no cerrada. Estado ABIERTA, EN_CIERRE o CERRADA. Ejecución única por proceso y fecha, con punto de reanudación. | U-02 prepara persistencia de fecha. SCRUM-86 verifica transición y recuperación. |
| `aud_comando_procesado` | Identificador único, actor resoluble desde sesión y huella canónica de intención vinculada a operación. Guardar solo los datos que necesita el resultado autorizado. | U-01 define contrato y U-02 incorpora la extensión al esquema. |

Las columnas, índices, restricciones y migraciones de este contrato se implementan en las unidades responsables. El conjunto de cobertura incluye valores anteriores al cambio, copias de la línea base y rollback de escrituras a medias. El diagrama de extensiones físicas prevalece para estos cambios al leer el modelo físico de referencia de la entrega.

## 8. Verificación de implementación

| Flujo | Demostración requerida |
|---|---|
| Depósito, retiro y cobro | Un fallo inducido después del asiento o de un movimiento deja saldo, asiento, transacción y resultado sin cambios. Dos solicitudes concurrentes que compiten por el mismo disponible no producen sobregiro. |
| Doble firma | Resolver dos veces, autoaprobar, cambiar datos autorizados, cerrar el turno durante la espera, consumir la misma resolución con comandos distintos y fallar después de vincularla. Nunca se confirma un retiro no autorizado ni dos consumos. |
| Reverso | El asiento espejo compensa partidas y los movimientos remiten al reverso. Dos reintentos o dos solicitudes simultáneas dejan un solo reverso y una sola transición de la original. |
| PLA | Un rechazo conserva cero efectos financieros y una sola alerta confirmada. Un fallo al guardar la alerta devuelve incidencia recuperable. Un reintento admisible conserva la trazabilidad sin duplicarla. |
| Cierres | Respaldo fallido, caída después de lote confirmado, reintento, fallo que impide cuadre, y cierre mensual con borrador o diferencia. La fecha solo avanza una vez y el período no queda a medias. |
| Apertura | Ensayo sin persistencia, fuente no validada, plantillas desactualizadas frente al acta, diferencia de un centavo, fallo tras la primera escritura y reintento después de la confirmación. |
