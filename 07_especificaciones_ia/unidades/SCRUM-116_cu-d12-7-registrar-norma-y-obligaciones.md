# SCRUM-116 · CU-D12.7 Registrar norma y obligaciones

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D12.7 Registrar norma y obligaciones · módulo D12 Normas y parámetros |
| Actor | Representante legal |
| Sprint · puntos · prioridad | 13 · 5 · Medium |
| Permiso | `d12.registrar_norma_y_obligaciones` · Representante legal=E · Estación de gerencia y crédito |

## Objetivo

Como representante legal, quiero registrar norma y obligaciones.

**Resultado esperado:** Norma, artículos, conflictos y obligaciones registrados.

**Precondición:** Norma publicada en el Registro Oficial o por el ente.

**Flujo principal (de la ficha):**

1. El representante registra la norma con sus artículos y las obligaciones de reporte que crea.
2. El sistema registra la norma y cada artículo con su estado de vigencia y su ámbito de aplicación: norma expresa de cajas, integración desde el sector financiero popular y solidario o supletorio.
3. Si contradice a otra norma, el sistema registra el conflicto y propone cuál prevalece por jerarquía; entre normas del mismo nivel decide una persona.
4. El sistema registra cada obligación de reporte con su periodicidad y plazo.
5. El sistema confirma el registro.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D12 Normas y parámetros`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D12.7 Registrar norma y obligaciones` · fragmentos: loop, opt
- Clases: ArticuloNorma, ConflictoNormativo, Norma, ObligacionReporte (páginas: Aplicación · Normas y parámetros | Regulación y límites | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: ArticuloNorma.derogar, Norma.prevaleceSobre, ServicioRegistrarNormaYObligaciones.registrarNorma
- Tablas físicas: `reg_articulo_norma`, `reg_conflicto_normativo`, `reg_norma`, `rep_obligacion_reporte`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D12/NormasYParametros.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-38)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D12/ServicioRegistrarNormaYObligaciones.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/ArticuloNorma.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/ConflictoNormativo.cs` · **crea**
- `src/SICAFIN.Dominio/RegulacionYLimites/Norma.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/ObligacionReporte.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/ArticuloNormaRepositorio.cs` (SQL con Dapper de `reg_articulo_norma`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/ConflictoNormativoRepositorio.cs` (SQL con Dapper de `reg_conflicto_normativo`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/RegulacionYLimites/NormaRepositorio.cs` (SQL con Dapper de `reg_norma`) · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/ObligacionReporteRepositorio.cs` (SQL con Dapper de `rep_obligacion_reporte`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D12/NormasYParametrosGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Servicio/Modulos/D12/ModuloNormasYParametros.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-38)
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ArticuloNormaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/ConflictoNormativoPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/RegulacionYLimites/NormaPruebas.cs` · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ObligacionReportePruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativa.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)
- `src/SICAFIN.Escritorio/Pantallas/PantallaNormativaViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-38)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D12/ServicioRegistrarNormaYObligacionesPruebas.cs` · **crea**

## Interfaz afectada

`PantallaNormativa`, en Estación de gerencia y crédito. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Constitución Art. 425
- Las obligaciones se cargan a medida que el ente las publica
- Orden de integración normativa: norma de cajas, después normas del sector financiero popular y solidario por integración y, solo como supletorio general, el Código Civil; el ámbito de cada artículo lo registra la persona que carga la norma
- Un artículo derogado no fundamenta un parámetro nuevo

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-116/CA-n")]`.

- **CA-1.** Dado: Norma publicada en el Registro Oficial o por el ente. Cuando se completa el flujo principal, entonces: Norma, artículos, conflictos y obligaciones registrados.
- **CA-2.** Flujo 2a: La norma deroga un artículo registrado: el sistema registra la derogación con su fecha y la norma derogatoria, si el artículo ya no fundamenta parámetros vigentes; si los fundamenta, pide cerrar antes su vigencia.
- **CA-3.** Cada rechazo de los disparadores de la lista siguiente llega al usuario como error funcional con código (SCRUM-81), nunca como texto SQL.
- **CA-4.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- `trg_reg_articulo_norma__derogar_sin_parametros`: cierre antes la vigencia de los parametros que fundamenta (DEC-65)
- Además, reglas genéricas: 12 de «Bitácora encadenada», 1 de «Cierre de vigencia», 1 de «Inmutable», 4 de «Sin borrado», 1 de «Versión inmutable», 1 de «Vigencias sin solape».

## Restricciones técnicas y normativas

- **N-01:** Conflictos 1 a 6 y 9 (plazo fijo para socios, RESU, ROS, NO ROS, conservación PLA, formulario de licitud, destino de excedentes). *En el código:* Obligatorio, con la regla que prevalece en cada conflicto.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioRegistrarNormaYObligaciones` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `NormasYParametrosGrpc.cs`, que solo traduce el mensaje y llama a `ServicioRegistrarNormaYObligaciones`, y su registro en `ModuloNormasYParametros.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaNormativaViewModel` implementa `IPantalla` de U-01 con el permiso `d12.registrar_norma_y_obligaciones`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-38
