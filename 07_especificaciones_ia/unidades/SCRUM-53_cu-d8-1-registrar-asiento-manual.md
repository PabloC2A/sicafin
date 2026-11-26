# SCRUM-53 · CU-D8.1 Registrar asiento manual

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D8.1 Registrar asiento manual · módulo D8 Contabilidad y cierre |
| Actor | Contador |
| Sprint · puntos · prioridad | 7 · 3 · High |
| Permiso | `d8.registrar_asiento_manual` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero registrar asiento manual.

**Resultado esperado:** Asiento APROBADO; por un usuario distinto del que lo elaboró cuando la caja lo exige.

**Precondición:** Período abierto.

**Flujo principal (de la ficha):**

1. El contador registra la glosa y las líneas de debe y haber.
2. El sistema crea el asiento en borrador y registra cada línea en una cuenta de movimiento.
3. El sistema verifica que cuadre y lo muestra.
4. Un contador distinto del que lo elaboró lo aprueba, cuando la caja exige esa aprobación.
5. El sistema registra la aprobación del asiento con el usuario que aprueba.
6. Si el asiento regulariza un arqueo con diferencia, el sistema lo vincula al arqueo.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.1 Registrar asiento manual` · fragmentos: break, loop, opt
- Máquina de estados: ES-07 (ES-07 Asiento contable)
- Actividad: AC-01 (AC-01 Abrir y cerrar caja), AC-03 (AC-03 Cerrar el mes)
- Clases: ArqueoCaja, AsientoContable (páginas: Aplicación · Contabilidad y cierre | Caja y tesorería | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ArqueoCaja.regularizar, AsientoContable.acreditar, AsientoContable.aprobar, AsientoContable.cuadra, AsientoContable.debitar, ServicioRegistrarAsientoManual.aprobarAsiento, ServicioRegistrarAsientoManual.registrarAsiento
- Tablas físicas: `con_asiento_contable`, `tes_arqueo_caja`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioRegistrarAsientoManual.cs` · **crea**
- `src/SICAFIN.Dominio/CajaYTesoreria/ArqueoCaja.cs` · **extiende** (la crea SCRUM-48)
- `src/SICAFIN.Dominio/ContabilidadYNomina/AsientoContable.cs` · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/CajaYTesoreria/ArqueoCajaRepositorio.cs` (SQL con Dapper de `tes_arqueo_caja`) · **extiende** (la crea SCRUM-48)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/AsientoContableRepositorio.cs` (SQL con Dapper de `con_asiento_contable`) · **extiende** (la crea SCRUM-83)
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/CajaYTesoreria/ArqueoCajaPruebas.cs` · **extiende** (la crea SCRUM-48)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/AsientoContablePruebas.cs` · **extiende** (la crea SCRUM-83)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioRegistrarAsientoManualPruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Partida doble
- El que aprueba no es el que elabora cuando la caja lo exige (parámetro de la institución); si no lo exige, la aprobación queda registrada como excepción

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-53/CA-n")]`.

- **CA-1.** Dado: Período abierto. Cuando se completa el flujo principal, entonces: Asiento APROBADO; por un usuario distinto del que lo elaboró cuando la caja lo exige.
- **CA-2.** Flujo 3a: No cuadra: el sistema no deja aprobarlo y termina.
- **CA-3.** Flujo 4a: El aprobador lo rechaza: el asiento queda en borrador para corregirlo (CU-D8.2).
- **CA-4.** Flujo 4b: La caja no exige la aprobación de otro usuario: lo aprueba el mismo contador y el sistema registra la excepción con el usuario, la fecha y la justificación.
- **CA-5.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-6.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-7.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_con_asiento_contable__estado`: Solo se permiten las transiciones de la máquina de estados del atributo estado
- `trg_con_asiento_contable__fecha_en_periodo`: la fecha del asiento debe caer en el mes y el ejercicio de su periodo contable
- `trg_con_asiento_contable__partida_doble`: el asiento no cuadra o no tiene aprobador
- `trg_con_asiento_contable__periodo_abierto`: el periodo contable no esta abierto
- `trg_tes_arqueo_caja__testigo_distinto`: el testigo no puede ser el cajero del turno
- `trg_tes_arqueo_caja__testigo_exigido`: la caja exige testigo del arqueo (el sorpresivo siempre lo lleva)
- Además, reglas genéricas: 6 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Restricciones técnicas y normativas

- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarAsientoManual` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarAsientoManual`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.registrar_asiento_manual`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-54, SCRUM-37, SCRUM-48, SCRUM-46
