# SCRUM-73 · CU-D5.6 Desembolsar crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D5.6 Desembolsar crédito · módulo D5 Originación de crédito |
| Actor | Oficial de crédito (secundarios: Socio) |
| Sprint · puntos · prioridad | 12 · 3 · High |
| Permiso | `d5.desembolsar_credito` · Oficial de crédito=E, Oficial de cumplimiento=P, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero desembolsar crédito.

**Resultado esperado:** Crédito VIGENTE con el neto en la cuenta del socio; o CANCELADO sin desembolso si el socio desiste.

**Precondición:** Crédito concedido (CU-D5.5) con sus garantías registradas (CU-D6.5).

**Flujo principal (de la ficha):**

1. El oficial confirma el desembolso a la cuenta del socio.
2. El sistema verifica que la tasa efectiva no pase la tasa máxima del segmento vigente a la fecha del desembolso y que el neto no lleve el saldo de la cuenta del socio, ni los créditos a su favor en la ventana vigente, al umbral del RESU, y registra la transacción.
3. El sistema desembolsa: registra la fecha del desembolso, la tasa máxima aplicada y el neto, y lo acredita en el componente disponible.
4. El sistema contabiliza en la misma unidad de trabajo.
5. El sistema emite el comprobante.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D5 Originación de crédito`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D5.6 Desembolsar crédito` · comunes: SD-C1, SD-C3 · fragmentos: break, loop
- Máquina de estados: ES-05 (ES-05 Crédito)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: AlertaLavado, AsientoContable, Credito, CuentaAhorro, GeneradorAsientos, MatrizContable, SegmentoCredito, Transaccion, ValidadorLimites (páginas: Aplicación · Originación de crédito | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza | Originación de crédito | Prevención de lavado de activos | Productos y ahorro | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, Credito.anular, Credito.desembolsar, CuentaAhorro.depositar, CuentaAhorro.liberar, GeneradorAsientos.contabilizar, IParametrosVigentes.diasAcumuladoUmbral, IParametrosVigentes.pctMaxAhorroSocio, IParametrosVigentes.pctMaxCreditoSocio, IParametrosVigentes.topeActivos, IParametrosVigentes.topeResuInclusivo, IParametrosVigentes.umbralResu, MatrizContable.aplica, SegmentoCredito.tasaMaximaVigente, ServicioDesembolsarCredito.anularCredito, ServicioDesembolsarCredito.desembolsar, Transaccion.contabilizar, ValidadorLimites.verificarActivoFijo, ValidadorLimites.verificarCredito, ValidadorLimites.verificarDeposito, ValidadorLimites.verificarTopeActivos, ValidadorLimites.verificarTopeResu
- Tablas físicas: `aho_bloqueo_ahorro`, `aho_cuenta_ahorro`, `aho_movimiento_ahorro`, `con_asiento_contable`, `con_asiento_detalle`, `con_matriz_contable`, `cre_credito`, `cre_desembolso`, `cre_segmento_credito`, `cre_tasa_maxima`, `pla_alerta_lavado`, `tes_cuenta_institucional`, `tes_movimiento_bancario`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D5/OriginacionDeCredito.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-68)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D5/ServicioDesembolsarCredito.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/AlertaLavado.cs` · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/OriginacionDeCredito/SegmentoCredito.cs` · **extiende** (la crea SCRUM-63)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/RegulacionYLimites/ValidadorLimites.cs` · **extiende** (la crea SCRUM-85)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/AlertaLavadoRepositorio.cs` (SQL con Dapper de `pla_alerta_lavado`) · **extiende** (la crea SCRUM-84)
- `src/SICAFIN.Dominio/CajaYTesoreria/CuentaInstitucional.cs` (orden de pago no en efectivo en cuenta institucional ante alerta RESU, Flujo 2a / CA-4) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable` e incluye `con_asiento_detalle`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito` e incluye detalle `cre_desembolso` como parte del agregado) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro` e incluye `aho_bloqueo_ahorro` para liberación de garantías) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/MovimientoAhorroRepositorio.cs` (SQL con Dapper de `aho_movimiento_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/CuentaInstitucionalRepositorio.cs` (SQL con Dapper de `tes_cuenta_institucional` e incluye detalle `tes_movimiento_bancario` como parte del agregado) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SegmentoCreditoRepositorio.cs` (SQL con Dapper de `cre_segmento_credito` y consulta de tope vigente en `cre_tasa_maxima`) · **extiende** (la crea SCRUM-63)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D5/OriginacionDeCreditoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Servicio/Modulos/D5/ModuloOriginacionDeCredito.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-68)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/AlertaLavadoPruebas.cs` · **extiende** (la crea SCRUM-84)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SegmentoCreditoPruebas.cs` · **extiende** (la crea SCRUM-63)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ValidadorLimitesPruebas.cs` · **extiende** (la crea SCRUM-85)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCredito.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCreditoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-68)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D5/ServicioDesembolsarCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCredito`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- JPRF Art. 316 num. 6 y Ley de Lavado Art. 58: el saldo de la cuenta del socio y los créditos a su favor (depósitos, transferencias recibidas, acreditaciones), por operación o acumulados en la ventana vigente (`DIAS_ACUMULADO_UMBRAL`), no llegan a `UMBRAL_RESU` (todos leídos de `reg_parametro_normativo` vigente en `v_reg_parametro_vigente`, vía `SCRUM-85`, sin topes fijos en código); los débitos no suman; la operación que lo alcanzaría se rechaza
- Cada rechazo por estos topes y cada señal de fraccionamiento genera una alerta; el oficial de cumplimiento la analiza y decide (CU-D11.2). El sistema no retiene fondos
- Tasa máxima del segmento vigente en el mes del desembolso total o del primer desembolso parcial (Libro I, Título I, Cap. XI, Arts. 9 y 12); el crédito guarda la fecha del desembolso y la tasa máxima aplicada
- Si el neto llevaría la cuenta a `UMBRAL_RESU`, se desembolsa por orden de pago no en efectivo; si llega a `EFECTIVO_MAXIMO` leído de `reg_parametro_normativo` vigente nunca se entrega en efectivo (DEC-76; SEPS-2025-0174 Art. 58)
- El desembolso se acredita en la cuenta del socio y no exige turno de caja; si el socio retira el efectivo, el retiro (CU-D1.3) se hace en una caja con turno abierto
- Contabilización atómica (H-08)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-73/CA-n")]`.

