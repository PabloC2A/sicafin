# SCRUM-118 · CU-D14.4 Verificar bitácora y documentos

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D14.4 Verificar bitácora y documentos · módulo D14 Control y auditoría |
| Actor | Auditor |
| Sprint · puntos · prioridad | 13 · 2 · Medium |
| Permiso | `d14.verificar_bitacora_y_documentos` · Auditor=E · Estación de gerencia y crédito |

## Objetivo

Como auditor, quiero verificar bitácora y documentos.

**Resultado esperado:** Resultado de integridad para el informe de auditoría.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El auditor pide verificar la cadena de la bitácora y la integridad de los documentos de una muestra.
2. El sistema recalcula la cadena de huellas de la bitácora.
3. El sistema recalcula la huella de cada documento de la muestra.
4. El sistema muestra el resultado.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D14 Control y auditoría`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D14.4 Verificar bitácora y documentos` · fragmentos: loop
- Clases: ArchivoDigital (páginas: Aplicación · Control y auditoría | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ArchivoDigital.verificarIntegridad, IBitacora.verificarCadena, ServicioVerificarBitacoraYDocumentos.verificar
- Tablas físicas: `cmp_archivo_digital`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D14/ControlYAuditoria.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D14/ServicioVerificarBitacoraYDocumentos.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Bitacora.cs` (implementación de IBitacora, si aún no existe) · **extiende** (la crea SCRUM-61)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Servicio/Modulos/D14/ControlYAuditoriaGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D14/ModuloControlYAuditoria.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaAuditoria.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaAuditoriaViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D14/ServicioVerificarBitacoraYDocumentosPruebas.cs` · **crea**

## Interfaz afectada

`PantallaAuditoria`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- SEPS-2025-0174 Art. 53: bitácora inalterable

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-118/CA-n")]`.

- **CA-1.** Cuando se completa el flujo principal, entonces: Resultado de integridad para el informe de auditoría.
- **CA-2.** Idempotencia de consulta/verificación de solo lectura: repetir la verificación sobre la misma bitácora o documento devuelve deterministamente el mismo dictamen de integridad sin escribir filas ni invocar `YaProcesado`.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Inmutable», 1 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioVerificarBitacoraYDocumentos` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ControlYAuditoriaGrpc.cs`, que solo traduce el mensaje y llama a `ServicioVerificarBitacoraYDocumentos`, y su registro en `ModuloControlYAuditoria.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaAuditoriaViewModel` implementa `IPantalla` de U-01 con el permiso `d14.verificar_bitacora_y_documentos`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-40, SCRUM-61
