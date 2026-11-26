# SCRUM-66 · CU-D12.4 Mantener manual de crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D12.4 Mantener manual de crédito · módulo D12 Normas y parámetros |
| Actor | Representante legal (secundarios: Órgano directivo) |
| Sprint · puntos · prioridad | 8 · 5 · High |
| Permiso | `d12.mantener_manual_de_credito` · Representante legal=E, Participantes externos (sin sesión)=Órgano directivo · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero mantener manual de crédito.

**Resultado esperado:** Versión del manual vigente desde su fecha; la anterior queda en el historial.

**Precondición:** Resolución del directivo.

**Flujo principal (de la ficha):**

1. El representante registra la nueva versión del manual aprobada: criterios de tasa, límites de exposición, niveles de aprobación y requisitos.
2. Si la caja no tiene manual, el sistema lo crea.
3. El sistema crea la versión con sus criterios de tasa y límites de exposición.
4. El sistema registra los niveles de aprobación y los requisitos documentales.
5. El sistema confirma la versión vigente.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D12 Normas y parámetros`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D12.4 Mantener manual de crédito` · fragmentos: loop, opt
- Clases: ManualCredito, NivelAprobacion, RequisitoDocumental (páginas: Aplicación · Normas y parámetros | Originación de crédito)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ManualCredito.nuevaVersion, ServicioMantenerManualDeCredito.versionarManual
- Tablas físicas: `cre_nivel_aprobacion`, `cre_requisito_documental`, `pla_manual_interno`, `pla_version_manual`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D12/NormasYParametros.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-38)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D12/ServicioMantenerManualDeCredito.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/ManualCredito.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/NivelAprobacion.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/RequisitoDocumental.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ManualCreditoRepositorio.cs` (SQL con Dapper de `pla_manual_interno`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/NivelAprobacionRepositorio.cs` (SQL con Dapper de `cre_nivel_aprobacion`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/RequisitoDocumentalRepositorio.cs` (SQL con Dapper de `cre_requisito_documental`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D12/NormasYParametrosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Servicio/Modulos/D12/ModuloNormasYParametros.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-38)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ManualCreditoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/NivelAprobacionPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/RequisitoDocumentalPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativa.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D12/ServicioMantenerManualDeCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaNormativa`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- El manual se versiona, no se sobrescribe

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-66/CA-n")]`.

- **CA-1.** Dado: Resolución del directivo. Cuando se completa el flujo principal, entonces: Versión del manual vigente desde su fecha; la anterior queda en el historial.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 12 de «Bitácora encadenada», 3 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioMantenerManualDeCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `NormasYParametrosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioMantenerManualDeCredito`, y su registro en `ModuloNormasYParametros.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaNormativaViewModel` implementa `IPantalla` de U-01 con el permiso `d12.mantener_manual_de_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-38
