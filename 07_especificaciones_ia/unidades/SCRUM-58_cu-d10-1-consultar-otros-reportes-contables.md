# SCRUM-58 · CU-D10.1 Consultar otros reportes contables

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Caso de uso | CU-D10.1 Consultar otros reportes contables · módulo D10 Reportes e indicadores |
| Actor | Contador |
| Sprint · puntos · prioridad | 5 · 2 · High |
| Permiso | `d10.consultar_otros_reportes_contables` · Contador=E · Estación de contabilidad |

## Objetivo

Como contador, quiero consultar otros reportes contables.

**Resultado esperado:** Reporte visto en vista previa y, si se pidió, impreso o exportado; no se guarda.

**Precondición:** —

**Flujo principal (de la ficha):**

1. El contador elige el reporte (diario general, saldos de cuentas, flujo de efectivo, presupuesto o plan de cuentas), la fecha o el rango.
2. El sistema consulta la vista del reporte sobre los asientos aprobados.
3. El sistema muestra la vista previa del reporte.
4. El contador elige imprimir o exportar a PDF o Excel.
5. El sistema imprime o genera el archivo; no guarda el reporte.

## Qué leer antes de escribir código

- Ficha: `01_diagramas/A_requisitos_y_dominio/diagramas-casos-uso-caja-ahorro.drawio › D10 Reportes e indicadores`
- Secuencia: `01_diagramas/C_comportamiento/diagramas-secuencia-caja-ahorro.drawio › SD-D10.1 Consultar otros reportes contables` · comunes: SD-C4 · fragmentos: alt
- Clases: ArchivoSalida (páginas: Aplicación · Reportes e indicadores | Reportes e indicadores)
- Operaciones que debe tener el código, con la firma del diagrama de clases: IConsultasContables.diarioGeneral, IConsultasContables.flujoEfectivo, IConsultasContables.planDeCuentas, IConsultasContables.presupuestoContraReal, IConsultasContables.saldosAlCorte, IExportadorReporte.generarArchivo, IExportadorReporte.imprimir, ServicioConsultarOtrosReportesContables.consultarReporte, ServicioConsultarOtrosReportesContables.presentarReporte
- Tablas físicas: —

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `src/SICAFIN.Contratos/D10/ReportesEIndicadores.proto` (solo los mensajes de este caso de uso) · **crea**

**Backend Developer**

- `src/SICAFIN.Aplicacion/D10/ServicioConsultarOtrosReportesContables.cs` · **crea**
- `src/SICAFIN.Dominio/ReportesEIndicadores/ArchivoSalida.cs` · **crea**
- `src/SICAFIN.Infraestructura.Datos/ConsultasContables.cs` (implementación de IConsultasContables, si aún no existe) · **crea**
- `src/SICAFIN.Infraestructura.Reportes/ExportadorReporte.cs` (implementación de IExportadorReporte, si aún no existe) · **extiende** (la crea SCRUM-147)
- `src/SICAFIN.Servicio/Modulos/D10/ReportesEIndicadoresGrpc.cs` (solo los métodos de este caso de uso) · **crea**
- `src/SICAFIN.Servicio/Modulos/D10/ModuloReportesEIndicadores.cs` (solo el registro de este caso de uso) · **crea**
- `tests/SICAFIN.Pruebas/Dominio/ReportesEIndicadores/ArchivoSalidaPruebas.cs` · **crea**

**Frontend Developer**

- `src/SICAFIN.Escritorio/Pantallas/PantallaReportes.axaml(.cs)` (solo la parte de este caso de uso) · **crea**
- `src/SICAFIN.Escritorio/Pantallas/PantallaReportesViewModel.cs` (solo la parte de este caso de uso) · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/D10/ServicioConsultarOtrosReportesContablesPruebas.cs` · **crea**

## Interfaz afectada

`PantallaReportes`, en Estación de contabilidad. La unidad especifica datos, reglas y comportamiento. El Frontend la construye contra el contrato con el sistema de diseño por defecto (controles, tipografía y tema de FluentAvalonia); los ajustes visuales posteriores se aplican sin alterar el comportamiento (DEC-78).

## Fuera de alcance

Lo que no figura en los criterios de aceptación.

## Normativa y reglas relacionadas

Reglas normativas parametrizables aplicables a la unidad (véase `00_gobernanza/VERIFICACION_NORMATIVA.md`).

- Reportes operativos: vistas sobre los asientos aprobados
- Vista previa antes de imprimir o exportar

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-58/CA-n")]`.

- **CA-1.** Cuando se completa el flujo principal, entonces: Reporte visto en vista previa y, si se pidió, impreso o exportado; no se guarda.
- **CA-2.** Un comando repetido con el mismo identificador devuelve el resultado original y no duplica nada.
- **CA-3.** La bitácora queda encadenada después de la operación (`v_aud_cadena_rota` vacía).

## Trabajo por rol

1. **Software Architect.** Contrato: mensajes del comando o la consulta y su respuesta, con el identificador del comando. Se integra primero, porque los demás roles dependen de él.
2. En paralelo, con el contrato integrado:
   - **Backend Developer.** Dominio: las operaciones de las clases listadas, con sus invariantes y sus pruebas de dominio sin base. Aplicación: `ServicioConsultarOtrosReportesContables` como una unidad de trabajo (`BEGIN IMMEDIATE … COMMIT`) que sigue el orden de la secuencia. Persistencia: el repositorio de cada raíz de agregado de la lista (`Repositorios/`, SQL directo con Dapper según `ADR-035`) implementa su puerto de `SICAFIN.Aplicacion/Puertos/` y trabaja sobre la `UnidadDeTrabajo` de U-01; las vistas se consultan con `ConsultaSql`. Servicio: el método gRPC del caso de uso en `ReportesEIndicadoresGrpc.cs`, que solo traduce el mensaje y llama a `ServicioConsultarOtrosReportesContables`, y su registro en `ModuloReportesEIndicadores.cs` (U-01 descubre los módulos; no se toca `Program.cs` ni `RegistroServicios.cs`).
   - **QA Engineer.** Pruebas de aceptación contra una copia temporal de `caja-inicial.db`, una o más por criterio. Se escriben desde esta especificación, no desde el código, y deben fallar antes de que exista el servicio.
   - **Frontend Developer.** Pantalla contra el contrato, con el servicio simulado y los controles, la tipografía y el tema por defecto de FluentAvalonia. `PantallaReportesViewModel` implementa `IPantalla` de U-01 con el permiso `d10.consultar_otros_reportes_contables`, y así entra en el menú sin tocar `MainWindow`. La maqueta afina después el diseño visual y no bloquea esta unidad (DEC-78).
3. **Integración.** La validación integral (`dotnet build -warnaserror` y `dotnet test`) pasa completa con el trabajo integrado de todos los roles. Revisa el Software Architect y aprueba el Product Owner.

## Depende de o invoca

U-01, SCRUM-147
