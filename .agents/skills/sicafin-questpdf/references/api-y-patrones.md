# API y patrones de QuestPDF 2026.9.2 en C# 14

Catálogo verificado contra `QuestPDF 2026.9.2` (`lib/net10.0/QuestPDF.xml`, 661 miembros, 0 obsoletos).

## 1. Dónde SÍ y dónde NO usar QuestPDF

- **SÍ**: comprobantes, facturas, estados de cuenta, reportes contables/financieros multipágina, tablas con encabezados repetidos, certificados con sellos/QR y fusión/cifrado de PDFs (`DocumentOperation`).
- **NO**: llenar o leer formularios AcroForm interactivos, extraer texto de PDFs arbitrarios de terceros, ni renderizar HTML/CSS libre.

## 2. Configuración global (`QuestPDF.Settings` — 8 propiedades verificadas)

| Propiedad | Uso recomendado |
|---|---|
| `License` | Obligatoria antes de generar (`LicenseType.Community` / comercial). |
| `UseSystemFonts` | `false` si querés determinismo absoluto con fuentes embebidas. |
| `FontDiscoveryPath` | Carpeta adicional donde buscar `.ttf`/`.otf`. |
| `ThrowOnMissingFontFamilies` | `true` en CI/pruebas para detectar fuentes faltantes en vez de fallback silencioso. |
| `ThrowOnMissingTextGlyphs` | `true` para detectar caracteres sin glifo (evita cuadros `□` en producción). |
| `EnableCaching` | `true` por defecto; mejora rendimiento en documentos repetitivos. |
| `EnableDetailedLayoutErrors` | `true` en dev/tests para ver el árbol exacto cuando falla el layout. |
| `TemporaryStoragePath` | Ruta temporal para documentos muy grandes. |

## 3. Registro de fuentes (`QuestPDF.Drawing.FontManager` — 7 métodos)

`RegisterFontFromFile`, `RegisterFontFromStream`, `RegisterFontFromBinaryData`, `RegisterFontFromEmbeddedResource`, `RegisterFontsFromDirectory`, `GetRegisteredFonts`, `GetSystemFonts`.

Registrar una sola vez en un inicializador estático o al arrancar el servicio (thread-safe al inicio, evitar re-registrar por request).

## 4. Control de layout y paginación (`ElementExtensions` — 23 métodos)

- **Paginación**: `ShowEntire()`, `PreventPageBreak()`, `EnsureSpace(float)`, `PageBreak()`, `StopPaging()`, `ShowOnce()`, `SkipOnce()`, `Repeat()`.
- **Visibilidad y escala**: `ShowIf(bool)`, `ScaleToFit()`, `AspectRatio(float)`, `Unconstrained()`, `ZIndex(int)`.
- **Rendimiento y navegación**: `Lazy(...)`, `LazyWithCache(...)`, `Section(string)`, `SectionLink(string)`, `Hyperlink(string)`, `CaptureContentPosition(...)`.
- **Estilo**: `DefaultTextStyle(...)`, `Container()`, `Element(...)`, `Placeholder()`.

## 5. Patrón `IDocument` limpio en C# 14

```csharp
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

public sealed class ReporteEstadoCuenta(EstadoCuentaDto datos) : IDocument
{
    public DocumentMetadata GetMetadata() => new()
    {
        Title = $"Estado de cuenta {datos.NumeroCuenta}",
        Author = datos.Entidad,
    };

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(1.5f, Unit.Centimetre);
            page.DefaultTextStyle(x => x.FontFamily("Inter").FontSize(9));

            page.Header().Column(col =>
            {
                col.Item().Text(datos.Entidad).Bold().FontSize(13);
                col.Item().Text($"Cuenta: {datos.NumeroCuenta} · Corte: {datos.FechaCorte:yyyy-MM-dd}");
            });

            page.Content().PaddingVertical(8).Table(table =>
            {
                table.ColumnsDefinition(cols =>
                {
                    cols.ConstantColumn(70);
                    cols.RelativeColumn(3);
                    cols.RelativeColumn(1);
                });

                table.Header(h =>
                {
                    h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Fecha").Bold();
                    h.Cell().Background(Colors.Grey.Lighten3).Padding(4).Text("Concepto").Bold();
                    h.Cell().Background(Colors.Grey.Lighten3).Padding(4).AlignRight().Text("Monto").Bold();
                });

                foreach (var mov in datos.Movimientos)
                {
                    table.Cell().BorderBottom(0.5f).Padding(3).Text($"{mov.Fecha:yyyy-MM-dd}");
                    table.Cell().BorderBottom(0.5f).Padding(3).Text(mov.Concepto);
                    table.Cell().BorderBottom(0.5f).Padding(3).AlignRight().Text($"{mov.Monto:N2}");
                }
            });

            page.Footer().AlignRight().Text(txt =>
            {
                txt.Span("Página ");
                txt.CurrentPageNumber();
                txt.Span(" de ");
                txt.TotalPages();
            });
        });
    }
}
```

## 6. Post-procesamiento PDF (`DocumentOperation` — 12 métodos)

`LoadFile`, `MergeFile`, `TakePages`, `OverlayFile`, `UnderlayFile`, `AddAttachment`, `ExtendMetadata`, `Encrypt`, `Decrypt`, `RemoveRestrictions`, `Linearize`, `Save`.

```csharp
DocumentOperation
    .LoadFile(rutaPrincipal)
    .MergeFile(rutaAnexo)
    .Linearize()
    .Save(rutaFinal);
```

## 7. Antipatrones a evitar

- **Poner `ShowEntire()` sobre una tabla completa multipágina**: si supera 1 página lanza `DocumentLayoutException` por ciclo infinito de paginación. Aplicarlo solo a bloques acotados (firmas, resúmenes, filas).
- **Usar `GeneratePdf()` en hilos UI**: ejecutar en segundo plano o en el servidor de reportes.
- **Olvidar `ThrowOnMissingTextGlyphs = true`**: deja silenciosamente cuadrados vacíos cuando aparecen tildes, `ñ` o símbolos especiales en otra máquina.
