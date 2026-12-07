# API y patrones de ClosedXML 0.105.1 en C# 14

Catálogo verificado contra `ClosedXML 0.105.1` (`lib/netstandard2.1/ClosedXML.xml`, 2064 miembros, 0 obsoletos).

## 1. Dónde SÍ y dónde NO usar ClosedXML

- **SÍ**: reportes financieros/operativos en `.xlsx` con formato de moneda, fechas, filtros automáticos, tablas estructuradas (`IXLTable`), múltiples hojas, fórmulas y lectura de archivos subidos por usuarios.
- **NO**: exportación masiva de >200k–1M filas (ClosedXML mantiene todo el DOM en memoria RAM), archivos `.xls` binarios antiguos (solo soporta OpenXML `.xlsx`/`.xlsm`), ni documentos oficiales no editables (usar QuestPDF).

## 2. Métodos clave verificados en 0.105.1

- **`XLWorkbook`**: `Worksheets.Add(nombre)`, `Worksheet(nombre)`, `Save()`, `SaveAs(ruta | stream)`, `RecalculateAllFormulas()`, `DefinedName(...)`, `TryGetTable(...)`, `EvaluateExpr(...)`, `Search(...)`.
- **`IXLWorksheet`**: `Cell(fila, col)`, `Range(r1, c1, r2, c2)`, `Row(n)`, `Column(n)`, `FirstRowUsed()`, `LastRowUsed()`, `FirstColumnUsed()`, `LastColumnUsed()`, `Table(nombre)`, `Evaluate(expr)`, `RecalculateAllFormulas()`, `CollapseRows`/`ExpandRows`, `CopyTo(...)`, `Delete()`.
- **`IXLCell`**: `SetValue(...)` / `Value = ...`, `GetValue<T>()`, `TryGetValue<T>(out T)`, `GetString()`, `GetText()`, `GetDouble()`, `GetDateTime()`, `GetBoolean()`, `GetTimeSpan()`, `GetFormattedString()`, `InsertData(...)`, `InsertTable(...)`, `CreateDataValidation()`, `CreateHyperlink()`, `CreateRichText()`, `CreateComment()`, `InvalidateFormula()`, `Clear(...)`.
- **`IXLTable`**: `AppendData(...)`, `ReplaceData(...)`, `Resize(...)`, `Field(nombre)`, `AsNativeDataTable()`, `Clear(...)`.

## 3. Patrón de escritura eficiente y tipada en C# 14

```csharp
using ClosedXML.Excel;

public static byte[] ExportarMovimientos(string titulo, IReadOnlyList<MovimientoFila> filas)
{
    using var wb = new XLWorkbook();
    var ws = wb.Worksheets.Add("Movimientos");

    ws.Cell(1, 1).Value = titulo;
    ws.Cell(1, 1).Style.Font.Bold = true;

    // InsertTable crea encabezados, autofiltro y estilo de tabla en una sola operación
    var tabla = ws.Cell(3, 1).InsertTable(filas, "TblMovimientos", createTable: true);
    tabla.Theme = XLTableTheme.TableStyleMedium2;

    // Formato por columna (no celda por celda)
    ws.Column(1).Style.DateFormat.Format = "yyyy-MM-dd";
    ws.Column(3).Style.NumberFormat.Format = "#,##0.00";

    // Anchos explícitos: rápido y 100 % determinista sin depender de fuentes del SO
    ws.Column(1).Width = 14;
    ws.Column(2).Width = 42;
    ws.Column(3).Width = 16;
    ws.SheetView.FreezeRows(3);

    using var ms = new MemoryStream();
    wb.SaveAs(ms);
    return ms.ToArray();
}
```

## 4. Patrón de lectura segura con `RangeUsed` y `TryGetValue<T>`

```csharp
using ClosedXML.Excel;

public static IReadOnlyList<(string Codigo, decimal Monto)> LeerCatalogo(Stream archivoXlsx)
{
    using var wb = new XLWorkbook(archivoXlsx);
    var ws = wb.Worksheets.First();
    var rango = ws.RangeUsed();
    if (rango is null)
    {
        return [];
    }

    var resultado = new List<(string, decimal)>();
    foreach (var fila in rango.RowsUsed().Skip(1))
    {
        var codigo = fila.Cell(1).GetString().Trim();
        if (string.IsNullOrEmpty(codigo)) continue;

        if (!fila.Cell(2).TryGetValue<double>(out var montoDouble))
        {
            throw new FormatException($"Monto inválido en fila {fila.RowNumber()}.");
        }

        resultado.Add((codigo, Convert.ToDecimal(montoDouble)));
    }

    return resultado;
}
```

## 5. Antipatrones a evitar

- **Formatear `cell.Style.*` dentro de un bucle de 50,000 filas**: aplicar estilos sobre `ws.Column(c).Style` o `ws.Range(...)` en bloque.
- **Usar `AdjustToContents()` sin límites en servidores headless Linux/Windows**: depende de fuentes instaladas (SixLabors.Fonts) y puede multiplicar 10x el tiempo de exportación.
- **Asignar texto de usuario a `cell.FormulaA1`**: riesgo de ejecución de fórmulas arbitrarias al abrir en Excel; asignar siempre a `cell.Value` / `cell.SetValue(...)`.
- **Dejar nombres de hoja >31 caracteres o con `\ / ? * [ ] :`**: Excel rechaza el archivo o ClosedXML lanza `ArgumentException`.
