# SCRUM-57 · CU-D8.4 Cerrar período contable

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D8.4 Cerrar período contable · módulo D8 Contabilidad y cierre |
| Actor | Contador |
| Sprint · puntos · prioridad | 8 · 5 · High |
| Permiso | `d8.cerrar_periodo_contable` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero cerrar período contable.

**Resultado esperado:** Período CERRADO con sus saldos y cortes congelados; el período siguiente, abierto (en diciembre lo abre el ejercicio nuevo, CU-D8.5).

**Precondición:** Fin de mes.

**Flujo principal (de la ficha):**

1. El contador pide cerrar el mes.
2. El sistema cuadra los auxiliares del corte (CU-D8.3).
3. El sistema congela el saldo de cada cuenta contable y la foto de cada cuenta de ahorro.
4. El sistema cierra el período; ningún asiento entra después.
5. Si no es diciembre, el sistema abre el período del mes siguiente.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.4 Cerrar período contable` · fragmentos: alt
- Máquina de estados: ES-08 (ES-08 Período contable)
- Actividad: AC-03 (AC-03 Cerrar el mes)
- Escenarios de arquitectura: SC-6
- Clases: CorteCuentaAhorro, Ejercicio, GeneradorAsientos, PeriodoContable, SaldoContable (páginas: Aplicación · Contabilidad y cierre | Contabilidad y nómina | Productos y ahorro)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Ejercicio.abrirPeriodo, GeneradorAsientos.verificarIntegridad, IConsultasContables.saldosAlCorte, PeriodoContable.cerrar, ServicioCerrarPeriodoContable.cerrarPeriodo, ServicioCuadrarAuxiliaresConLaContabilidad.cuadrarAuxiliares
- Tablas físicas: `aho_corte_cuenta_ahorro`, `con_ejercicio`, `con_periodo_contable`, `con_saldo_contable` (y lectura de verificación vía `SD-D8.3` / `ConsultaSql`)

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioCerrarPeriodoContable.cs` · **crea**
- `src/SICAFIN.Dominio/ProductosYAhorro/CorteCuentaAhorro.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/Ejercicio.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/GeneradorAsientos.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Dominio/ContabilidadYNomina/PeriodoContable.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/SaldoContable.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ConsultasContables.cs` (implementación de IConsultasContables, si aún no existe) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ProductosYAhorro/CorteCuentaAhorroRepositorio.cs` (SQL con Dapper de `aho_corte_cuenta_ahorro`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/EjercicioRepositorio.cs` (SQL con Dapper de `con_ejercicio`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/PeriodoContableRepositorio.cs` (SQL con Dapper de `con_periodo_contable`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/SaldoContableRepositorio.cs` (SQL con Dapper de `con_saldo_contable`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ProductosYAhorro/CorteCuentaAhorroPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/EjercicioPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/GeneradorAsientosPruebas.cs` · **extiende** (la crea SCRUM-83)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/PeriodoContablePruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/SaldoContablePruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioCerrarPeriodoContablePruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Un período cerrado no se reabre

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-57/CA-n")]`.

- **CA-1.** Dado: Fin de mes. Cuando se completa el flujo principal, entonces: Período CERRADO con sus saldos y cortes congelados; el período siguiente, abierto (en diciembre lo abre el ejercicio nuevo, CU-D8.5).
- **CA-2.** Flujo 2a: Hay asientos en borrador o diferencias de cuadre: el sistema no cierra y termina.
- **CA-3.** El sistema genera un respaldo automático antes de cerrar, con fecha, hora y tipo de cierre en el nombre (RNF-12).
- **CA-4.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-5.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-6.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_periodo_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_periodo_contable__sin_borradores`: hay asientos en borrador
- Además, reglas genéricas: 15 de «Bitácora encadenada», 2 de «Corte congelado», 1 de «Inmutable», 3 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-03:** Doble firma desde el monto del tipo de transacción. *En el código:* Obligatorio en el servicio, con prueba de aceptación.
- **R-06:** Reversos y anulaciones: se revierten depósitos, retiros, transferencias, cobros de cuota y cobros de cargo; el desembolso se corrige con su anulación. *En el código:* Obligatorio en el servicio. El reverso de un pago devuelve las cuotas a su estado anterior y, si ese pago había cancelado el crédito, el crédito vuelve a VIGENTE.
- **S-06:** Caja y ventanilla: la versión 1 opera con cajas y turnos, sin ventanillas. *En el código:* La versión 1 no implementa ventanillas.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCerrarPeriodoContable` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCerrarPeriodoContable`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.cerrar_periodo_contable`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-55, SCRUM-139, SCRUM-37, SCRUM-83, SCRUM-58, SCRUM-46
