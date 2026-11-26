# SCRUM-105 · CU-D10.2 Consultar indicadores

| | |
|---|---|
| Ciclo de vida | DRAFT |
| Estado | **Vigente** |
| Caso de uso | CU-D10.2 Consultar indicadores · módulo D10 Reportes e indicadores |
| Actor | Contador |
| Sprint · puntos · prioridad | V2 (fuera de los sprints de la V1) · 3 · Medium |
| Permiso | `d10.consultar_indicadores` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero consultar indicadores.

**Resultado esperado:** Indicadores mostrados; no se guardan.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El contador elige la fecha de corte.
2. El sistema calcula cada indicador con su numerador y denominador.
3. El sistema muestra los indicadores y marca los que pasan su umbral.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.2 Consultar indicadores` · fragmentos: break, loop
- Clases: Indicador (páginas: Aplicación · Reportes e indicadores | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: Indicador.calcular, ServicioConsultarIndicadores.consultarIndicadores, ServicioConsultarIndicadores.definirIndicador
- Tablas físicas: `rep_indicador`

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-58)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioConsultarIndicadores.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/Indicador.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/Repositorios/ReportesEIndicadores/IndicadorRepositorio.cs` (SQL con Dapper de `rep_indicador`) · **crea**
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/IndicadorPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioConsultarIndicadoresPruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Indicadores calculados al pedirlos

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-105/CA-n")]`.

- **CA-1.** Cuando se completa el flujo principal, entonces: Indicadores mostrados; no se guardan.
- **CA-2.** Flujo 1a: El contador define un indicador nuevo con su fórmula y su umbral, y termina.
- **CA-3.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-4.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Disparadores de la base que protegen esta unidad

`U-02` clasifica cada disparador de esta lista según `ADR-034`: los de clase I (integridad genérica) y II (integridad específica) permanecen en la base como segundo candado, y la regla de clase II se expresa también en el dominio. Para cada disparador de clase III (decisión de negocio), esta unidad implanta la regla en el dominio, demuestra su equivalencia y retira el disparador en el mismo cambio controlado de esquema; hasta entonces el disparador sigue protegiendo el flujo. Las pruebas de dominio cubren cada regla sin base y las pruebas del servicio provocan al menos un rechazo de cada disparador que permanece, verificando su código `E-…`.

- Además, reglas genéricas: 3 de «Bitácora encadenada», 1 de «Sin borrado».

## Restricciones técnicas y normativas

- **N-08:** Indicadores de liquidez sin límite regulatorio para cajas. *En el código:* Obligatorio: el indicador se calcula y se muestra; no bloquea.

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConsultarIndicadores` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConsultarIndicadores`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.consultar_indicadores`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-58
