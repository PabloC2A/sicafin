# SCRUM-68 · CU-D5.2 Completar expediente de crédito

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D5.2 Completar expediente de crédito · módulo D5 Originación de crédito |
| Actor | Oficial de crédito (secundarios: Socio) |
| Sprint · puntos · prioridad | 7 · 3 · High |
| Permiso | `d5.completar_expediente_de_credito` · Oficial de crédito=E, Participantes externos (sin sesión)=Socio · Estación de gerencia y crédito |

## Objetivo

Como oficial de crédito, quiero completar expediente de crédito.

**Resultado esperado:** Expediente con el documento; la lista de faltantes al día.

**Precondición:** Solicitud INGRESADA.

**Flujo principal (de la ficha):**

1. El oficial adjunta cada documento que entrega el socio.
2. El sistema archiva el documento con su huella.
3. El sistema agrega el documento al expediente.
4. El sistema muestra los documentos que faltan.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D5 Originación de crédito`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D5.2 Completar expediente de crédito`
- Máquina de estados: ES-04 (ES-04 Solicitud de crédito)
- Actividad: AC-02 (AC-02 Conceder un crédito)
- Clases: ArchivoDigital, DocumentoCredito, ExpedienteCredito, SolicitudCredito (páginas: Aplicación · Originación de crédito | Originación de crédito | Tipos compartidos)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ExpedienteCredito.faltantes, ServicioCompletarExpedienteDeCredito.adjuntarDocumento, SolicitudCredito.adjuntarDocumento
- Tablas físicas: `cmp_archivo_digital`, `cre_documento_credito`, `cre_expediente_credito`, `cre_requisito_documental`, `cre_solicitud_credito`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D5/OriginacionDeCredito.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D5/ServicioCompletarExpedienteDeCredito.cs` · **crea**
- `src/SICAFIN.Dominio/TiposCompartidos/ArchivoDigital.cs` · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Dominio/OriginacionDeCredito/DocumentoCredito.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/ExpedienteCredito.cs` · **crea**
- `src/SICAFIN.Dominio/OriginacionDeCredito/SolicitudCredito.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/TiposCompartidos/ArchivoDigitalRepositorio.cs` (SQL con Dapper de `cmp_archivo_digital`) · **extiende** (la crea SCRUM-40)
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/DocumentoCreditoRepositorio.cs` (SQL con Dapper de `cre_documento_credito`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/ExpedienteCreditoRepositorio.cs` (SQL con Dapper de `cre_expediente_credito`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/OriginacionDeCredito/SolicitudCreditoRepositorio.cs` (SQL con Dapper de `cre_solicitud_credito`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D5/OriginacionDeCreditoGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D5/ModuloOriginacionDeCredito.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/TiposCompartidos/ArchivoDigitalPruebas.cs` · **extiende** (la crea SCRUM-40)
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/DocumentoCreditoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/ExpedienteCreditoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/OriginacionDeCredito/SolicitudCreditoPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaCredito.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaCreditoViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D5/ServicioCompletarExpedienteDeCreditoPruebas.cs` · **crea**

## Interfaz afectada

`PantallaCredito`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Requisitos documentales del producto

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-68/CA-n")]`.

- **CA-1.** Dado: Solicitud INGRESADA. Cuando se completa el flujo principal, entonces: Expediente con el documento; la lista de faltantes al día.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 15 de «Bitácora encadenada», 3 de «Inmutable», 4 de «Sin borrado».

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioCompletarExpedienteDeCredito` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `OriginacionDeCreditoGrpc.cs`, que solo traduce el mensaje y llama a `ServicioCompletarExpedienteDeCredito`, y su registro en `ModuloOriginacionDeCredito.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaCreditoViewModel` implementa `IPantalla` de U-01 con el permiso `d5.completar_expediente_de_credito`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-40
