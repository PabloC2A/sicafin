---
name: sicafin-questpdf
description: "Trigger: QuestPDF, PDF, IDocument, Document.Create, FontManager, DocumentOperation, GeneratePdf, paginación, tablas PDF, reportes PDF. Enseña cuándo, dónde y cómo usar QuestPDF 2026.9.2 en C# 14/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, implementa y revisa generación y post-procesamiento de documentos PDF en C# 14 / .NET 10 con **QuestPDF 2026.9.2** (`net10.0`). Fuentes: XML docs compilados de `QuestPDF 2026.9.2` (`Settings`, `Document`, `ElementExtensions`, `FontManager`, `DocumentOperation`).

## Hard Rules

- **Configurar `QuestPDF.Settings.License` una sola vez al arrancar** antes de generar cualquier PDF (`LicenseType.Community` si corresponde por licencia; verificar elegibilidad legal antes de producción).
- **Registrar fuentes explícitamente con `FontManager` y validar glifos**: desactivar dependencia implícita de fuentes del sistema (`Settings.UseSystemFonts` / `Settings.ThrowOnMissingFontFamilies = true` / `Settings.ThrowOnMissingTextGlyphs = true`) y registrar fuentes embebidas (`RegisterFontFromStream` / `RegisterFontFromEmbeddedResource` / `RegisterFontFromFile`) para obtener PDFs 100 % reproducibles entre Windows, Linux y CI.
- **Separar modelo de datos del diseño (`IDocument`)**: el documento recibe un DTO inmutable ya calculado; nunca ejecutar SQL, llamadas HTTP ni lógica de negocio dentro de `Compose(IDocumentContainer)`.
- **Controlar la paginación explícitamente**: usar `ShowEntire()` para bloques que no deben partirse, `EnsureSpace(altura)` antes de títulos/secciones, `PreventPageBreak()` en filas críticas, `Header().Repeat()` / `Table.Header(...)` para repetir encabezados en tablas multipágina y `ShowOnce()`/`SkipOnce()` para portadas.
- **Usar `DocumentOperation` para post-procesar PDFs** (unir `MergeFile`, recortar `TakePages`, marcas de agua `OverlayFile`/`UnderlayFile`, adjuntos `AddAttachment`, cifrar `Encrypt`, linealizar `Linearize`) sin agregar una segunda librería PDF.
- **Activar `Settings.EnableDetailedLayoutErrors = true` en desarrollo/pruebas** para diagnosticar `DocumentLayoutException` (elementos infinitos o sin espacio suficiente).
- **Cuándo SÍ vs cuándo NO usar QuestPDF**: usar para reportes estructurados, comprobantes, estados financieros, tablas multipágina y actas donde importa tipografía exacta y paginación determinista; **no usar** para editar formularios AcroForm interactivos complejos ni convertir HTML/CSS arbitrario (para HTML usar Chromium/Playwright).

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo completo de `Settings`, `FontManager`, `ElementExtensions`, `Table`, `DocumentOperation`, patrones C# 14 y antipatrones | `references/api-y-patrones.md` |

## Execution Steps

1. Confirmar que el documento es un PDF estructurado/tabular (si es hoja editable para análisis usar ClosedXML; si es HTML arbitrario no usar QuestPDF).
2. Configurar `Settings.License` y registrar fuentes con `FontManager` al inicio del proceso.
3. Implementar `IDocument` recibiendo un modelo inmutable; definir `Page`, `Header`, `Content` (tablas/columnas) y `Footer` con numeración `CurrentPageNumber`/`TotalPages`.
4. Probar generando bytes (`GeneratePdf()`) y verificando cabecera `%PDF-`, tamaño > 0 y ausencia de `DocumentLayoutException` con datos extremos (textos largos, tablas de >100 filas).

## Output Contract

Documento `IDocument` desacoplado en C# 14 con fuentes registradas, control explícito de paginación y prueba real que valida la generación sin errores de layout.

## References

- `references/api-y-patrones.md`
