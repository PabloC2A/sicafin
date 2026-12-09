using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using ClosedXML.Excel;
using ClosedXML.Graphics;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Identidad;


namespace SICAFIN.Infraestructura.Reportes;

/// <summary>
/// Exportador documental en modo headless para servidor (<c>QuestPDF</c> y <c>ClosedXML</c>) con
/// aislamiento de concurrencia mediante <see cref="SemaphoreSlim"/> y fuentes embebidas <c>Inter</c>
/// (<c>ADR-033</c>, <c>SCRUM-147</c>).
/// </summary>
public sealed class ExportadorReporte : IExportadorReporte, IDisposable
{
    private const string NombreCajaPorDefecto = "Caja de Ahorro y Comunal";
    private const string FamiliaFuenteEmbebida = "Inter";
    private const string PrefijoRecursoFuente = "SICAFIN.Infraestructura.Reportes.fonts.";
    private const string FuenteRegularRecurso = PrefijoRecursoFuente + "Inter-Regular.ttf";

    private static readonly string[] RecursosFuentes =
    [
        PrefijoRecursoFuente + "Inter-Thin.ttf",
        PrefijoRecursoFuente + "Inter-Light.ttf",
        FuenteRegularRecurso,
        PrefijoRecursoFuente + "Inter-Medium.ttf",
        PrefijoRecursoFuente + "Inter-SemiBold.ttf",
        PrefijoRecursoFuente + "Inter-Bold.ttf",
    ];

    private static readonly Lock BloqueoFuentes = new();
    private static bool _fuentesInicializadas;

    private readonly SemaphoreSlim _semaforo;
    private readonly TimeSpan _timeout;
    private readonly string _nombreCaja;
    private readonly TimeProvider _reloj;
    private bool _liberado;

