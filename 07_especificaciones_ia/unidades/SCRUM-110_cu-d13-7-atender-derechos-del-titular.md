# SCRUM-110 · CU-D13.7 Atender derechos del titular

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.7 Atender derechos del titular · módulo D13 Seguridad y administración |
| Actor | Administrador del sistema (secundarios: Socio) |
| Sprint · puntos · prioridad | 13 · 3 · High |
| Permiso | `d13.atender_derechos_del_titular` · Administrador del sistema=E, Participantes externos (sin sesión)=Socio · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero atender y documentar las solicitudes de derechos de los titulares de datos personales dentro del término legal, para cumplir la LOPDP respetando los plazos legales de conservación documental.

**Resultado esperado:** Solicitud ATENDIDA o NEGADA dentro del plazo.

**Precondición:** El titular presentó la solicitud.

**Flujo principal (de la ficha):**

1. El administrador registra la solicitud del titular: acceso, rectificación, eliminación, oposición, portabilidad o suspensión.
2. El sistema registra la solicitud con su fecha límite: la fecha de recepción más el plazo vigente del parámetro PLAZO_DERECHOS_TITULAR.
3. El sistema registra el acceso a los datos del titular con su finalidad.
4. Si la solicitud es de eliminación, oposición o suspensión, el administrador verifica si rigen plazos legales de conservación documental (RGLOPDP Art. 9; 10 años físico y 15 años digital) para fundamentar la respuesta sin borrado físico.
5. El administrador registra la respuesta dentro del plazo.
6. El sistema registra la respuesta.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.7 Atender derechos del titular`
- Clases: AccesoDatoPersonal, SolicitudDerechoDatos (páginas: Aplicación · Seguridad y administración | Seguridad, auditoría y datos personales)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IBitacora.registrarConsultaSensible, ServicioAtenderDerechosDelTitular.registrarSolicitud, ServicioAtenderDerechosDelTitular.responder, SolicitudDerechoDatos.responder
- Tablas físicas: `aud_log_acceso_dato`, `aud_solicitud_derecho_datos`, `reg_parametro_normativo`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-31)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioAtenderDerechosDelTitular.cs` · **crea**
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/AccesoDatoPersonal.cs` · **extiende** (la crea SCRUM-62)
- `src/SICAFIN.Dominio/SeguridadAuditoriaYDatosPersonales/SolicitudDerechoDatos.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Bitacora.cs` (implementación de IBitacora, si aún no existe) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/AccesoDatoPersonalRepositorio.cs` (SQL con Dapper de `aud_log_acceso_dato`) · **extiende** (la crea SCRUM-62)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/SeguridadAuditoriaYDatosPersonales/SolicitudDerechoDatosRepositorio.cs` (SQL con Dapper de `aud_solicitud_derecho_datos`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-31)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/AccesoDatoPersonalPruebas.cs` · **extiende** (la crea SCRUM-62)
- `tests/SICAFIN.Pruebas/Dominio/SeguridadAuditoriaYDatosPersonales/SolicitudDerechoDatosPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioAtenderDerechosDelTitularPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- LOPDP Arts. 13 a 16: la solicitud del titular se atiende dentro del plazo vigente (parámetro `PLAZO_DERECHOS_TITULAR`, 15 días; DEC-68)
- RGLOPDP Art. 9 (`DE 904`, `RO 3S 435 de 13/11/2023`): la eliminación, bloqueo o anonimización procede una vez cumplida la finalidad y vencidos los plazos legales de conservación documental (`SEPS-2025-0174` Art. 53 y `CUC` marco conceptual num. 8)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-110/CA-n")]`.

- **CA-1.** Dado: El titular presentó la solicitud. Cuando se completa el flujo principal, entonces: Solicitud ATENDIDA o NEGADA dentro del plazo.
- **CA-2.** La fecha límite de la solicitud (paso 2) es la fecha de recepción más el valor de `PLAZO_DERECHOS_TITULAR` vigente en `reg_parametro_normativo` a esa fecha (15 días en la semilla; LOPDP Arts. 13 a 16; DEC-68), leído por su código con `IParametrosVigentes`; cambiar el parámetro en base modifica el plazo aplicado sin tocar el código.
- **CA-3.** Regla de conservación documental (`RGLOPDP Art. 9`, `SEPS-2025-0174` Art. 53, `DEC-69`): ante una solicitud de eliminación, bloqueo o suspensión mientras subsisten plazos legales de conservación documental (`10` años en físico y `15` años en digital), el sistema no ejecuta borrado físico ni anonimización automática en V1; exige registrar la respuesta motivada con el sustento de conservación y la deja trazada en la solicitud y en la bitácora.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioAtenderDerechosDelTitular` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioAtenderDerechosDelTitular`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.atender_derechos_del_titular`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31, SCRUM-62, SCRUM-61
