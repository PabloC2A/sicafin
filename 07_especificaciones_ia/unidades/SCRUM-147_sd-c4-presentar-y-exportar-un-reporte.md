# SCRUM-147 · SD-C4 Presentar y exportar un reporte

| | |
|---|---|
| Ciclo de vida | APPROVED |
| Estado | **Vigente** |
| Tipo | Tarea técnica |
| Sprint · puntos · prioridad | 4 · 3 · Highest |

## Objetivo

Después de la vista previa estructurada gratuita en `SICAFIN.Escritorio`, el reporte se imprime localmente en impresora USB/LAN desde el cliente o se exporta a PDF/Excel generado en **`SICAFIN.Servicio`** (`SICAFIN.Infraestructura.Reportes`, modo *headless*); el archivo no se persiste en base y sale con las líneas de firma manual del representante legal y del contador. La generación documental implementa `IExportadorReporte` y el transporte usa `.proto` con *streaming* de servidor o límite de mensaje configurado (`>= 32 MB`, sin tope por defecto de 4 MB).

> Librerías decididas (`ADR-033` y `00_gobernanza/LICENCIAS_TERCEROS.md`): PDF con `QuestPDF` (edición Community bajo licencia 3.0 verificada al arranque, `Settings.UseSystemFonts = false` y carpeta embebida `fonts/` con fuentes redistribuibles `Inter` / `Noto Sans` bajo `SIL OFL 1.1`, nunca fuentes propietarias de Windows u Office) y Excel con `ClosedXML` (`LoadOptions.DefaultGraphicEngine = DefaultGraphicEngine.CreateOnlyWithFonts(...)` con flujo de fuente embebido; ningún proyecto puede referenciar `SixLabors.*` directamente, regla verificada en compilación y pruebas de arquitectura). Solo las referencia `SICAFIN.Infraestructura.Reportes` dentro de `SICAFIN.Servicio`; `SICAFIN.Escritorio` usa exclusivamente controles gratuitos de Avalonia (`MIT`) y FluentAvalonia (`MIT`), sin productos comerciales de Avalonia Accelerate/Pro, y abre/imprime los binarios recibidos mediante el visor o cola de impresión del sistema operativo. El rol arquitecto agrega `QuestPDF` y `ClosedXML` en `Directory.Packages.props` con versión fija, la referencia en `SICAFIN.Infraestructura.Reportes.csproj` y los `packages.lock.json` heredados (`dotnet restore --use-lock-file`), para que `dotnet restore --locked-mode` pase.

## Archivos permitidos por rol

Cada rol crea o modifica solo los archivos de su lista; así varios agentes trabajan la misma unidad en paralelo sin pisarse. Cualquier otro archivo necesita aprobación (ver «Preguntar antes» en la especificación general). «Crea»: esta unidad es la primera del plan que usa el archivo. «Extiende»: el archivo ya existe y esta unidad le agrega solo lo suyo, con el rol indicado, sin cambiar lo que hizo la otra (regla de propiedad, especificación general, sección 10).

**Software Architect**

- `Directory.Packages.props` (solo `QuestPDF` y `ClosedXML`, con versión fija; ADR-033) · **extiende** (la crea U-00)
- `src/SICAFIN.Contratos/Comun/Reportes.proto` (contrato de vista previa y exportación/streaming gRPC `> 4 MB`) · **crea**
- `src/SICAFIN.Infraestructura.Reportes/SICAFIN.Infraestructura.Reportes.csproj` (solo la referencia a `QuestPDF` y `ClosedXML`) · **extiende** (la crea U-00)
- `src/SICAFIN.Infraestructura.Reportes/packages.lock.json` · **extiende** (la crea U-00)
- `src/SICAFIN.Escritorio/packages.lock.json` (dependencias transitivas) · **extiende** (la crea U-00)
- `src/SICAFIN.Servicio/packages.lock.json` (dependencias transitivas) · **extiende** (la crea U-00)
- `tests/SICAFIN.Pruebas/packages.lock.json` (dependencias transitivas) · **extiende** (la crea U-00)

**Backend Developer**

- `src/SICAFIN.Infraestructura.Reportes/ExportadorReporte.cs` · **crea**
- `src/SICAFIN.Aplicacion/Comun/PresentarReporte.cs` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ReportesGrpc.cs` · **crea**
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs` (solo el registro de `IExportadorReporte`, `PresentarReporte` y `ReportesGrpc`) · **extiende** (la crea U-01)

**Frontend Developer**

- `src/SICAFIN.Escritorio/Comun/VistaPreviaReporte.axaml(.cs)` (vista previa tabular gratuita en pantalla y acciones locales de descarga/impresión OS, sin Avalonia Pro) · **crea**
- `src/SICAFIN.Escritorio/Comun/VistaPreviaReporteViewModel.cs` · **crea**

**QA Engineer**

- `tests/SICAFIN.Pruebas/Comun/PresentarReportePruebas.cs` · **crea**

## Criterios de aceptación

Cada criterio tiene al menos una prueba con `[Trait("Criterio", "SCRUM-147/CA-n")]`.

- **CA-1.** Exportar en servidor a PDF (`QuestPDF` headless) y a Excel (`ClosedXML` headless) e imprimir desde la estación cliente producen exactamente las mismas filas y totales que la vista previa tabular. El envío gRPC soporta archivos mayores a `4 MB` mediante *streaming* o límite explícito (`>= 32 MB`) sin desbordar el canal.
- **CA-2.** Cada archivo lleva el nombre de la caja, el título, el corte, la marca PRELIMINAR si el período sigue abierto, la fecha de generación y las líneas de firma del representante legal y del contador.
- **CA-3.** El Excel conserva los importes como números (sin texto) y las sumas se pueden recalcular.
- **CA-4.** La impresión en impresora USB/A4 se ejecuta estrictamente desde `SICAFIN.Escritorio` (nunca desde `SICAFIN.Servicio`); ante fallo de impresora o escritura de archivo en cliente, el sistema avisa al usuario y deja la vista previa abierta.
- **CA-5 (Aislamiento de la reportería · `DISENO_DE_SISTEMA.md` §6).** `SICAFIN.Infraestructura.Reportes` limita con un `SemaphoreSlim` la generación simultánea de PDF y Excel (2 por defecto, configurable); una exportación que excede el límite espera o se rechaza con su código, y una prueba con exportaciones simultáneas comprueba que una operación de ventanilla concurrente mantiene su espera de bloqueo bajo `500 ms`.

## Depende de o invoca

U-01, U-00