    /// <summary>
    /// Inicializa el exportador con control de concurrencia y el nombre de la institución para encabezados.
    /// </summary>
    /// <param name="maxExportacionesSimultaneas">Cantidad máxima de exportaciones concurrentes permitidas.</param>
    /// <param name="timeoutEspera">Tiempo máximo de espera para adquirir un cupo de exportación.</param>
    /// <param name="nombreCaja">Nombre de la caja mostrado en la cabecera de los documentos.</param>
    /// <param name="reloj">Proveedor de reloj determinista (<c>ADR-036</c>).</param>
    public ExportadorReporte(
        int maxExportacionesSimultaneas = 2,
        TimeSpan? timeoutEspera = null,
        string? nombreCaja = null,
        TimeProvider? reloj = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExportacionesSimultaneas);
        if (timeoutEspera is { } espera && espera < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeoutEspera), "El tiempo de espera no puede ser negativo.");
        }

        _semaforo = new SemaphoreSlim(maxExportacionesSimultaneas, maxExportacionesSimultaneas);
        _timeout = timeoutEspera ?? TimeSpan.FromSeconds(5);
        _nombreCaja = string.IsNullOrWhiteSpace(nombreCaja) ? NombreCajaPorDefecto : nombreCaja.Trim();
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <inheritdoc />
    public async Task<Resultado<ArchivoSalida>> GenerarArchivo(
        TablaReporte tabla,
        FormatoSalida formato,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_liberado, this);
        ArgumentNullException.ThrowIfNull(tabla);

        using var buffer = new MemoryStream();
        var metadatos = await ExportarEnFlujo(tabla, formato, buffer, ct).ConfigureAwait(false);
        if (metadatos.EsFallo)
        {
            return metadatos.Error;
        }

        return new ArchivoSalida(
            metadatos.Valor.NombreArchivo,
            metadatos.Valor.TipoContenido,
            buffer.ToArray(),
            metadatos.Valor.HuellaSha256);
    }

    /// <inheritdoc />
    public async Task<Resultado<MetadatosArchivoSalida>> ExportarEnFlujo(
        TablaReporte tabla,
        FormatoSalida formato,
        Stream destino,
        CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_liberado, this);
        ArgumentNullException.ThrowIfNull(tabla);
        ArgumentNullException.ThrowIfNull(destino);

        if (!destino.CanWrite)
        {
            return Error.Funcional("E-REP-DESTINO", "El flujo de destino no admite escritura.");
        }

        if (tabla.Columnas.Count == 0)
        {
            return Error.Funcional("E-REP-SIN-COLUMNAS", "El reporte no contiene columnas definidas para exportar.");
        }

        if (formato is not (FormatoSalida.Pdf or FormatoSalida.Excel))
        {
            return Error.Funcional("E-REP-FORMATO", "El formato de exportación solicitado no es válido.");
        }

        var adquirido = await _semaforo.WaitAsync(_timeout, ct).ConfigureAwait(false);
        if (!adquirido)
        {
            return Error.Funcional(
                "E-REP-OCUPADO",
                "El servidor alcanzó el límite máximo de exportaciones simultáneas; intente nuevamente en unos momentos.");
        }

        try
        {
            AsegurarFuentesInicializadas();
            var generadoUtc = _reloj.GetUtcNow();

            return await Task.Run(async () =>
            {
                ct.ThrowIfCancellationRequested();

                long tamanoBytes;
                string huellaSha256;

                if (destino.CanSeek)
                {
                    var posicionInicial = destino.Position;
                    EscribirDocumento(tabla, formato, destino, generadoUtc);
                    tamanoBytes = destino.Position - posicionInicial;
                    destino.Position = posicionInicial;
                    huellaSha256 = await CalcularHuellaAsync(destino, tamanoBytes, ct).ConfigureAwait(false);
                }
                else
                {
                    using var temporal = new MemoryStream();
                    EscribirDocumento(tabla, formato, temporal, generadoUtc);
                    tamanoBytes = temporal.Length;
                    temporal.Position = 0;
                    huellaSha256 = await CalcularHuellaAsync(temporal, tamanoBytes, ct).ConfigureAwait(false);
                    temporal.Position = 0;
                    await temporal.CopyToAsync(destino, ct).ConfigureAwait(false);
                }

                var extension = formato == FormatoSalida.Pdf ? "pdf" : "xlsx";
                var tipoContenido = formato == FormatoSalida.Pdf
                    ? "application/pdf"
                    : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                var nombreArchivo = ConstruirNombreArchivo(tabla, extension);

                return Resultado<MetadatosArchivoSalida>.Exito(
                    new MetadatosArchivoSalida(nombreArchivo, tipoContenido, tamanoBytes, huellaSha256));
            }, ct).ConfigureAwait(false);
        }
        finally
        {
            _semaforo.Release();
        }
    }

    /// <inheritdoc />
    public Task<Resultado> Imprimir(TablaReporte tabla, string impresora, CancellationToken ct = default)
    {
        ObjectDisposedException.ThrowIf(_liberado, this);
        ArgumentNullException.ThrowIfNull(tabla);

        return Task.FromResult(Resultado.Fallo(Error.Funcional(
            "E-REP-IMPRESION-CLIENTE",
            "La impresión directa se ejecuta únicamente desde el cliente de escritorio.")));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_liberado)
        {
            return;
        }

        _semaforo.Dispose();
        _liberado = true;
    }

    private static void AsegurarFuentesInicializadas()
    {
        if (_fuentesInicializadas)
        {
            return;
        }

        lock (BloqueoFuentes)
        {
            if (_fuentesInicializadas)
            {
                return;
            }

            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = false;

            var ensamblado = typeof(ExportadorReporte).Assembly;

            foreach (var recurso in RecursosFuentes)
            {
                using var flujoQuest = ensamblado.GetManifestResourceStream(recurso)
                    ?? throw new InvalidOperationException($"No se encontró la fuente embebida '{recurso}'.");
                FontManager.RegisterFontFromStream(flujoQuest);
            }

            using var fuenteBase = ensamblado.GetManifestResourceStream(FuenteRegularRecurso)
                ?? throw new InvalidOperationException($"No se encontró la fuente embebida '{FuenteRegularRecurso}'.");
            var adicionales = new List<Stream>(RecursosFuentes.Length - 1);
            try
            {
                foreach (var recurso in RecursosFuentes)
                {
                    if (string.Equals(recurso, FuenteRegularRecurso, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var flujo = ensamblado.GetManifestResourceStream(recurso)
                        ?? throw new InvalidOperationException($"No se encontró la fuente embebida '{recurso}'.");
                    adicionales.Add(flujo);
                }

                LoadOptions.DefaultGraphicEngine = DefaultGraphicEngine.CreateOnlyWithFonts(fuenteBase, [.. adicionales]);
            }
            finally
            {
                foreach (var flujo in adicionales)
                {
                    flujo.Dispose();
                }
            }

            _fuentesInicializadas = true;
        }
    }

    private void EscribirDocumento(
        TablaReporte tabla,
        FormatoSalida formato,
        Stream destino,
        DateTimeOffset generadoUtc)
    {
        if (formato == FormatoSalida.Pdf)
        {
            GenerarPdf(tabla, destino, generadoUtc);
            return;
        }

        GenerarExcel(tabla, destino, generadoUtc);
    }

    private void GenerarPdf(TablaReporte tabla, Stream destino, DateTimeOffset generadoUtc)
    {
        var corteTexto = tabla.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var generadoTexto = generadoUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        Document.Create(contenedor =>
        {
            contenedor.Page(pagina =>
            {
                pagina.Size(tabla.Columnas.Count > 6 ? PageSizes.A4.Landscape() : PageSizes.A4);
                pagina.Margin(1.5f, Unit.Centimetre);
                pagina.DefaultTextStyle(t => t.FontFamily(FamiliaFuenteEmbebida).FontSize(9));

                pagina.Header().Column(col =>
                {
                    col.Item().Row(fila =>
                    {
                        fila.RelativeItem().Column(info =>
                        {
                            info.Item().Text(_nombreCaja).Bold().FontSize(13);
                            info.Item().Text(tabla.Titulo).SemiBold().FontSize(11);
                            info.Item().Text($"Fecha de corte: {corteTexto}").FontSize(9);
                            info.Item().Text($"Generado (UTC): {generadoTexto}").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });

                        if (tabla.EsPreliminar)
                        {
                            fila.ConstantItem(110).AlignRight().AlignTop()
                                .Border(1).BorderColor(Colors.Red.Darken2)
                                .PaddingHorizontal(8).PaddingVertical(4)
                                .Text("PRELIMINAR").Bold().FontSize(10).FontColor(Colors.Red.Darken2);
                        }
                    });

                    col.Item().PaddingTop(6).LineHorizontal(0.75f).LineColor(Colors.Grey.Medium);
                });

                pagina.Content().PaddingVertical(10).Column(cuerpo =>
                {
                    cuerpo.Item().Table(tablaPdf =>
                    {
                        tablaPdf.ColumnsDefinition(cols =>
                        {
                            foreach (var _ in tabla.Columnas)
                            {
                                cols.RelativeColumn();
                            }
                        });

                        tablaPdf.Header(encabezado =>
                        {
                            foreach (var columna in tabla.Columnas)
                            {
                                encabezado.Cell()
                                    .Background(Colors.Grey.Lighten3)
                                    .BorderBottom(1).BorderColor(Colors.Grey.Medium)
                                    .Padding(4)
                                    .Text(columna.Etiqueta).SemiBold().FontSize(8.5f);
                            }
                        });

                        if (tabla.Filas.Count == 0)
                        {
                            tablaPdf.Cell().ColumnSpan((uint)tabla.Columnas.Count)
                                .Padding(8)
                                .Text("Sin registros al corte seleccionado.")
                                .Italic().FontColor(Colors.Grey.Darken1);
                        }
                        else
                        {
                            foreach (var fila in tabla.Filas)
                            {
                                foreach (var columna in tabla.Columnas)
                                {
                                    fila.TryGetValue(columna.Nombre, out var valor);
                                    var texto = PresentarReporte.FormatearCeldaTexto(valor);
                                    var celda = tablaPdf.Cell()
                                        .BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2)
                                        .PaddingHorizontal(4).PaddingVertical(3);

                                    if (EsValorNumerico(valor))
                                    {
                                        celda.AlignRight().Text(texto);
                                    }
                                    else
                                    {
                                        celda.Text(texto);
                                    }
                                }
                            }
                        }
                    });

                    cuerpo.Item().PaddingTop(28).ShowEntire().Row(firmas =>
                    {
                        firmas.RelativeItem().PaddingRight(20).Column(f1 =>
                        {
                            f1.Item().PaddingTop(18).LineHorizontal(0.75f).LineColor(Colors.Black);
                            f1.Item().PaddingTop(4).AlignCenter().Text("Representante Legal").SemiBold();
                        });

                        firmas.RelativeItem().PaddingLeft(20).Column(f2 =>
                        {
                            f2.Item().PaddingTop(18).LineHorizontal(0.75f).LineColor(Colors.Black);
                            f2.Item().PaddingTop(4).AlignCenter().Text("Contador").SemiBold();
                        });
                    });
                });

                pagina.Footer().AlignRight().Text(txt =>
                {
                    txt.Span("Página ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    txt.CurrentPageNumber().FontSize(8).FontColor(Colors.Grey.Darken1);
                    txt.Span(" de ").FontSize(8).FontColor(Colors.Grey.Darken1);
                    txt.TotalPages().FontSize(8).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf(destino);
    }

    private void GenerarExcel(TablaReporte tabla, Stream destino, DateTimeOffset generadoUtc)
    {
        var corteTexto = tabla.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var generadoTexto = generadoUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

        using var libro = new XLWorkbook();
        libro.Style.Font.FontName = FamiliaFuenteEmbebida;
        libro.Style.Font.FontSize = 10;

        var hoja = libro.Worksheets.Add(SanitizarNombreHoja(tabla.Titulo));

        hoja.Cell(1, 1).Value = _nombreCaja;
        hoja.Cell(1, 1).Style.Font.Bold = true;
        hoja.Cell(1, 1).Style.Font.FontSize = 13;

        hoja.Cell(2, 1).Value = tabla.Titulo;
        hoja.Cell(2, 1).Style.Font.Bold = true;
        hoja.Cell(2, 1).Style.Font.FontSize = 11;

        hoja.Cell(3, 1).Value = $"Fecha de corte: {corteTexto}";
        hoja.Cell(4, 1).Value = $"Generado (UTC): {generadoTexto}";

        if (tabla.EsPreliminar)
        {
            var celdaPreliminar = hoja.Cell(5, 1);
            celdaPreliminar.Value = "PRELIMINAR";
            celdaPreliminar.Style.Font.Bold = true;
            celdaPreliminar.Style.Font.FontColor = XLColor.DarkRed;
        }

        const int filaEncabezado = 7;
        for (var c = 0; c < tabla.Columnas.Count; c++)
        {
            var celda = hoja.Cell(filaEncabezado, c + 1);
            celda.Value = tabla.Columnas[c].Etiqueta;
            celda.Style.Font.Bold = true;
            celda.Style.Fill.BackgroundColor = XLColor.LightGray;
            celda.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
        }

        var filaActual = filaEncabezado + 1;
        foreach (var fila in tabla.Filas)
        {
            for (var c = 0; c < tabla.Columnas.Count; c++)
            {
                fila.TryGetValue(tabla.Columnas[c].Nombre, out var valor);
                EscribirCeldaExcel(hoja.Cell(filaActual, c + 1), valor);
            }

            filaActual++;
        }

        var filaFirmas = Math.Max(filaActual + 2, filaEncabezado + 3);
        var colContador = tabla.Columnas.Count >= 3 ? 3 : Math.Min(2, tabla.Columnas.Count);
        if (colContador == 1 && tabla.Columnas.Count > 1)
        {
            colContador = 2;
        }

        hoja.Cell(filaFirmas, 1).Value = "______________________________";
        hoja.Cell(filaFirmas + 1, 1).Value = "Representante Legal";
        hoja.Cell(filaFirmas + 1, 1).Style.Font.Bold = true;

        var colFirmaContador = colContador == 1 ? 2 : colContador;
        hoja.Cell(filaFirmas, colFirmaContador).Value = "______________________________";
        hoja.Cell(filaFirmas + 1, colFirmaContador).Value = "Contador";
        hoja.Cell(filaFirmas + 1, colFirmaContador).Style.Font.Bold = true;

        hoja.Columns(1, Math.Max(tabla.Columnas.Count, colFirmaContador)).AdjustToContents();
        libro.SaveAs(destino);
    }

    private static void EscribirCeldaExcel(IXLCell celda, object? valor)
    {
        switch (valor)
        {
            case null:
                celda.Value = Blank.Value;
                break;
            case Dinero dinero:
                celda.Value = dinero.ADolares();
                celda.Style.NumberFormat.Format = "#,##0.00";
                break;
            case Tasa tasa:
                celda.Value = tasa.APorcentaje();
                celda.Style.NumberFormat.Format = "0.0000";
                break;
            case decimal montoDecimal:
                celda.Value = montoDecimal;
                celda.Style.NumberFormat.Format = "#,##0.00";
                break;
            case long enteroLargo:
                celda.Value = enteroLargo;
                celda.Style.NumberFormat.Format = "#,##0";
                break;
            case int entero:
                celda.Value = entero;
                celda.Style.NumberFormat.Format = "#,##0";
                break;
            case bool booleano:
                celda.Value = booleano ? "Sí" : "No";
                break;
            case DateOnly fecha:
                celda.Value = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                break;
            case DateTimeOffset fechaHoraUtc:
                celda.Value = fechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                break;
            default:
                celda.Value = Convert.ToString(valor, CultureInfo.InvariantCulture) ?? string.Empty;
                break;
        }
    }

    private static bool EsValorNumerico(object? valor) =>
        valor is Dinero or Tasa or decimal or long or int;

    private static async Task<string> CalcularHuellaAsync(Stream flujo, long longitudEsperada, CancellationToken ct)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[65536];
        long restante = longitudEsperada;

        while (restante > 0)
        {
            var porLeer = (int)Math.Min(buffer.Length, restante);
            var leidos = await flujo.ReadAsync(buffer.AsMemory(0, porLeer), ct).ConfigureAwait(false);
            if (leidos == 0)
            {
                break;
            }

            sha.AppendData(buffer.AsSpan(0, leidos));
            restante -= leidos;
        }

        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    private static string ConstruirNombreArchivo(TablaReporte tabla, string extension)
    {
        var baseNombre = SanitizarSlugArchivo(tabla.Titulo);
        var corte = tabla.FechaCorte.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        return $"{baseNombre}_{corte}.{extension}";
    }

    private static string SanitizarSlugArchivo(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        var guionPendiente = false;

        foreach (var ch in texto.Trim().ToLowerInvariant())
        {
            var normalizado = ch switch
            {
                'á' => 'a',
                'é' => 'e',
                'í' => 'i',
                'ó' => 'o',
                'ú' or 'ü' => 'u',
                'ñ' => 'n',
                _ => ch,
            };

            if (char.IsAsciiLetterOrDigit(normalizado))
            {
                if (guionPendiente && sb.Length > 0)
                {
                    sb.Append('-');
                }

                sb.Append(normalizado);
                guionPendiente = false;
            }
            else if (sb.Length > 0)
            {
                guionPendiente = true;
            }
        }

        return sb.Length > 0 ? sb.ToString() : "reporte";
    }

    private static string SanitizarNombreHoja(string titulo)
    {
        var invalidos = new[] { ':', '\\', '/', '?', '*', '[', ']' };
        var limpio = new string(titulo.Trim().Where(c => !invalidos.Contains(c)).ToArray());
        if (string.IsNullOrWhiteSpace(limpio))
        {
            return "Reporte";
        }

        return limpio.Length <= 31 ? limpio : limpio[..31];
    }
}
