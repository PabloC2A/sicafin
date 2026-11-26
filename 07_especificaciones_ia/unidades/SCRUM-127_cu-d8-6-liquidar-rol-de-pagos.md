# SCRUM-127 · CU-D8.6 Liquidar rol de pagos

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D8.6 Liquidar rol de pagos · módulo D8 Contabilidad y cierre |
| Actor | Contador |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 8 · Low |
| Permiso | `d8.liquidar_rol_de_pagos` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero liquidar rol de pagos.

**Resultado esperado:** Rol PAGADO con su asiento.

**Precondición:** Empleados y conceptos de nómina vigentes.

**Flujo principal (de la ficha):**

1. El contador genera el rol del mes.
2. El sistema crea el rol y liquida a cada empleado con sus conceptos de ingreso, descuento y aporte.
3. El sistema muestra el rol con el neto de cada empleado.
4. Un usuario distinto del que lo elaboró aprueba el rol.
5. El sistema registra la aprobación del rol y la transacción del pago, y lo contabiliza.
6. El sistema marca el rol como contabilizado y pagado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.6 Liquidar rol de pagos` · comunes: SD-C1 · fragmentos: loop
- Máquina de estados: ES-12 (ES-12 Rol de pagos)
- Clases: AsientoContable, ConceptoNomina, GeneradorAsientos, MatrizContable, RolPagos, Transaccion (páginas: Aplicación · Contabilidad y cierre | Caja y tesorería | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, ConceptoNomina.calcular, GeneradorAsientos.contabilizar, MatrizContable.aplica, RolPagos.aprobar, RolPagos.contabilizar, RolPagos.liquidar, RolPagos.netoAPagar, RolPagos.pagar, ServicioLiquidarRolDePagos.aprobarRol, ServicioLiquidarRolDePagos.liquidarRol, Transaccion.contabilizar
- Tablas físicas: `con_asiento_contable`, `con_concepto_nomina`, `con_matriz_contable`, `con_rol_pagos`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioLiquidarRolDePagos.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/ConceptoNomina.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/ContabilidadYNomina/RolPagos.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/ConceptoNominaRepositorio.cs` (SQL con Dapper de `con_concepto_nomina`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/RolPagosRepositorio.cs` (SQL con Dapper de `con_rol_pagos`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/ConceptoNominaPruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/RolPagosPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioLiquidarRolDePagosPruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Código del Trabajo e IESS: conceptos de nómina
- El que aprueba no es el que elabora
- Un rol en borrador se corrige antes de aprobarlo; uno aprobado se corrige con el reverso de su asiento (CU-D8.2)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-127/CA-n")]`.

- **CA-1.** Dado: Empleados y conceptos de nómina vigentes. Cuando se completa el flujo principal, entonces: Rol PAGADO con su asiento.
- **CA-2.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-3.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-4.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_con_rol_pagos__aprobado_congelado`: un rol aprobado no cambia de aprobador
- `trg_con_rol_pagos__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 15 de «Bitácora encadenada», 1 de «Cierre de vigencia», 3 de «Inmutable», 5 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Restricciones técnicas y normativas

- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioLiquidarRolDePagos` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioLiquidarRolDePagos`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.liquidar_rol_de_pagos`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-37, SCRUM-46, SCRUM-83, SCRUM-50
