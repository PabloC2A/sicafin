---
name: sicafin-closedxml
description: "Trigger: ClosedXML, Excel, xlsx, XLWorkbook, IXLWorksheet, IXLCell, IXLTable, XLCellValue, hoja de cálculo, exportar Excel. Enseña cuándo, dónde y cómo usar ClosedXML 0.105.1 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, escribe y revisa generación y lectura de libros Excel `.xlsx` en C# 14 / .NET 10 con **ClosedXML 0.105.1** (`netstandard2.1`, sobre OpenXML). Fuentes: XML docs compilados de `ClosedXML 0.105.1` (`XLWorkbook`, `IXLWorksheet`, `IXLCell`, `IXLTable`, 2064 miembros, 0 obsoletos).

## Hard Rules

- **Usar `XLCellValue` tipado (`0.100`+ / `0.105.1`)**, nunca asignar `object` sin tipo ni parsear strings con cultura local: escribir tipos nativos (`int`, `long`, `double`, `decimal` convertido a `double` solo en la celda Excel con `NumberFormat`, `DateTime`, `bool`, `string`, `Blank.Value`) y leer con `GetValue<T>()`, `TryGetValue<T>(out T)`, `GetString()`, `GetDouble()`, `GetDateTime()`, `GetBoolean()`.
- **Siempre envolver `XLWorkbook` en `using`**: libera streams ZIP/OpenXML subyacentes. Para exportar por red/gRPC escribir a `MemoryStream` con `wb.SaveAs(ms)` y devolver `ms.ToArray()`.
- **Proteger contra inyección de fórmulas Excel (CSV/XLSX Formula Injection)**: cualquier texto ingresado por usuario que empiece con `=`, `+`, `-`, `@`, `\t` o `\r` debe escribirse como texto plano (`cell.SetValue(texto)` en ClosedXML 0.105 ya lo trata como texto y **no** como fórmula, pero nunca asignarlo a `cell.FormulaA1`).
- **Usar `InsertTable(...)` o `InsertData(...)` para volúmenes tabulares** en vez de formatear celda por celda en bucles internos: reduce drásticamente asignaciones y tiempo de CPU.
- **No llamar `AdjustToContents()` sobre decenas de miles de filas sin fuente disponible**: mide texto con el motor gráfico (lento y sensible a fuentes del SO); para reportes grandes fijar anchos explícitos (`ws.Column(i).Width = ...`) o limitar `AdjustToContents(minRow, maxRow, minWidth, maxWidth)`.
- **Recalcular fórmulas explícitamente si leés valores calculados** (`wb.RecalculateAllFormulas()` o `ws.Evaluate(...)`): ClosedXML no ejecuta Excel al guardar, solo evalúa cuando se lo pedís.
- **Cuándo SÍ vs cuándo NO usar ClosedXML**: usar para reportes analíticos editables `.xlsx`, plantillas con fórmulas/tablas y lectura de hojas estructuradas de tamaño pequeño/mediano (<100k filas); **no usar** para exportar millones de filas en streaming (usar OpenXML `OpenXmlWriter` o CSV) ni para documentos inmutables de presentación/firma (usar QuestPDF).

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo de `XLWorkbook`, `IXLWorksheet`, `IXLCell`, `IXLTable`, lectura segura, estilos, fórmulas y antipatrones en C# 14 | `references/api-y-patrones.md` |

## Execution Steps

1. Confirmar que el usuario necesita `.xlsx` editable/tabular (si es documento final imprimible usar QuestPDF; si supera ~100k filas evaluar CSV/OpenXML streaming).
2. Construir el libro dentro de `using var wb = new XLWorkbook()`, insertar datos tipados con `InsertTable`/`InsertData` o celdas con `NumberFormat.Format`.
3. Fijar anchos de columna explícitos o acotar `AdjustToContents`, congelar encabezados (`SheetView.FreezeRows(1)`) y guardar en `MemoryStream` o ruta.
4. Verificar en prueba reabriendo el stream con `new XLWorkbook(ms)` y leyendo encabezados, tipos y valores con `TryGetValue<T>`.

## Output Contract

Código mínimo en C# 14 usando la API tipada de ClosedXML 0.105.1, protegido contra inyección de fórmulas y verificado releyendo el `.xlsx` generado.

## References

- `references/api-y-patrones.md`
