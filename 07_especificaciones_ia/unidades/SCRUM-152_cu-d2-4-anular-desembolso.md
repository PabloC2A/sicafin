# SCRUM-152 · CU-D2.4 Anular desembolso

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D2.4 Anular desembolso · módulo D2 Supervisión de caja |
| Actor | Supervisor (secundarios: Oficial de crédito) |
| Sprint · puntos · prioridad | 13 · 3 · Medium |
| Permiso | `d2.anular_desembolso` · Supervisor=E, Oficial de crédito=P · Estación de caja |

## Objetivo

Como supervisor, quiero anular desembolso.

**Resultado esperado:** Crédito CANCELADO por la anulación del desembolso; el neto sale de la cuenta del socio y la operación original se conserva.

**Precondición:** Crédito VIGENTE desembolsado, sin pagos registrados.

**Flujo principal (de la ficha):**

1. El supervisor busca el desembolso e indica el motivo de la anulación.
2. El sistema verifica que el crédito no tenga pagos registrados y que el neto siga disponible en la cuenta del socio.
3. El sistema crea la transacción de anulación.
4. El sistema debita el neto de la cuenta del socio y deja el crédito cancelado por la anulación.
5. El sistema libera las garantías de ahorro.
6. El sistema contabiliza en la misma unidad de trabajo.
7. El sistema emite el comprobante de la anulación.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D2 Supervisión de caja`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D2.4 Anular desembolso` · comunes: SD-C1 · fragmentos: break, loop
- Máquina de estados: ES-05 (ES-05 Crédito)
- Clases: AsientoContable, Credito, CuentaAhorro, GeneradorAsientos, MatrizContable, Transaccion (páginas: Aplicación · Supervisión de caja | Caja y tesorería | Contabilidad y nómina | Crédito y cobranza | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, Credito.anularDesembolso, CuentaAhorro.liberar, CuentaAhorro.retirar, GeneradorAsientos.contabilizar, MatrizContable.aplica, ServicioAnularDesembolso.anularDesembolso, Transaccion.contabilizar
- Tablas físicas: `aho_cuenta_ahorro`, `aho_movimiento_ahorro`, `con_asiento_contable`, `con_matriz_contable`, `cre_credito`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D2/SupervisionDeCaja.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-50)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D2/ServicioAnularDesembolso.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CreditoYCobranza/Credito.cs` · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Dominio/ProductosYAhorro/CuentaAhorro.cs` · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CreditoYCobranza/CreditoRepositorio.cs` (SQL con Dapper de `cre_credito`) · **extiende** (la crea SCRUM-51)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_cuenta_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/MovimientoAhorroRepositorio.cs` (SQL con Dapper de `aho_movimiento_ahorro`) · **extiende** (la crea SCRUM-46)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D2/SupervisionDeCajaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-50)
- `src/SICAFIN.Servicio/Modulos/D2/ModuloSupervisionDeCaja.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-50)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CreditoYCobranza/CreditoPruebas.cs` · **extiende** (la crea SCRUM-51)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CuentaAhorroPruebas.cs` · **extiende** (la crea SCRUM-46)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervision.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-50)
- `src/SICAFIN.Escritorio/Pantallas/PantallaSupervisionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-50)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D2/ServicioAnularDesembolsoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSupervision`, en Estación de caja. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Nada se anula ni se borra: la anulación es una operación nueva que compensa a la original
- Contabilización atómica (H-08)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-152/CA-n")]`.

- **CA-1.** Dado: Crédito VIGENTE desembolsado, sin pagos registrados. Cuando se completa el flujo principal, entonces: Crédito CANCELADO por la anulación del desembolso; el neto sale de la cuenta del socio y la operación original se conserva.
- **CA-2.** Flujo 2a: El crédito tiene pagos o el neto ya no está disponible: el sistema rechaza y termina.
- **CA-3.** Flujo 6a: El asiento no cuadra o el período está cerrado: no se graba nada y termina.
- **CA-4.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-5.** Un débito de ahorro (retiro o transferencia entre componentes) mayor que el saldo disponible, que es el saldo contable menos los bloqueos VIGENTES, se rechaza antes de llegar a la base (registro R-02).
- **CA-6.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-7.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-8.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-9.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_aho_movimiento_ahorro__cuenta_cancelada`: una cuenta cancelada no recibe movimientos
- `trg_aho_movimiento_ahorro__reverso`: el reverso compensa un movimiento original de la misma cuenta, componente y valor, con naturaleza contraria y dentro del reverso de su transaccion
- `trg_aho_movimiento_ahorro__saldo_resultante`: el saldo resultante es el saldo anterior del componente mas o menos el valor; un retiro no puede dejarlo negativo
- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_con_asiento_contable__reverso_de_aprobado`: solo se revierte un asiento aprobado
- `trg_con_asiento_contable__reverso_espejo`: el reverso debe tener las mismas cuentas y valores del original en sentido contrario
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__reverso`: el reverso debe ser de una transaccion vigente, del mismo tipo y valor, y su asiento debe invertir el original
- `trg_tes_transaccion__revertida`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 18 de «Bitácora encadenada», 3 de «Inmutable», 4 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-02:** Retiro limitado al saldo disponible (saldo contable menos bloqueos). *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAnularDesembolso` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SupervisionDeCajaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAnularDesembolso`, y su registro en `ModuloSupervisionDeCaja.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSupervisionViewModel` implementa `IPantalla` de U-01 con el permiso `d2.anular_desembolso`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-50, SCRUM-46, SCRUM-51, SCRUM-83, SCRUM-37
