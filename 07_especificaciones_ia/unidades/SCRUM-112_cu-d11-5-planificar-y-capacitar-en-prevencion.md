# SCRUM-112 · CU-D11.5 Planificar y capacitar en prevención

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D11.5 Planificar y capacitar en prevención · módulo D11 Prevención de lavado |
| Actor | Oficial de cumplimiento |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 2 · Medium |
| Permiso | `d11.planificar_y_capacitar_en_prevencion` · Oficial de cumplimiento=E · Estación de gerencia y crédito |

## Objetivo

Como oficial de cumplimiento, quiero planificar y capacitar en prevención.

**Resultado esperado:** Plan anual y capacitaciones registrados.

**Precondición:** Oficial calificado por la SEPS.

**Flujo principal (de la ficha):**

1. El oficial registra el plan anual aprobado.
2. El sistema registra el plan del año.
3. El oficial registra cada capacitación con sus asistentes.
4. El sistema registra la capacitación y la asistencia.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D11 Prevención de lavado`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D11.5 Planificar y capacitar en prevención` · fragmentos: opt
- Clases: OficialCumplimiento (páginas: Aplicación · Prevención de lavado | Prevención de lavado de activos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: OficialCumplimiento.capacitar, OficialCumplimiento.planificarAnio, ServicioPlanificarYCapacitarEnPrevencion.capacitar, ServicioPlanificarYCapacitarEnPrevencion.planificar
- Tablas físicas: `pla_oficial_cumplimiento`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D11/PrevencionDeLavado.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-44)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D11/ServicioPlanificarYCapacitarEnPrevencion.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/OficialCumplimiento.cs` · **extiende** (la crea SCRUM-106)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/OficialCumplimientoRepositorio.cs` (SQL con Dapper de `pla_oficial_cumplimiento`) · **extiende** (la crea SCRUM-106)
- `src/SICAFIN.Servicio/Modulos/D11/PrevencionDeLavadoGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Servicio/Modulos/D11/ModuloPrevencionDeLavado.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-44)
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/OficialCumplimientoPruebas.cs` · **extiende** (la crea SCRUM-106)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimiento.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)
- `src/SICAFIN.Escritorio/Pantallas/PantallaCumplimientoViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-44)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D11/ServicioPlanificarYCapacitarEnPrevencionPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCumplimiento`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Calificación del oficial vigente por `24` meses (`VIGENCIA_CALIFICACION_OC` en `reg_parametro_normativo`; `SEPS-2025-0174` Art. 26) y revisión anual del Manual cada `12` meses (`MESES_REVISION_MANUAL`; `JPRF-T-2025-0158` Art. 30; `pla_version_manual.fecha_ultima_revision`).
- Clasificación clase B (`DEC-94`): hechos externos registrados con constancia y recordatorio, sin bloqueos operativos por horas de capacitación ni validación de composición del Comité.

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-112/CA-n")]`.

- **CA-1.** Dado: Oficial calificado por la SEPS. Cuando se completa el flujo principal, entonces: Plan anual y capacitaciones registrados.
- **CA-2.** Flujo 1a: El oficial aún no está registrado (designación o renovación de su calificación): el sistema lo registra.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_pla_oficial_cumplimiento__uno_vigente`: registre antes la separacion del oficial vigente; hay un solo oficial vigente (SEPS-2025-0174 Art. 25)
- Además, reglas genéricas: 3 de «Bitácora encadenada».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioPlanificarYCapacitarEnPrevencion` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `PrevencionDeLavadoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioPlanificarYCapacitarEnPrevencion`, y su registro en `ModuloPrevencionDeLavado.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCumplimientoViewModel` implementa `IPantalla` de U-01 con el permiso `d11.planificar_y_capacitar_en_prevencion`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-44, SCRUM-106
