# SCRUM-34 · CU-D13.3 Configurar institución y oficinas

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D13.3 Configurar institución y oficinas · módulo D13 Seguridad y administración |
| Actor | Administrador del sistema (secundarios: SEPS) |
| Sprint · puntos · prioridad | 3 · 3 · High |
| Permiso | `d13.configurar_institucion_y_oficinas` · Administrador del sistema=E, Participantes externos (sin sesión)=SEPS · Equipo principal (consola de administración) |

## Objetivo

Como administrador del sistema, quiero configurar institución y oficinas.

**Resultado esperado:** Caja configurada con su oficina y su vínculo común.

**Precondición:** Resolución de la SEPS que reconoce a la caja.

**Flujo principal (de la ficha):**

1. El administrador registra los datos de la caja según su resolución de la SEPS, su tipo de entidad (caja comunal o caja de ahorro), su única oficina y el vínculo común.
2. El sistema registra la institución, la oficina y el vínculo común, y verifica que el tipo de vínculo corresponda al tipo de entidad.
3. El sistema confirma la configuración.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D13 Seguridad y administración`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D13.3 Configurar institución y oficinas` · fragmentos: break, opt
- Clases: Institucion, Oficina, VinculoComun (páginas: Aplicación · Seguridad y administración | Regulación y límites)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Oficina.actualizarDireccion, ServicioConfigurarInstitucionYOficinas.actualizarOficina, ServicioConfigurarInstitucionYOficinas.configurarInstitucion, VinculoComun.cerrarVigencia
- Tablas físicas: `reg_institucion`, `reg_oficina`, `reg_vinculo_comun`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D13/SeguridadYAdministracion.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-31)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D13/ServicioConfigurarInstitucionYOficinas.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/Institucion.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/Oficina.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/VinculoComun.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/InstitucionRepositorio.cs` (SQL con Dapper de `reg_institucion`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/OficinaRepositorio.cs` (SQL con Dapper de `reg_oficina`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/VinculoComunRepositorio.cs` (SQL con Dapper de `reg_vinculo_comun`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D13/SeguridadYAdministracionGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Servicio/Modulos/D13/ModuloSeguridadYAdministracion.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-31)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/InstitucionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/OficinaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/VinculoComunPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracion.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)
- `src/SICAFIN.Escritorio/Pantallas/PantallaAdministracionViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-31)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D13/ServicioConfigurarInstitucionYOficinasPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAdministracion`, en Equipo principal (consola de administración). La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Una sola caja por instalación
- Una sola oficina: JPRF Art. 316 num. 4
- El vínculo común depende del tipo de entidad de la caja: geográfico en la caja comunal (SEPS-2025-0148 Art. 4; Reglamento LOEPS Art. 90); gremial, institucional, laboral, familiar o barrial en la caja de ahorro (SEPS-2025-0148 Art. 5; Reglamento LOEPS Art. 91)

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-34/CA-n")]`.

- **CA-1.** Dado: Resolución de la SEPS que reconoce a la caja. Cuando se completa el flujo principal, entonces: Caja configurada con su oficina y su vínculo común.
- **CA-2.** Flujo 1a: Cambia la dirección de una oficina: el administrador la actualiza y termina.
- **CA-3.** Flujo 1b: Cambia el vínculo común: el administrador cierra la vigencia del anterior y registra el nuevo.
- **CA-4.** Flujo 2a: El tipo de vínculo no corresponde al tipo de entidad de la caja: el sistema rechaza el registro con el motivo y termina.
- **CA-5.** El RUC de la caja se valida con su dígito verificador y aparece en todo comprobante y reporte (UR-09).
- **CA-6.** La caja tiene una sola oficina activa (Art. 316 JPRF).
- **CA-7.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-8.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-9.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_reg_institucion__unica`: una instalacion corresponde a una sola caja
- `trg_reg_vinculo_comun__tipo_entidad`: la caja comunal tiene vinculo geografico y la caja de ahorro gremial, institucional, laboral, familiar o barrial (SEPS-2025-0148 Arts. 4 y 5)
- Además, reglas genéricas: 9 de «Bitácora encadenada».

## Restricciones técnicas y normativas

- **R-05:** Controles de segunda persona configurables: testigo del arqueo de cierre y aprobación del asiento manual por otro usuario. *En el código:* El servicio lee el parámetro de la institución; con el control desactivado registra la excepción con el usuario, la fecha y la justificación.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConfigurarInstitucionYOficinas` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SeguridadYAdministracionGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConfigurarInstitucionYOficinas`, y su registro en `ModuloSeguridadYAdministracion.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAdministracionViewModel` implementa `IPantalla` de U-01 con el permiso `d13.configurar_institucion_y_oficinas`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-31
