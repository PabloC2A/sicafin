# SCRUM-146 · CU-D10.7 Consultar reportes contables básicos

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D10.7 Consultar reportes contables básicos · módulo D10 Reportes e indicadores |
| Actor | Contador |
| Sprint · puntos · prioridad | 9 · 5 · Highest |
| Permiso | `d10.consultar_reportes_contables_basicos` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero consultar reportes contables básicos.

**Resultado esperado:** Reporte visto en vista previa y, si se pidió, impreso o exportado al corte pedido; no se guarda. Las firmas se estampan a mano sobre la impresión o el PDF.

**Precondición:** Plan de cuentas con asientos aprobados.

**Flujo principal (de la ficha):**

1. El contador elige el reporte (balance general, estado de resultados, balance de comprobación o mayor general), la fecha de corte y el nivel de detalle; en el mayor general puede acotar la cuenta y la fecha de inicio.
2. El sistema consulta los asientos aprobados hasta el corte y arma el reporte.
3. El sistema comprueba los totales de control y muestra la vista previa; si el período del corte sigue abierto, la marca como preliminar.
4. El contador elige imprimir o exportar a PDF o Excel.
5. El sistema imprime o genera el archivo con las líneas de firma del representante legal y del contador; no guarda el reporte.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.7 Consultar reportes contables básicos` · comunes: SD-C4 · fragmentos: alt, break
- Escenarios de arquitectura: SC-3, SC-6
- Clases: ArchivoSalida, TablaReporte (páginas: Aplicación · Reportes e indicadores | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IConsultasContables.balanceComprobacion, IConsultasContables.balanceGeneral, IConsultasContables.estadoResultados, IConsultasContables.mayorGeneral, IExportadorReporte.generarArchivo, IExportadorReporte.imprimir, ServicioConsultarReportesContablesBasicos.consultarReporteBasico, ServicioConsultarReportesContablesBasicos.presentarReporte, TablaReporte.cuadra
- Tablas físicas: —

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **extiende** (la crea SCRUM-58)

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioConsultarReportesContablesBasicos.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/ArchivoSalida.cs` · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Dominio/ReportesEIndicadores/TablaReporte.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ConsultasContables.cs` (implementación de IConsultasContables, si aún no existe) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Infraestructura.Reportes/ExportadorReporte.cs` (implementación de IExportadorReporte, si aún no existe) · **extiende** (la crea SCRUM-147)
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ArchivoSalidaPruebas.cs` · **extiende** (la crea SCRUM-58)
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/TablaReportePruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **extiende** (la crea SCRUM-58)

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioConsultarReportesContablesBasicosPruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Reportes siempre al corte pedido; no se guardan
- Balance general: activo = pasivo + patrimonio + resultado del ejercicio
- Balance de comprobación: suma del debe = suma del haber
- Estado de resultados: del inicio del ejercicio al corte, sin el asiento de cierre
- Mayor general: saldo inicial + movimientos = saldo final
- Nivel de detalle: cada cuenta de grupo suma las subcuentas que cuelgan de ella
- Firmas manuales del representante legal y del contador; la firma digital queda fuera de la V1
- El estado firmado e inmutable de un período cerrado sigue siendo CU-D10.3

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-146/CA-n")]`.

- **CA-1.** Dado: Plan de cuentas con asientos aprobados. Cuando se completa el flujo principal, entonces: Reporte visto en vista previa y, si se pidió, impreso o exportado al corte pedido; no se guarda. Las firmas se estampan a mano sobre la impresión o el PDF.
- **CA-2.** Flujo 1a: La fecha de corte es posterior a hoy: el sistema la rechaza y termina.
- **CA-3.** Flujo 3a: El reporte no cuadra con sus totales de control: el sistema muestra la advertencia y termina; no se imprime ni se exporta.
- **CA-4.** Idempotencia de consulta de solo lectura: repetir la consulta al mismo corte devuelve deterministamente el mismo reporte sin escribir filas ni invocar `YaProcesado` (aplica `v_con_saldo_cuenta_corte` excluyendo asientos `CIERRE` y `v_con_flujo_efectivo`).
- **CA-5.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConsultarReportesContablesBasicos` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConsultarReportesContablesBasicos`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.consultar_reportes_contables_basicos`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-58, SCRUM-147
