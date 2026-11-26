# SCRUM-74 · CU-D1.4 Cobrar cuota de crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D1.4 Cobrar cuota de crédito · módulo D1 Ventanilla |
| Actor | Cajero (secundarios: Socio) |
| Sprint · puntos · prioridad | 8 · 5 · High |
| Permiso | `d1.cobrar_cuota_de_credito` · Cajero=E, Oficial de cumplimiento=P, Participantes externos (sin sesión)=Socio · Estación de caja |

## Objetivo

Como cajero, quiero cobrar cuota de crédito.

**Resultado esperado:** Pago imputado, transacción y asiento registrados juntos.

**Precondición:** Turno abierto; crédito vigente.

**Flujo principal (de la ficha):**

1. El cajero ingresa el número de operación.
2. El sistema genera el interés de mora a la fecha sobre el capital vencido, con el recargo del tramo de días de retraso, y muestra el valor a pagar.
3. El cajero recibe el pago y lo confirma.
4. El sistema controla el efectivo acumulado del socio, para el formulario de licitud y el efectivo máximo, y registra la transacción.
5. El sistema aplica el pago en el orden de imputación configurado para el producto: por defecto, interés de mora, interés corriente y capital.
6. El sistema registra la transacción en el turno y contabiliza.
7. El sistema emite el comprobante con el detalle imputado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D1 Ventanilla`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D1.4 Cobrar cuota de crédito` · comunes: SD-C1, SD-C2 · fragmentos: break
- Máquina de estados: ES-05 (ES-05 Crédito), ES-21 (ES-21 Cuota de crédito)
- Actividad: AC-01 (AC-01 Abrir y cerrar caja), AC-05 (AC-05 Atender una alerta de lavado)
- Clases: AlertaLavado, AsientoContable, CanalPago, Credito, FormularioLicitud, GeneradorAsientos, MatrizContable, MotorPla, Transaccion, TurnoCaja (páginas: Aplicación · Ventanilla | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza | Prevención de lavado de activos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, CanalPago.imputar, Credito.aplicarPago, Credito.generarCargos, GeneradorAsientos.contabilizar, IParametrosVigentes.efectivoMaximo, IParametrosVigentes.umbralLicitud, MatrizContable.aplica, MotorPla.evaluarOperacion, ServicioCobrarCuotaDeCredito.cobrarCuota, ServicioCobrarCuotaDeCredito.consultarCredito, Transaccion.contabilizar, TurnoCaja.registrar
- Tablas físicas: `con_asiento_contable`, `con_matriz_contable`, `cre_canal_pago`, `cre_credito`, `cre_pago_credito`, `cre_pago_detalle`, `pla_alerta_lavado`, `pla_formulario_licitud`, `tes_transaccion`, `tes_turno_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D1/Ventanilla.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-45)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D1/ServicioCobrarCuotaDeCredito.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CreditoYCobranza/CanalPago.cs` · **extiende** (la crea SCRUM-65)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/FormularioLicitud.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/MotorPla.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CajaYTesoreria/TurnoCaja.cs` · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CanalPagoRepositorio.cs` (SQL con Dapper de `cre_canal_pago`) · **extiende** (la crea SCRUM-65)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/FormularioLicitudRepositorio.cs` (SQL con Dapper de `pla_formulario_licitud`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TurnoCajaRepositorio.cs` (SQL con Dapper de `tes_turno_caja`) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D1/VentanillaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D1/ModuloVentanilla.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-45)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CanalPagoPruebas.cs` · **extiende** (la crea SCRUM-65)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/FormularioLicitudPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/MotorPlaPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TurnoCajaPruebas.cs` · **extiende** (la crea SCRUM-45)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanilla.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanillaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-45)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D1/ServicioCobrarCuotaDeCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaVentanilla`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Orden de imputación configurado por producto de crédito; por defecto: interés de mora, interés corriente y capital (Código Civil Art. 1611, supletorio). Sin multa por mora, comisiones ni cargos por crédito (Libro I Arts. 296 y 300, por integración)
- SEPS-2025-0174 Art. 58: no se recibe ni se entrega efectivo en un pago, una liquidación o el cumplimiento de una obligación cuyo valor, individual o acumulado en `DIAS_ACUMULADO_UMBRAL`, llegue a `EFECTIVO_MAXIMO` (leídos de `reg_parametro_normativo` vigente en `v_reg_parametro_vigente`, vía `SCRUM-84`, sin tope fijo en código); la operación en efectivo se rechaza
- SEPS-2025-0174 Art. 42.2: desde `UMBRAL_LICITUD` mensual en efectivo leído de `reg_parametro_normativo` vigente se registra el formulario de licitud antes de finalizar
- Cada rechazo por estos topes y cada señal de fraccionamiento genera una alerta; el oficial de cumplimiento la analiza y decide (CU-D11.2). El sistema no retiene fondos
- Contabilización atómica (H-08)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-74/CA-n")]`.

