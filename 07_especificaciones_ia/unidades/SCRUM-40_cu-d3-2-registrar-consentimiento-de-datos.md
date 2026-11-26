# SCRUM-40 · CU-D3.2 Registrar consentimiento de datos

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D3.2 Registrar consentimiento de datos · módulo D3 Socios |
| Actor | Secretario (secundarios: Socio) |
| Sprint · puntos · prioridad | 2 · 2 · High |
| Permiso | `d3.registrar_consentimiento_de_datos` · Secretario=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como secretario, quiero registrar consentimiento de datos.

**Resultado esperado:** Consentimiento vigente por finalidad, con su respaldo.

**Precondición:** La persona está registrada.

**Flujo principal (de la ficha):**

1. El secretario registra la finalidad y adjunta el consentimiento firmado por el titular.
2. El sistema archiva el respaldo con su huella.
3. El sistema registra el consentimiento para esa finalidad.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D3 Socios`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D3.2 Registrar consentimiento de datos` · fragmentos: break
- Clases: ArchivoDigital, ConsentimientoDatos, Persona (páginas: Aplicación · Socios | Personas, socios y órganos | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Persona.otorgarConsentimiento, Persona.revocarConsentimiento, ServicioRegistrarConsentimientoDeDatos.otorgarConsentimiento, ServicioRegistrarConsentimientoDeDatos.revocarConsentimiento
- Tablas físicas: `cmp_archivo_digital`, `per_consentimiento_datos`, `per_persona`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general).

**Software Architect**

- `src/SICAFIN.Contratos/D3/Socios.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D3/ServicioRegistrarConsentimientoDeDatos.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/ConsentimientoDatos.cs` · **crea**
- `src/SICAFIN.Dominio/PersonasSociosYOrganos/Persona.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/ConsentimientoDatosRepositorio.cs` (SQL con Dapper de `per_consentimiento_datos`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/PersonasSociosYOrganos/PersonaRepositorio.cs` (SQL con Dapper de `per_persona`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D3/SociosGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D3/ModuloSocios.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/ConsentimientoDatosPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/PersonasSociosYOrganos/PersonaPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaSocios.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaSociosViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D3/ServicioRegistrarConsentimientoDeDatosPruebas.cs` · **crea**

## Interfaz afectada

`PantallaSocios`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- LOPDP Arts. 8 y 12: consentimiento libre, específico e informado; revocable

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-40/CA-n")]`.

- **CA-1.** Dado: La persona está registrada. Cuando se completa el flujo principal, entonces: Consentimiento vigente por finalidad, con su respaldo.
- **CA-2.** Flujo 1a: El titular revoca una finalidad: el secretario registra la revocatoria, que no borra el consentimiento, y termina.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 9 de «Bitácora encadenada», 2 de «Inmutable», 2 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarConsentimientoDeDatos` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `SociosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarConsentimientoDeDatos`, y su registro en `ModuloSocios.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaSociosViewModel` implementa `IPantalla` de U-01 con el permiso `d3.registrar_consentimiento_de_datos`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01
