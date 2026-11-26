# SCRUM-111 · CU-D13.8 Gestionar incidente de seguridad

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.8 Gestionar incidente de seguridad · módulo D13 Seguridad y administración |
| Actor | Administrador del sistema |
| Sprint · puntos · prioridad | 12 · 2 · High |
| Permiso | `d13.gestionar_incidente_de_seguridad` · Administrador del sistema=E · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero registrar y dar seguimiento a incidentes de seguridad y vulneraciones de datos personales, para cumplir las notificaciones legales dentro de cada término vigente y conservar evidencia auditable.

**Resultado esperado:** Incidente registrado y notificado cuando corresponde.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El administrador registra el incidente: fecha de detección, fecha de conocimiento, alcance y si afecta datos personales.
2. El sistema registra el incidente con sus evidencias y calcula los vencimientos de notificación vigentes.
3. Si afecta datos personales y no aplica la excepción de riesgo improbable (LOPDP Art. 43), el sistema registra las notificaciones a la Autoridad, a la SEPS, al CSIRT y a los titulares afectados (y la constancia del aviso del encargado cuando corresponde). Si aplica la excepción de riesgo improbable, exige registrar la justificación documentada.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.8 Gestionar incidente de seguridad` · fragmentos: alt, opt
- Clases: IncidenteSeguridad (páginas: Aplicación · Seguridad y administración | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IncidenteSeguridad.marcarRiesgoImprobable, IncidenteSeguridad.notificarAutoridad, IncidenteSeguridad.notificarCsirt, IncidenteSeguridad.notificarSeps, IncidenteSeguridad.notificarTitulares, IncidenteSeguridad.registrarNotificacionEncargado, ServicioGestionarIncidenteDeSeguridad.registrarIncidente
- Tablas físicas: `aud_incidente_seguridad`, `reg_parametro_normativo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-31)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioGestionarIncidenteDeSeguridad.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/IncidenteSeguridad.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/IncidenteSeguridadRepositorio.cs` (SQL con Dapper de `aud_incidente_seguridad`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-31)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/IncidenteSeguridadPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioGestionarIncidenteDeSeguridadPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- LOPDP Art. 43 primer inciso (reformado por Art. 14 de la Ley Orgánica para el Fortalecimiento de la Ciberseguridad, `RO 5S 290 de 22/05/2026`): notificación a la Autoridad de Protección de Datos Personales, al organismo de regulación y control competente (SEPS) y, para coordinación técnica, al CSIRT correspondiente, contada desde que la entidad tiene conocimiento de la vulneración (`fecha_conocimiento`), dentro del término vigente (**`PLAZO_NOTIFICACION_VULNERACION`**, `5` `DIAS_TERMINO` en `reg_parametro_normativo`; `DEC-68`), **a menos que sea improbable** que la vulneración constituya un riesgo para los derechos y libertades de las personas físicas (`riesgo_improbable = 1` con `justificacion_riesgo` obligatoria).
- LOPDP Art. 46: notificación de vulneración al titular cuando conlleve riesgo a sus derechos y libertades, contada desde que se tuvo conocimiento del riesgo, dentro del término vigente (**`PLAZO_NOTIFICACION_TITULAR`**, `3` `DIAS_TERMINO` en `reg_parametro_normativo`).
- LOPDP Art. 43 segundo inciso: notificación del encargado del tratamiento al responsable, contada desde que tuvo conocimiento, dentro del término vigente (**`PLAZO_NOTIFICACION_ENCARGADO`**, `2` `DIAS_TERMINO` en `reg_parametro_normativo`).

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-111/CA-n")]`.

- **CA-1.** Dado un incidente que afecta datos personales sin excepción de riesgo improbable, el sistema registra la fecha de conocimiento y permite documentar de forma separada la fecha de notificación a los cuatro destinatarios: Autoridad de Protección de Datos Personales, organismo de regulación y control competente (SEPS), CSIRT correspondiente y titulares afectados (además de la constancia de aviso del encargado al responsable cuando aplica).
- **CA-2.** Los tres vencimientos de notificación se calculan desde que la entidad tiene conocimiento de la vulneración o del riesgo (según LOPDP Arts. 43 y 46), aplicando los parámetros normativos vigentes de notificación a autoridades (5 días término en la configuración inicial), notificación a los titulares (3 días término) y notificación del encargado al responsable (2 días término); actualizar cualquiera de esos tres parámetros vigentes modifica el vencimiento aplicado sin tocar el código.
- **CA-3.** Excepción de riesgo improbable (LOPDP Art. 43): cuando el administrador clasifica un incidente con afectación de datos personales como improbable de constituir riesgo para derechos y libertades, el sistema exige registrar la justificación documentada, rechaza omitirla y deja constancia en bitácora sin exigir notificaciones obligatorias.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioGestionarIncidenteDeSeguridad` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioGestionarIncidenteDeSeguridad`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.gestionar_incidente_de_seguridad`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31