- **CA-1.** Dado: Turno abierto; crédito vigente. Cuando se completa el flujo principal, entonces: Pago imputado, transacción y asiento registrados juntos.
- **CA-2.** Flujo 4a: El efectivo del mes llega al umbral de licitud: el sistema exige registrar el formulario de licitud antes de finalizar y sigue en 5.
- **CA-3.** Flujo 4b: El pago en efectivo, solo o sumado a los pagos en efectivo del socio en la ventana vigente, llega al efectivo máximo: el sistema rechaza el cobro en efectivo con el motivo, genera la alerta para el oficial de cumplimiento y termina.
- **CA-4.** Flujo 6a: El asiento no cuadra o el período está cerrado: no se graba nada y termina.
- **CA-5.** La prelación de imputación por defecto es: interés de mora → interés corriente → capital, configurable por producto; no hay multa ni cargos por crédito. El comprobante muestra el desglose (RF-15, HU014).
- **CA-6.** El capital es siempre el residuo de la prelación de imputación. Ejemplo: mora USD 5, interés USD 150 y un pago de USD 500 → USD 345 van a capital y la cuota queda pagada en parte (SAC2020 2.1 n.º 22).
- **CA-7.** Cada componente se imputa una sola vez y la suma del detalle del pago es igual al valor recibido; esto evita el error de SAC2020, donde una variable compartida pisaba un componente con la notificación.
- **CA-8.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-9.** Sin turno ABIERTO del cajero la operación no se registra (registro R-01; la base no lo comprueba).
- **CA-10.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-11.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-12.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-13.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-14.** Cambiar `EFECTIVO_MAXIMO` o `UMBRAL_LICITUD` en `reg_parametro_normativo` vigente cambia el umbral de rechazo o exigencia de licitud del cobro en efectivo sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 30 de «Bitácora encadenada», 6 de «Inmutable», 8 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **R-01:** Turno abierto del cajero solo en las operaciones que reciben o entregan efectivo. *En el código:* Obligatorio en el servicio, solo para las operaciones o las ramas con efectivo. La base no lo comprueba: la prueba de aceptación va en la especificación.
- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-04:** Un turno abierto por caja y por cajero. *En el código:* Obligatorio; la base también lo comprueba.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.
- **N-10:** Umbral de USD 10.000: tope del saldo de la cuenta del socio y de los créditos a su favor en 30 días, efectivo máximo en pagos y obligaciones, y formulario de licitud. *En el código:* Obligatorio en el servicio (única excepción: la capitalización de intereses se registra con alerta, DEC-75; el desembolso que llevaría al tope va por orden de pago no en efectivo, DEC-76), con los parámetros UMBRAL_RESU, EFECTIVO_MAXIMO, UMBRAL_LICITUD, DIAS_ACUMULADO_UMBRAL y TOPE_RESU_INCLUSIVO: rechazar la operación que alcanza un tope, generar la alerta para el oficial de cumplimiento y exigir el formulario de licitud; ningún tope en el código.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCobrarCuotaDeCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `VentanillaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCobrarCuotaDeCredito`, y su registro en `ModuloVentanilla.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaVentanillaViewModel` implementa `IPantalla` de U-01 con el permiso `d1.cobrar_cuota_de_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-45, SCRUM-106, SCRUM-46, SCRUM-65, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50
