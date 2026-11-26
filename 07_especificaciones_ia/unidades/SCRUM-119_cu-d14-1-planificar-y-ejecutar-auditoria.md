# SCRUM-119 · CU-D14.1 Planificar y ejecutar auditoría

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D14.1 Planificar y ejecutar auditoría · módulo D14 Control y auditoría |
| Actor | Auditor |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 3 · Medium |
| Permiso | `d14.planificar_y_ejecutar_auditoria` · Auditor=E · Estación de gerencia y crédito |

## Objetivo

Como auditor, quiero planificar y ejecutar auditoría.

**Resultado esperado:** Auditoría con sus hallazgos y evidencias.

**Precondición:** Auditor registrado y calificado.

**Flujo principal (de la ficha):**

1. El auditor registra el plan de trabajo y abre la auditoría del período.
2. El sistema registra el plan de trabajo y la auditoría.
3. El auditor registra cada hallazgo con su criterio normativo y su evidencia.
4. El sistema registra el hallazgo con su evidencia.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D14 Control y auditoría`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D14.1 Planificar y ejecutar auditoría` · fragmentos: opt
- Clases: Auditor, Auditoria, Hallazgo, PlanTrabajoControl, VerificacionIndependientePla (páginas: Aplicación · Control y auditoría | Prevención de lavado de activos | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Auditor.actualizarCalificacion, Auditoria.registrarHallazgo, ServicioPlanificarYEjecutarAuditoria.abrirAuditoria, ServicioPlanificarYEjecutarAuditoria.registrarHallazgo
- Tablas físicas: `aud_auditor`, `aud_auditoria`, `aud_hallazgo`, `aud_plan_trabajo_control`, `aud_verificacion_independiente_pla`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D14/ControlYAuditoria.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-118)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D14/ServicioPlanificarYEjecutarAuditoria.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Auditor.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Auditoria.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/Hallazgo.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/PlanTrabajoControl.cs` · **crea**
- `src/SICAFIN.Dominio/PrevencionDeLavadoDeActivos/VerificacionIndependientePla.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/AuditorRepositorio.cs` (SQL con Dapper de `aud_auditor`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/AuditoriaRepositorio.cs` (SQL con Dapper de `aud_auditoria`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/HallazgoRepositorio.cs` (SQL con Dapper de `aud_hallazgo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/PlanTrabajoControlRepositorio.cs` (SQL con Dapper de `aud_plan_trabajo_control`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PrevencionDeLavadoDeActivos/VerificacionIndependientePlaRepositorio.cs` (SQL con Dapper de `aud_verificacion_independiente_pla`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D14/ControlYAuditoriaGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-118)
- `src/SICAFIN.Servicio/Modulos/D14/ModuloControlYAuditoria.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-118)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/AuditorPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/AuditoriaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/HallazgoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/PlanTrabajoControlPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PrevencionDeLavadoDeActivos/VerificacionIndependientePlaPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAuditoria.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-118)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAuditoriaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-118)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D14/ServicioPlanificarYEjecutarAuditoriaPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAuditoria`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0148: auditoría interna y externa (`DEC-16`)
- Verificación independiente del sistema PLA

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-119/CA-n")]`.

- **CA-1.** Dado: Auditor registrado y calificado. Cuando se completa el flujo principal, entonces: Auditoría con sus hallazgos y evidencias.
- **CA-2.** Flujo 1a: El auditor es externo y aún no está registrado, o renovó su calificación: el sistema lo registra o actualiza.
- **CA-3.** Flujo 1b: La auditoría es la verificación independiente del sistema de prevención: el sistema la registra como tal.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 15 de «Bitácora encadenada», 4 de «Inmutable», 4 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioPlanificarYEjecutarAuditoria` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ControlYAuditoriaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioPlanificarYEjecutarAuditoria`, y su registro en `ModuloControlYAuditoria.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAuditoriaViewModel` implementa `IPantalla` de U-01 con el permiso `d14.planificar_y_ejecutar_auditoria`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-118
