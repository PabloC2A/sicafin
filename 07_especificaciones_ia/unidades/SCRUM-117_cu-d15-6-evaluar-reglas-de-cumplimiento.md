# SCRUM-117 · CU-D15.6 Evaluar reglas de cumplimiento

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D15.6 Evaluar reglas de cumplimiento · módulo D15 Procesos programados |
| Actor | Reloj del sistema (secundarios: Representante legal) |
| Sprint · puntos · prioridad | 12 · 3 · Medium |
| Permiso | `d15.evaluar_reglas_de_cumplimiento` · Representante legal=P, Reloj del sistema=E · Equipo principal · SICAFIN.Servicio (planificador) |

## Objetivo

Como reloj del sistema, quiero evaluar reglas de cumplimiento.

**Resultado esperado:** Evaluaciones registradas; alertas para el representante legal.

**Precondición:** Fin del mes.

**Flujo principal (de la ficha):**

1. El reloj dispara el cierre del mes.
2. El sistema evalúa cada regla vigente y registra una alerta cuando incumple.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D15 Procesos programados`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D15.6 Evaluar reglas de cumplimiento` · fragmentos: loop, opt
- Máquina de estados: ES-19 (ES-19 Alerta de cumplimiento)
- Actividad: AC-03 (AC-03 Cerrar el mes)
- Clases: AlertaCumplimiento, ReglaCumplimiento (páginas: Aplicación · Procesos programados | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ReglaCumplimiento.evaluar, ServicioEvaluarReglasDeCumplimiento.evaluarReglas
- Tablas físicas: `reg_alerta_cumplimiento`, `reg_evaluacion_cumplimiento`, `reg_regla_cumplimiento`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D15/ProcesosProgramados.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-61)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D15/ServicioEvaluarReglasDeCumplimiento.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/AlertaCumplimiento.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/ReglaCumplimiento.cs` · **extiende** (la crea SCRUM-96)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/AlertaCumplimientoRepositorio.cs` (SQL con Dapper de `reg_alerta_cumplimiento`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/ReglaCumplimientoRepositorio.cs` (SQL con Dapper de `reg_regla_cumplimiento`) · **extiende** (la crea SCRUM-96)
- `src/SICAFIN.Servicio/Modulos/D15/ProcesosProgramadosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Servicio/Modulos/D15/ModuloProcesosProgramados.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-61)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/AlertaCumplimientoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ReglaCumplimientoPruebas.cs` · **extiende** (la crea SCRUM-96)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesos.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Escritorio/Pantallas/PlanificadorProcesosViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-61)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D15/ServicioEvaluarReglasDeCumplimientoPruebas.cs` · **crea**

## Interfaz afectada

`PlanificadorProcesos`, en Equipo principal · SICAFIN.Servicio (planificador). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Control de cumplimiento normativo

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-117/CA-n")]`.

- **CA-1.** Dado: Fin del mes. Cuando se completa el flujo principal, entonces: Evaluaciones registradas; alertas para el representante legal.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 9 de «Bitácora encadenada», 1 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioEvaluarReglasDeCumplimiento` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ProcesosProgramadosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioEvaluarReglasDeCumplimiento`, y su registro en `ModuloProcesosProgramados.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PlanificadorProcesosViewModel` implementa `IPantalla` de U-01 con el permiso `d15.evaluar_reglas_de_cumplimiento`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-61, SCRUM-96