- **CA-1.** Dado: Crédito concedido (CU-D5.5) con sus garantías registradas (CU-D6.5). Cuando se completa el flujo principal, entonces: Crédito VIGENTE con el neto en la cuenta del socio; o CANCELADO sin desembolso si el socio desiste.
- **CA-2.** Flujo 4a: El asiento no cuadra o el período está cerrado: no se graba nada y termina.
- **CA-3.** Flujo 1a: El socio ya no desea el desembolso: el oficial anula el crédito concedido, el sistema libera el ahorro bloqueado del garante y termina.
- **CA-4.** Flujo 2a: El neto llevaría el saldo, o los créditos a favor del socio en la ventana vigente, al umbral del RESU: el sistema no lo acredita a la cuenta de ahorro; el desembolso se hace por orden de pago no en efectivo (transferencia desde la cuenta de la caja a una cuenta del socio en otra entidad, o cheque de esa entidad), registrada con su evidencia, y el sistema genera la alerta para el oficial de cumplimiento y termina.
- **CA-5.** Flujo 2b: La tasa efectiva del crédito pasa la tasa máxima del segmento vigente a la fecha del desembolso: el sistema no desembolsa, informa el motivo y termina.
- **CA-6.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-7.** Cuando la operación recibe o entrega efectivo, sin turno ABIERTO del cajero no se registra; sin efectivo no se exige turno (registro R-01; la base no lo comprueba).
- **CA-8.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-9.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-10.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-11.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).
- **CA-12.** Cambiar `UMBRAL_RESU` o `EFECTIVO_MAXIMO` en `reg_parametro_normativo` vigente cambia el límite que desvía o bloquea el desembolso sin tocar el código fuente.

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aho_movimiento_ahorro__cuenta_cancelada`: una cuenta cancelada no recibe movimientos
- `trg_aho_movimiento_ahorro__saldo_resultante`: el saldo resultante es el saldo anterior del componente mas o menos el valor; un retiro no puede dejarlo negativo
- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_cre_credito__tasa_maxima_alta`: al desembolsar, la tasa maxima aplicada es la del segmento vigente a esa fecha y la tasa efectiva no la supera (Libro I Cap. XI Arts. 9 y 12)
- `trg_cre_credito__tasa_maxima_desembolso`: al desembolsar, la tasa maxima aplicada es la del segmento vigente a esa fecha y la tasa efectiva no la supera (Libro I Cap. XI Arts. 9 y 12)
- `trg_pla_alerta_lavado__oficial_vigente`: la alerta se asigna al oficial de cumplimiento vigente, no a uno separado
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 24 de «Bitácora encadenada», 3 de «Inmutable», 5 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.
- **R-01:** Turno abierto del cajero solo en las operaciones que reciben o entregan efectivo. *En el código:* Obligatorio en el servicio, solo para las operaciones o las ramas con efectivo. La base no lo comprueba: la prueba de aceptación va en la especificación.
- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **N-09:** El sistema no retiene fondos ante una operación inusual. *En el código:* Obligatorio: ninguna unidad retiene fondos por decisión propia ni crea bloqueos de tipo RETENCION_PLA; la única excepción es SCRUM-144, que lo registra al aplicar una orden de inmovilización de la UAFE (Ley de Lavado Art. 17.3). Rechazar una operación por un tope (N-10) no es retener: no se registra nada y el socio conserva su dinero.
- **N-10:** Umbral de USD 10.000: tope del saldo de la cuenta del socio y de los créditos a su favor en 30 días, efectivo máximo en pagos y obligaciones, y formulario de licitud. *En el código:* Obligatorio en el servicio (única excepción: la capitalización de intereses se registra con alerta, DEC-75; el desembolso que llevaría al tope va por orden de pago no en efectivo, DEC-76), con los parámetros UMBRAL_RESU, EFECTIVO_MAXIMO, UMBRAL_LICITUD, DIAS_ACUMULADO_UMBRAL y TOPE_RESU_INCLUSIVO: rechazar la operación que alcanza un tope, generar la alerta para el oficial de cumplimiento y exigir el formulario de licitud; ningún tope en el código.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioDesembolsarCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OriginacionDeCreditoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioDesembolsarCredito`, y su registro en `ModuloOriginacionDeCredito.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCreditoViewModel` implementa `IPantalla` de U-01 con el permiso `d5.desembolsar_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-71, SCRUM-72, SCRUM-106, SCRUM-68, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-63, SCRUM-50, SCRUM-85, SCRUM-98
