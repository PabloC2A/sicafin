# SCRUM-125 · CU-D9.3 Registrar financiamiento recibido

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D9.3 Registrar financiamiento recibido · módulo D9 Tesorería institucional |
| Actor | Contador |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 2 · Low |
| Permiso | `d9.registrar_financiamiento_recibido` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero registrar financiamiento recibido.

**Resultado esperado:** Financiamiento vigente; se reporta en OF01.

**Precondición:** Contrato firmado.

**Flujo principal (de la ficha):**

1. El contador registra el financiamiento recibido: acreedor, monto, plazo y tasa.
2. El sistema registra el financiamiento.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D9 Tesorería institucional`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D9.3 Registrar financiamiento recibido` · comunes: SD-C1 · fragmentos: break
- Máquina de estados: ES-23 (ES-23 Financiamiento recibido)
- Clases: AsientoContable, Financiamiento, GeneradorAsientos, MatrizContable, Transaccion (páginas: Aplicación · Tesorería institucional | Caja y tesorería | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, Financiamiento.pagarCapital, GeneradorAsientos.contabilizar, MatrizContable.aplica, ServicioRegistrarFinanciamientoRecibido.pagarCapital, ServicioRegistrarFinanciamientoRecibido.registrarFinanciamiento, Transaccion.contabilizar
- Tablas físicas: `con_asiento_contable`, `con_matriz_contable`, `tes_financiamiento`, `tes_transaccion`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D9/TesoreriaInstitucional.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-98)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D9/ServicioRegistrarFinanciamientoRecibido.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/CajaYTesoreria/Financiamiento.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/MatrizContable.cs` · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Dominio/CajaYTesoreria/Transaccion.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/FinanciamientoRepositorio.cs` (SQL con Dapper de `tes_financiamiento`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/MatrizContableRepositorio.cs` (SQL con Dapper de `con_matriz_contable`) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/TransaccionRepositorio.cs` (SQL con Dapper de `tes_transaccion`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D9/TesoreriaInstitucionalGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Servicio/Modulos/D9/ModuloTesoreriaInstitucional.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-98)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/FinanciamientoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/MatrizContablePruebas.cs` · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/TransaccionPruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreria.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-98)
- `src/SICAFIN.Escritorio/Pantallas/PantallaTesoreriaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-98)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D9/ServicioRegistrarFinanciamientoRecibidoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaTesoreria`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Contabilización atómica (H-08)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-125/CA-n")]`.

- **CA-1.** Dado: Contrato firmado. Cuando se completa el flujo principal, entonces: Financiamiento vigente; se reporta en OF01.
- **CA-2.** Flujo 1a: Se paga capital del financiamiento: el contador registra el pago, que se contabiliza en la misma unidad de trabajo, y termina.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Desde el monto de doble firma del tipo de transacción, la operación espera la aprobación del supervisor y no se graba sin ella (registro R-03).
- **CA-5.** La transacción y su asiento aprobado se graban en la misma unidad de trabajo; si algo falla, no queda ninguno de los dos (`v_tes_no_contabilizadas` vacía).
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_tes_transaccion__contabilizacion_atomica`: la transaccion nace con su asiento aprobado, por su valor y en su fecha contable (contabilizacion atomica)
- `trg_tes_transaccion__tipo_permitido`: operacion no permitida por la JPRF (Art. 316)
- Además, reglas genéricas: 12 de «Bitácora encadenada», 2 de «Inmutable», 3 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarFinanciamientoRecibido` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `TesoreriaInstitucionalGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarFinanciamientoRecibido`, y su registro en `ModuloTesoreriaInstitucional.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaTesoreriaViewModel` implementa `IPantalla` de U-01 con el permiso `d9.registrar_financiamiento_recibido`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-98, SCRUM-46, SCRUM-83, SCRUM-37, SCRUM-50
