# SCRUM-126 · CU-D8.7 Elaborar presupuesto y seguir su ejecución

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D8.7 Elaborar presupuesto y seguir su ejecución · módulo D8 Contabilidad y cierre |
| Actor | Contador (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 5 · Medium |
| Permiso | `d8.elaborar_presupuesto_y_seguir_su_ejecucion` · Contador=E, Participantes externos (sin sesión)=Órgano directivo · Estación de contabilidad |

## Objetivo

Como contador, quiero elaborar presupuesto y seguir su ejecución.

**Resultado esperado:** Presupuesto aprobado y su ejecución consultable.

**Precondición:** Ejercicio abierto.

**Flujo principal (de la ficha):**

1. El contador registra la partida de cada cuenta y mes, con la resolución que aprueba el presupuesto.
2. El sistema registra cada partida.
3. El contador consulta la ejecución.
4. El sistema compara lo presupuestado con lo ejecutado y calcula el porcentaje de ejecución.
5. El sistema muestra la ejecución.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D8 Contabilidad y cierre`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D8.7 Elaborar presupuesto y seguir su ejecución` · fragmentos: loop
- Clases: PartidaPresupuesto (páginas: Aplicación · Contabilidad y cierre | Contabilidad y nómina)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IConsultasContables.presupuestoContraReal, PartidaPresupuesto.ejecucion, ServicioElaborarPresupuestoYSeguirSuEjecucion.consultarEjecucion, ServicioElaborarPresupuestoYSeguirSuEjecucion.registrarPresupuesto
- Tablas físicas: `con_presupuesto`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D8/ContabilidadYCierre.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-37)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D8/ServicioElaborarPresupuestoYSeguirSuEjecucion.cs` · **crea**
- `src/SICAFIN.Dominio/ContabilidadYNomina/PartidaPresupuesto.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ConsultasContables.cs` (implementación de IConsultasContables, si aún no existe) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ContabilidadYNomina/PartidaPresupuestoRepositorio.cs` (SQL con Dapper de `con_presupuesto`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D8/ContabilidadYCierreGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Servicio/Modulos/D8/ModuloContabilidadYCierre.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-37)
- `tests/SICAFIN.Pruebas/Dominio/ContabilidadYNomina/PartidaPresupuestoPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidad.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)
- `src/SICAFIN.Escritorio/Pantallas/PantallaContabilidadViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-37)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D8/ServicioElaborarPresupuestoYSeguirSuEjecucionPruebas.cs` · **crea**

## Interfaz afectada

`PantallaContabilidad`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Estatuto Art. 24.3: proforma al 30 de noviembre

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-126/CA-n")]`.

- **CA-1.** Dado: Ejercicio abierto. Cuando se completa el flujo principal, entonces: Presupuesto aprobado y su ejecución consultable.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioElaborarPresupuestoYSeguirSuEjecucion` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ContabilidadYCierreGrpc.cs`, que solo traduce el mensaje y llama a `ServicioElaborarPresupuestoYSeguirSuEjecucion`, y su registro en `ModuloContabilidadYCierre.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaContabilidadViewModel` implementa `IPantalla` de U-01 con el permiso `d8.elaborar_presupuesto_y_seguir_su_ejecucion`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-37, SCRUM-58
