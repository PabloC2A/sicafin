# SCRUM-46 · CU-D1.2 Depositar ahorro

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D1.2 Depositar ahorro · módulo D1 Ventanilla |
| Actor | Cajero (secundarios: Socio) |
| Sprint · puntos · prioridad | 5 · 8 · Highest |
| Permiso | `d1.depositar_ahorro` · Cajero=E, Oficial de cumplimiento=P, Participantes externos (sin sesión)=Socio · Estación de caja |

## Objetivo

Como cajero, quiero depositar ahorro.

**Resultado esperado:** Saldo, transacción y asiento registrados juntos; comprobante emitido.

**Precondición:** Turno abierto; socio activo con cuenta.

**Flujo principal (de la ficha):**

1. El cajero ingresa la cuenta, el componente y el monto.
2. El sistema muestra el titular y el saldo para confirmar.
3. El cajero confirma el depósito.
4. El sistema verifica el límite `PCT_AHO_SOCIO` de los depósitos por socio y el tope `UMBRAL_RESU` sobre el saldo de la cuenta y los créditos a favor del socio en la ventana vigente (`DIAS_ACUMULADO_UMBRAL`), leídos de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`), y controla el efectivo acumulado del mes contra `UMBRAL_LICITUD`.
5. El sistema registra la transacción.
6. El sistema acredita el componente y registra la transacción en el turno.
7. El sistema contabiliza en la misma unidad de trabajo.
8. El sistema emite el comprobante y el cajero lo entrega al socio.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D1 Ventanilla`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D1.2 Depositar ahorro` · comunes: SD-C1, SD-C2, SD-C3 · fragmentos: break, opt
- Máquina de estados: ES-02 (ES-02 Cuenta de ahorro), ES-06 (ES-06 Turno de caja), ES-17 (ES-17 Transacción)
- Actividad: AC-01 (AC-01 Abrir y cerrar caja), AC-05 (AC-05 Atender una alerta de lavado)
- Escenarios de arquitectura: SC-1, SC-2
- Clases: AlertaLavado, AsientoContable, CuentaAhorro, FormularioLicitud, GeneradorAsientos, MatrizContable, MotorPla, Transaccion, TurnoCaja, ValidadorLimites (páginas: Aplicación · Ventanilla | Caja y tesorería | Contabilidad y nómina | Prevención de lavado de activos | Productos y ahorro | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, CuentaAhorro.depositar, GeneradorAsientos.contabilizar, IParametrosVigentes.diasAcumuladoUmbral, IParametrosVigentes.efectivoMaximo, IParametrosVigentes.pctMaxAhorroSocio, IParametrosVigentes.topeResuInclusivo, IParametrosVigentes.umbralLicitud, IParametrosVigentes.umbralResu, MatrizContable.aplica, MotorPla.evaluarOperacion, ServicioDepositarAhorro.consultarCuenta, ServicioDepositarAhorro.depositar, Transaccion.contabilizar, TurnoCaja.registrar, ValidadorLimites.verificarDeposito, ValidadorLimites.verificarTopeResu
- Tablas físicas: `aho_cuenta_ahorro`, `aho_movimiento_ahorro`, `con_asiento_contable`, `con_matriz_contable`, `pla_alerta_lavado`, `pla_formulario_licitud`, `tes_transaccion`, `tes_turno_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D1/Ventanilla.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-45)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D1/ServicioDepositarAhorro.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/FormularioLicitud.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/MotorPla.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CajaYTesoreria/TurnoCaja.cs` · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Dominio/RegulacionYLimites/ValidadorLimites.cs` · **extiende** (la crea SCRUM-85)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/FormularioLicitudRepositorio.cs` (SQL con Dapper de `pla_formulario_licitud`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/MovimientoAhorroRepositorio.cs` (SQL con Dapper de `aho_movimiento_ahorro`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TurnoCajaRepositorio.cs` (SQL con Dapper de `tes_turno_caja`) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D1/VentanillaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Servicio/Modulos/D1/ModuloVentanilla.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-45)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/FormularioLicitudPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/MotorPlaPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TurnoCajaPruebas.cs` · **extiende** (la crea SCRUM-45)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ValidadorLimitesPruebas.cs` · **extiende** (la crea SCRUM-85)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanilla.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-45)
- `src/SICAFIN.Escritorio/Pantallas/PantallaVentanillaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-45)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D1/ServicioDepositarAhorroPruebas.cs` · **crea**

## Interfaz afectada

`PantallaVentanilla`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- JPRF Art. 316: límite `PCT_AHO_SOCIO` de los depósitos por socio leído de `reg_parametro_normativo` vigente (`v_reg_parametro_vigente` vía `IParametrosVigentes` y `SCRUM-85`, sin porcentaje fijo en código), evaluado después de la operación; con el régimen de arranque activo (`LIM5_REGIMEN_ARRANQUE`) el depósito solo se rechaza cuando la caja supera `LIM5_MIN_SOCIOS_CON_SALDO` y `LIM5_MIN_TOTAL_DEPOSITOS`; por debajo se registra y se alerta al representante legal y al órgano de control (DEC-72)
- JPRF Art. 316 num. 6 y Ley de Lavado Art. 58: el saldo de la cuenta del socio y los créditos a su favor (depósitos, transferencias recibidas, acreditaciones), por operación o acumulados en la ventana vigente (`DIAS_ACUMULADO_UMBRAL`), no llegan a `UMBRAL_RESU` (con `TOPE_RESU_INCLUSIVO`), leídos de `reg_parametro_normativo` vigente sin valores fijos en el código; los débitos no suman; la operación que lo alcanzaría se rechaza
- SEPS-2025-0174 Art. 42.2: desde `UMBRAL_LICITUD` vigente en `reg_parametro_normativo` mensual en efectivo se registra el formulario de licitud antes de finalizar (vía `SCRUM-84`)
- Cada rechazo por estos topes y cada señal de fraccionamiento genera una alerta; el oficial de cumplimiento la analiza y decide (CU-D11.2). El sistema no retiene fondos
- El primer movimiento de una cuenta INACTIVA la reactiva
- Contabilización atómica (H-08)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-46/CA-n")]`.

