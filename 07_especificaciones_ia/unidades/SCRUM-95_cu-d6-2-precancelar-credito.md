# SCRUM-95 · CU-D6.2 Precancelar crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D6.2 Precancelar crédito · módulo D6 Cartera y cobranza |
| Actor | Oficial de crédito (secundarios: Socio, Cajero) |
| Sprint · puntos · prioridad | 9 · 5 · High |
| Permiso | `d6.precancelar_credito` · Cajero=P, Oficial de crédito=E, Oficial de cumplimiento=P, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero precancelar crédito.

**Resultado esperado:** Capital abonado; si se cancela, garantías de ahorro liberadas.

**Precondición:** Crédito VIGENTE.

**Flujo principal (de la ficha):**

1. El oficial simula la precancelación total o parcial y si reduce plazo o cuota.
2. El sistema muestra el valor a pagar sin penalidad.
3. El oficial confirma la precancelación; si el socio paga en efectivo, el cajero lo recibe en una caja con turno abierto.
4. Cuando el pago es en efectivo, el sistema controla el efectivo acumulado del socio, para el formulario de licitud y el efectivo máximo; registra la transacción, en el turno de la caja cuando el pago es en efectivo.
5. El sistema aplica el abono a capital y recalcula la tabla.
6. Si el crédito queda cancelado, el sistema libera los bloqueos de ahorro que lo garantizaban.
7. El sistema contabiliza en la misma unidad de trabajo.
8. El sistema emite el comprobante.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D6 Cartera y cobranza`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D6.2 Precancelar crédito` · comunes: SD-C1, SD-C2 · fragmentos: break, loop, opt
- Máquina de estados: ES-03 (ES-03 Bloqueo de ahorro), ES-05 (ES-05 Crédito)
- Clases: AlertaLavado, AsientoContable, Credito, CuentaAhorro, FormularioLicitud, GeneradorAsientos, MatrizContable, MotorPla, Transaccion, TurnoCaja (páginas: Aplicación · Cartera y cobranza | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza | Prevención de lavado de activos | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, Credito.precancelar, CuentaAhorro.liberar, GeneradorAsientos.contabilizar, IParametrosVigentes.efectivoMaximo, IParametrosVigentes.umbralLicitud, MatrizContable.aplica, MotorPla.evaluarOperacion, ServicioPrecancelarCredito.precancelar, ServicioPrecancelarCredito.simularPrecancelacion, Transaccion.contabilizar, TurnoCaja.registrar
- Tablas físicas: `aho_cuenta_ahorro`, `con_asiento_contable`, `con_matriz_contable`, `cre_credito`, `pla_alerta_lavado`, `pla_formulario_licitud`, `tes_transaccion`, `tes_turno_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D6/CarteraYCobranza.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-94)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D6/ServicioPrecancelarCredito.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/FormularioLicitud.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/MotorPla.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CajaYTesoreria/TurnoCaja.cs` · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/FormularioLicitudRepositorio.cs` (SQL con Dapper de `pla_formulario_licitud`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TurnoCajaRepositorio.cs` (SQL con Dapper de `tes_turno_caja`) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D6/CarteraYCobranzaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Servicio/Modulos/D6/ModuloCarteraYCobranza.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-94)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/FormularioLicitudPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/MotorPlaPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TurnoCajaPruebas.cs` · **extiende** (la crea SCRUM-45)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCartera.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCarteraViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-94)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D6/ServicioPrecancelarCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCartera`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Precancelación sin penalidad
- Todo movimiento de efectivo se registra en una caja con turno abierto; el pago sin efectivo no exige turno
- SEPS-2025-0174 Art. 58: no se recibe ni se entrega efectivo en un pago, una liquidación o el cumplimiento de una obligación cuyo valor, individual o acumulado en la ventana vigente (`DIAS_ACUMULADO_UMBRAL`), llegue a `EFECTIVO_MAXIMO` leído de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente` vía `IParametrosVigentes` y `SCRUM-84`), sin valores fijos en el código; la operación en efectivo se rechaza
- SEPS-2025-0174 Art. 42.2: desde `UMBRAL_LICITUD` vigente en `reg_parametro_normativo` (`v_reg_parametro_vigente`) mensual en efectivo se registra el formulario de licitud antes de finalizar (vía `SCRUM-84`)
- Cada rechazo por estos topes y cada señal de fraccionamiento genera una alerta; el oficial de cumplimiento la analiza y decide (CU-D11.2). El sistema no retiene fondos
- Contabilización atómica (H-08)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-95/CA-n")]`.

- **CA-1.** Dado: Crédito VIGENTE. Cuando se completa el flujo principal, entonces: Capital abonado; si se cancela, garantías de ahorro liberadas.
- **CA-2.** Flujo 4a: El efectivo del mes llega a `UMBRAL_LICITUD` vigente leído de `reg_parametro_normativo` (`v_reg_parametro_vigente`, vía `SCRUM-84`): el sistema exige registrar el formulario de licitud antes de finalizar y sigue en 5.
- **CA-3.** Flujo 4b: El pago en efectivo, solo o sumado a los pagos en efectivo del socio en la ventana vigente (`DIAS_ACUMULADO_UMBRAL`), llega a `EFECTIVO_MAXIMO` vigente leído de `reg_parametro_normativo` (`v_reg_parametro_vigente`, vía `SCRUM-84`): el sistema rechaza el pago en efectivo con el motivo, genera la alerta para el oficial de cumplimiento y termina.
- **CA-4.** Flujo 7a: El asiento no cuadra o el período está cerrado: no se graba nada y termina.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Cuando la operación recibe o entrega efectivo, sin turno ABIERTO del cajero no se registra; sin efectivo no se exige turno (registro R-01; la base no lo comprueba).
- **CA-7.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-8.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-9.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-10.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-11.** Cambiar `EFECTIVO_MAXIMO`, `UMBRAL_LICITUD` o `DIAS_ACUMULADO_UMBRAL` en `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, cerrando `vigente_hasta` e insertando una nueva versión vigente) cambia inmediatamente el límite de pago en efectivo y la exigencia de formulario de licitud sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 24 de «Bitácora encadenada», 4 de «Inmutable», 5 de «Sin borrado».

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
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioPrecancelarCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `CarteraYCobranzaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioPrecancelarCredito`, y su registro en `ModuloCarteraYCobranza.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCarteraViewModel` implementa `IPantalla` de U-01 con el permiso `d6.precancelar_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-45, SCRUM-106, SCRUM-94, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50
