# SCRUM-75 · CU-D15.3 Generar mora y debitar cuotas vencidas

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D15.3 Generar mora y debitar cuotas vencidas · módulo D15 Procesos programados |
| Actor | Reloj del sistema |
| Sprint · puntos · prioridad | 9 · 5 · High |
| Permiso | `d15.generar_mora_y_debitar_cuotas_vencidas` · Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero generar mora y debitar cuotas vencidas.

**Resultado esperado:** Interés de mora generado; cuotas debitadas cuando hay autorización.

**Precondición:** Fin del día.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del día.
2. Para cada crédito con cuotas vencidas, el sistema genera el interés de mora sobre el capital vencido, desde la fecha de no pago, con la tasa vigente de la operación más el recargo del tramo de días de retraso.
3. Si el socio autorizó el débito, el sistema debita su disponible y aplica el pago.
4. El sistema contabiliza cada débito en la misma unidad de trabajo.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.3 Generar mora y debitar cuotas vencidas` · comunes: SD-C1 · fragmentos: loop, opt
- Máquina de estados: ES-21 (ES-21 Cuota de crédito)
- Escenarios de arquitectura: SC-4
- Clases: AsientoContable, Credito, CuentaAhorro, GeneradorAsientos, MatrizContable, Transaccion (páginas: Aplicación · Procesos programados | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, Credito.aplicarPago, Credito.generarCargos, CuentaAhorro.retirar, GeneradorAsientos.contabilizar, MatrizContable.aplica, ServicioGenerarMoraYDebitarCuotasVencidas.procesarVencidas, Transaccion.contabilizar
- Tablas físicas: `aho_cuenta_ahorro`, `aho_movimiento_ahorro`, `con_asiento_contable`, `con_matriz_contable`, `cre_credito`, `cre_pago_credito`, `tes_transaccion`, `cre_cuota_credito`, `cre_cargo_credito`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-61)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioGenerarMoraYDebitarCuotasVencidas.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-61)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesos.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioGenerarMoraYDebitarCuotasVencidasPruebas.cs` · **crea**

## Interfaz afectada

`PlanificadorProcesos`, en Equipo principal · SICAFIN.Servicio (planificador). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Interés de mora solo sobre el capital vencido y desde la fecha de no pago, sin anatocismo (Libro I, Título I, Cap. XI, Art. 37; COMYF Art. 130); sin multa por mora
- Recargo por tramo de días de retraso: RECARGO_MORA_1_15 (5 %), RECARGO_MORA_16_30 (7 %), RECARGO_MORA_31_60 (9 %) y RECARGO_MORA_MAS_60 (10 %), como máximo sobre la tasa vigente de la operación
- Débito solo con autorización y sobre el disponible

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-75/CA-n")]`.

- **CA-1.** Dado: Fin del día. Cuando se completa el flujo principal, entonces: Interés de mora generado; cuotas debitadas cuando hay autorización.
- **CA-2.** Tasa de mora = tasa nominal anual vigente de la operación × (1 + recargo del tramo), con el tramo según los días transcurridos desde el vencimiento de la cuota: 1–15 días, RECARGO_MORA_1_15; 16–30, RECARGO_MORA_16_30; 31–60, RECARGO_MORA_31_60; más de 60, RECARGO_MORA_MAS_60 (Libro I, Título I, Cap. XI, Art. 37: «recargo de hasta 0,1 veces la tasa»; DEC-50). Es un recargo multiplicativo, no la suma de puntos.
- **CA-3.** Interés de mora acumulado de una cuota = capital vencido de la cuota × tasa de mora × días de retraso ÷ BASE_DIAS_ANIO (360), solo sobre el capital vencido, nunca sobre intereses ni sobre el saldo total. Cada día se recalcula el acumulado con el tramo vigente, se redondea al centavo (mitad hacia arriba) y se registra la diferencia con lo ya registrado, en el cargo MORA de la cuota (`cre_cargo_credito`). Ejemplo: USD 466,80 vencidos, tasa del 16 % anual, 35 días (tramo 31–60, 9 %) → 466,80 × 16 % × 1,09 × 35 ÷ 360 = USD 7,91.
- **CA-4.** Correr el proceso dos veces el mismo día no duplica el interés de mora: el acumulado del día ya registrado no cambia.
- **CA-5.** Escribe en `cre_cuota_credito` (estado VENCIDA), `cre_cargo_credito` (cargo MORA con la base de capital vencido) y, cuando hay débito, `tes_transaccion`, `aho_movimiento_ahorro`, `cre_pago_credito` y `con_asiento_contable`.
- **CA-6.** Con una cuota vencida, el capital por vencer del mismo crédito pasa a NO_DEVENGA y deja de devengar interés; siempre se cumple saldo total = por vencer + no devenga + vencido (SAC2020 1.5 n.º 21).
- **CA-7.** El débito automático paga solo lo vencido (interés de mora, interés corriente y capital vencidos) y solo si el disponible del socio lo cubre (SAC2020 2.1 n.º 24).
- **CA-8.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-9.** Un débito de ahorro (retiro o transferencia entre componentes) mayor que el saldo disponible, que es el saldo contable menos los bloqueos VIGENTES, se rechaza antes de llegar a la base (registro R-02).
- **CA-10.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-11.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-12.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aho_movimiento_ahorro__cuenta_cancelada`: una cuenta cancelada no recibe movimientos
- `trg_aho_movimiento_ahorro__saldo_resultante`: el saldo resultante es el saldo anterior del componente mas o menos el valor; un retiro no puede dejarlo negativo
- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- `trg_cre_cargo_credito__sin_anatocismo`: la mora se liquida solo sobre el capital vencido de la cuota, nunca sobre intereses (Libro I Cap. XI Art. 37; COMYF Art. 130)
- Además, reglas genéricas: 27 de «Bitácora encadenada», 5 de «Inmutable», 6 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-02:** Retiro limitado al saldo disponible (saldo contable menos bloqueos). *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGenerarMoraYDebitarCuotasVencidas` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGenerarMoraYDebitarCuotasVencidas`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PlanificadorProcesosViewModel` implementa `IPantalla` de U-01 con el permiso `d15.generar_mora_y_debitar_cuotas_vencidas`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-61, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37, SCRUM-50