- **CA-1.** Dado: Turno abierto; socio activo con cuenta. Cuando se completa el flujo principal, entonces: Saldo, transacción y asiento registrados juntos; comprobante emitido.
- **CA-2.** Flujo 4a: El efectivo del mes llega al umbral de licitud: el sistema exige registrar el formulario de licitud antes de finalizar y sigue en 5.
- **CA-3.** Flujo 4b: Supera `PCT_AHO_SOCIO` de los depósitos vigente leído de `reg_parametro_normativo` (`v_reg_parametro_vigente`, vía `SCRUM-85`) y la caja está sobre los umbrales del régimen de arranque (`LIM5_MIN_SOCIOS_CON_SALDO` y `LIM5_MIN_TOTAL_DEPOSITOS`): el sistema rechaza con el motivo y termina; por debajo de esos umbrales registra el depósito y alerta al representante legal y al órgano de control.
- **CA-4.** Flujo 4c: El saldo resultante, o los créditos a favor del socio en la ventana vigente, llegan al umbral del RESU: el sistema rechaza el depósito con el motivo, genera la alerta para el oficial de cumplimiento y termina.
- **CA-5.** Flujo 6a: El depósito sale del componente disponible del mismo socio (transferencia entre componentes): el sistema debita ese componente y no recibe efectivo.
- **CA-6.** Flujo 7a: El asiento no cuadra o el período está cerrado: no se graba nada y termina.
- **CA-7.** Ejemplo (DEC-72): con la caja sobre `LIM5_MIN_SOCIOS_CON_SALDO` y `LIM5_MIN_TOTAL_DEPOSITOS`, si el depósito haría que el saldo del socio supere el porcentaje `PCT_AHO_SOCIO` vigente en `reg_parametro_normativo` del total de depósitos, el sistema rechaza y muestra el monto máximo admisible; por debajo de esos umbrales registra el depósito y alerta al representante legal y al órgano de control con el porcentaje del socio (HU008, HU021).
- **CA-8.** LIM5_MIN_TOTAL_DEPOSITOS viene en la semilla con valor 0, que significa «no fijado por el órgano directivo» (DEC-72 no le da valor por defecto). Mientras valga 0, la caja se considera por debajo de los umbrales del régimen de arranque: el depósito se registra y se alerta al representante legal y al órgano de control, como en el flujo 4b.
- **CA-9.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-10.** Sin turno ABIERTO del cajero la operación no se registra (registro R-01; la base no lo comprueba).
- **CA-11.** Un débito de ahorro (retiro o transferencia entre componentes) mayor que el saldo disponible, que es el saldo contable menos los bloqueos VIGENTES, se rechaza antes de llegar a la base (registro R-02).
- **CA-12.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-13.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-14.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-15.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-16.** Cambiar `PCT_AHO_SOCIO`, `UMBRAL_RESU`, `DIAS_ACUMULADO_UMBRAL` o `UMBRAL_LICITUD` en `reg_parametro_normativo` vigente (`v_reg_parametro_vigente`, cerrando `vigente_hasta` e insertando una nueva versión vigente) cambia inmediatamente el comportamiento de validación y alerta sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aho_movimiento_ahorro__cuenta_cancelada`: una cuenta cancelada no recibe movimientos
- `trg_aho_movimiento_ahorro__saldo_resultante`: el saldo resultante es el saldo anterior del componente mas o menos el valor; un retiro no puede dejarlo negativo
- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 24 de «Bitácora encadenada», 5 de «Inmutable», 6 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **R-01:** Turno abierto del cajero solo en las operaciones que reciben o entregan efectivo. *En el código:* Obligatorio en el servicio, solo para las operaciones o las ramas con efectivo. La base no lo comprueba: la prueba de aceptación va en la especificación.
- **R-02:** Retiro limitado al saldo disponible (saldo contable menos bloqueos). *En el código:* Obligatorio en el servicio, con prueba de aceptación.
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
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDepositarAhorro` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `VentanillaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDepositarAhorro`, y su registro en `ModuloVentanilla.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaVentanillaViewModel` implementa `IPantalla` de U-01 con el permiso `d1.depositar_ahorro`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-45, SCRUM-106, SCRUM-83, SCRUM-37, SCRUM-84, SCRUM-50, SCRUM-85
