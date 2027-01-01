using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SICAFIN.Contratos.Reportes;

namespace SICAFIN.Escritorio.Controles.Graficos;

/// <summary>Gráfico nativo profesional con ejes, gradientes, etiquetas y paleta SICAFIN.</summary>
public sealed class VisualGraficoNativo : Control
{
    public static readonly StyledProperty<SerieTableroDatos?> SerieProperty =
        AvaloniaProperty.Register<VisualGraficoNativo, SerieTableroDatos?>(nameof(Serie));
    public static readonly StyledProperty<ModoGraficoNativo> ModoProperty =
        AvaloniaProperty.Register<VisualGraficoNativo, ModoGraficoNativo>(nameof(Modo));
    public static readonly StyledProperty<IBrush?> AcentoProperty =
        AvaloniaProperty.Register<VisualGraficoNativo, IBrush?>(nameof(Acento));

    internal static readonly Color ColorMarino = Color.Parse("#1B4965");
    internal static readonly Color ColorVerdeAgua = Color.Parse("#2A9D8F");
    internal static readonly Color ColorLima = Color.Parse("#84CC16");
    internal static readonly Color ColorCeleste = Color.Parse("#38BDF8");
    internal static readonly Color ColorAmbar = Color.Parse("#F59E0B");
    internal static readonly Color ColorIndigo = Color.Parse("#6366F1");
    internal static readonly Color ColorTurquesa = Color.Parse("#5DC1B9");

    internal static readonly Color[] PaletaColores =
    [
        ColorMarino, ColorVerdeAgua, ColorLima, ColorCeleste, ColorAmbar, ColorIndigo,
    ];

    internal static readonly IBrush[] PaletaPinceles = PaletaColores
        .Select(static c => (IBrush)new ImmutableSolidColorBrush(c))
        .ToArray();

    private static readonly IBrush[] DegradadosBarras = PaletaColores
        .Select(static c => (IBrush)new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(c, 0),
                new GradientStop(Color.FromArgb(190, c.R, c.G, c.B), 1),
            ],
        })
        .ToArray();

    private static readonly IBrush PincelMarino = new ImmutableSolidColorBrush(ColorMarino);
    private static readonly IBrush PincelVerdeAgua = new ImmutableSolidColorBrush(ColorVerdeAgua);
    private static readonly IBrush PincelTurquesa = new ImmutableSolidColorBrush(ColorTurquesa);
    private static readonly IBrush PincelBlanco = Brushes.White;
    private static readonly IBrush PincelFondoPista = new ImmutableSolidColorBrush(Color.Parse("#E2E8F0"));
    private static readonly IBrush PincelEtiqueta = new ImmutableSolidColorBrush(Color.Parse("#546A76"));
    private static readonly IBrush PincelTextoFuerte = new ImmutableSolidColorBrush(Color.Parse("#123042"));
    private static readonly IPen LapizRejilla = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#E2E8F0")), 1);
    private static readonly IPen LapizEje = new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#CBD5E1")), 1);
    private static readonly IPen LapizLineaPrincipal = new ImmutablePen((IImmutableBrush?)PincelVerdeAgua, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IPen LapizLineaNeto = new ImmutablePen((IImmutableBrush?)PincelMarino, 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IPen LapizBordePunto = new ImmutablePen((IImmutableBrush?)PincelVerdeAgua, 2.2);
    private static readonly IPen LapizBordeNeto = new ImmutablePen((IImmutableBrush?)PincelMarino, 2);
    private static readonly IPen LapizAnilloVacio = new ImmutablePen((IImmutableBrush?)PincelFondoPista, 16);
    private static readonly Typeface FuenteBase = new(FontFamily.Default);
    private static readonly Typeface FuenteSemiBold = new(FontFamily.Default, weight: FontWeight.SemiBold);

    private static readonly IBrush DegradadoLinea = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Color.Parse("#4D5DC1B9"), 0),
            new GradientStop(Color.Parse("#055DC1B9"), 1),
        ],
    };

    public SerieTableroDatos? Serie { get => GetValue(SerieProperty); set => SetValue(SerieProperty, value); }
    public ModoGraficoNativo Modo { get => GetValue(ModoProperty); set => SetValue(ModoProperty, value); }
    public IBrush? Acento { get => GetValue(AcentoProperty); set => SetValue(AcentoProperty, value); }

    static VisualGraficoNativo() => AffectsRender<VisualGraficoNativo>(SerieProperty, ModoProperty, AcentoProperty);

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var rect = new Rect(Bounds.Size);
        if (rect.Width < 16 || rect.Height < 16 || Serie is null || Serie.Puntos.Count == 0
            || Serie.Puntos.All(static x => x.Valor == 0 && x.ValorSecundario == 0 && x.ValorTerciario == 0))
        {
            DibujarVacio(context, rect);
            return;
        }

        switch (Modo)
        {
            case ModoGraficoNativo.Dona: DibujarDona(context, rect); break;
            case ModoGraficoNativo.Linea: DibujarLinea(context, rect); break;
            case ModoGraficoNativo.Comparativo: DibujarComparativo(context, rect); break;
            default: DibujarBarras(context, rect); break;
        }
    }

    internal static string FormatearValor(long valor, string unidad) => unidad switch
    {
        "USD" => "$ " + (valor / 100m).ToString("N2", CultureInfo.InvariantCulture),
        "BPS" => (valor / 100m).ToString("N2", CultureInfo.InvariantCulture) + " %",
        "DIAS" => valor.ToString("N0", CultureInfo.InvariantCulture) + " días",
        _ => valor.ToString("N0", CultureInfo.InvariantCulture),
    };

    internal static string AbreviarEje(long valor, string unidad)
    {
        if (unidad == "USD")
        {
            var dolares = valor / 100m;
            var abs = Math.Abs(dolares);
            if (abs >= 1_000_000m)
            {
                return "$ " + (dolares / 1_000_000m).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            }
            if (abs >= 1_000m)
            {
                return "$ " + (dolares / 1_000m).ToString("0.#", CultureInfo.InvariantCulture) + "k";
            }
            return "$ " + dolares.ToString("0", CultureInfo.InvariantCulture);
        }

        if (unidad == "BPS")
        {
            return (valor / 100m).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        var n = Math.Abs((decimal)valor);
        return n >= 1_000_000m
            ? (valor / 1_000_000m).ToString("0.#", CultureInfo.InvariantCulture) + "M"
            : n >= 1_000m
                ? (valor / 1_000m).ToString("0.#", CultureInfo.InvariantCulture) + "k"
                : valor.ToString("N0", CultureInfo.InvariantCulture);
    }

    internal static string FormatearEtiquetaEjeX(string raw)
    {
        if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            return fecha.ToString("d MMM", CultureInfo.GetCultureInfo("es-EC"));
        }
        if (raw.Length == 7 && raw[4] == '-'
            && DateOnly.TryParseExact(raw + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var mes))
        {
            return mes.ToString("MMM yy", CultureInfo.GetCultureInfo("es-EC"));
        }
        return raw.Length > 12 ? raw[..11] + "…" : raw;
    }

    private static FormattedText Texto(string contenido, double tamano, IBrush brush, bool negrita = false) =>
        new(contenido, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            negrita ? FuenteSemiBold : FuenteBase, tamano, brush);

    private static void DibujarVacio(DrawingContext context, Rect rect)
    {
        var radio = Math.Min(34, Math.Min(rect.Width, rect.Height) / 3.4);
        var centro = new Point(rect.Width / 2, rect.Height / 2 - 8);
        context.DrawEllipse(null, LapizAnilloVacio, centro, radio, radio);
        var guion = Texto("—", 18, PincelEtiqueta, negrita: true);
        context.DrawText(guion, new Point(centro.X - guion.Width / 2, centro.Y - guion.Height / 2));
    }

    private static Rect AreaPlot(Rect rect, double izq = 58, double der = 18, double arr = 30, double aba = 28) =>
        new(izq, arr, Math.Max(10, rect.Width - izq - der), Math.Max(10, rect.Height - arr - aba));

    private static void DibujarRejillaY(DrawingContext context, Rect area, long maximo, string unidad)
    {
        const int lineas = 4;
        for (var i = 0; i <= lineas; i++)
        {
            var fraccion = (double)i / lineas;
            var y = area.Bottom - area.Height * fraccion;
            context.DrawLine(i == 0 ? LapizEje : LapizRejilla, new Point(area.Left, y), new Point(area.Right, y));
            var valorNivel = (long)Math.Round(maximo * fraccion);
            var ft = Texto(AbreviarEje(valorNivel, unidad), 10.5, PincelEtiqueta);
            context.DrawText(ft, new Point(Math.Max(0, area.Left - ft.Width - 8), y - ft.Height / 2));
        }
    }

    private static void DibujarEtiquetasX(DrawingContext context, Rect area, IReadOnlyList<PuntoTableroDatos> puntos, bool centrarEnBanda)
    {
        var maxVisibles = Math.Max(2, (int)(area.Width / 64));
        var paso = Math.Max(1, (int)Math.Ceiling((double)puntos.Count / maxVisibles));
        for (var i = 0; i < puntos.Count; i++)
        {
            if (i % paso != 0 && i != puntos.Count - 1)
            {
                continue;
            }
            var ft = Texto(FormatearEtiquetaEjeX(puntos[i].Etiqueta), 10.5, PincelEtiqueta);
            var x = centrarEnBanda
                ? area.Left + (i + 0.5) * area.Width / Math.Max(1, puntos.Count)
                : puntos.Count < 2
                    ? area.Center.X
                    : area.Left + area.Width * i / (puntos.Count - 1d);
            context.DrawText(ft, new Point(Math.Clamp(x - ft.Width / 2, 0, Math.Max(0, area.Right - ft.Width)), area.Bottom + 7));
        }
    }

    private void DibujarLinea(DrawingContext context, Rect rect)
    {
        var serie = Serie;
        if (serie is null || serie.Puntos.Count == 0)
        {
            return;
        }
        var puntos = serie.Puntos;
        var area = AreaPlot(rect, izq: 62, der: 18, arr: 34, aba: 28);
        var maxRaw = Math.Max(1L, puntos.Max(static x => Math.Max(0L, x.Valor)));
        var maximo = CalcularTopeRedondeado(maxRaw);
        DibujarRejillaY(context, area, maximo, serie.Unidad);
        DibujarEtiquetasX(context, area, puntos, centrarEnBanda: false);

        var coords = new Point[puntos.Count];
        for (var i = 0; i < puntos.Count; i++)
        {
            var x = puntos.Count < 2 ? area.Center.X : area.Left + area.Width * i / (puntos.Count - 1d);
            var y = area.Bottom - area.Height * Math.Clamp((double)Math.Max(0L, puntos[i].Valor) / maximo, 0, 1);
            coords[i] = new Point(x, y);
        }

        if (coords.Length >= 2)
        {
            var areaGeom = new StreamGeometry();
            var lineaGeom = new StreamGeometry();
            using (var gArea = areaGeom.Open())
            using (var gLin = lineaGeom.Open())
            {
                gArea.BeginFigure(new Point(coords[0].X, area.Bottom), true);
                gArea.LineTo(coords[0]);
                gLin.BeginFigure(coords[0], false);
                for (var i = 1; i < coords.Length; i++)
                {
                    gArea.LineTo(coords[i]);
                    gLin.LineTo(coords[i]);
                }
                gArea.LineTo(new Point(coords[^1].X, area.Bottom));
                gArea.EndFigure(true);
                gLin.EndFigure(false);
            }
            context.DrawGeometry(DegradadoLinea, null, areaGeom);
            context.DrawGeometry(null, LapizLineaPrincipal, lineaGeom);
        }
        else
        {
            context.DrawLine(LapizLineaPrincipal, new Point(area.Left, coords[0].Y), coords[0]);
        }

        var idxDestacado = coords.Length - 1;
        for (var i = 0; i < coords.Length; i++)
        {
            var radio = i == idxDestacado ? 5.0 : 3.6;
            context.DrawEllipse(PincelBlanco, LapizBordePunto, coords[i], radio, radio);
        }

        // Etiqueta tipo pill sobre el último valor registrado.
        var destacado = puntos[idxDestacado];
        var pillTexto = Texto(FormatearValor(destacado.Valor, serie.Unidad), 11, PincelBlanco, negrita: true);
        var pillW = pillTexto.Width + 16;
        var pillH = pillTexto.Height + 6;
        var pillX = Math.Clamp(coords[idxDestacado].X - pillW / 2, area.Left, Math.Max(area.Left, area.Right - pillW));
        var pillY = Math.Max(2, coords[idxDestacado].Y - pillH - 10);
        context.DrawRectangle(PincelMarino, null, new Rect(pillX, pillY, pillW, pillH), 6, 6);
        context.DrawText(pillTexto, new Point(pillX + 8, pillY + 3));
    }

    private void DibujarBarras(DrawingContext context, Rect rect)
    {
        var serie = Serie;
        if (serie is null || serie.Puntos.Count == 0)
        {
            return;
        }
        var puntos = AgruparCategorias(serie.Puntos);
        var area = AreaPlot(rect, izq: 60, der: 14, arr: 28, aba: 30);
        var maxRaw = Math.Max(1L, puntos.Max(static x => Math.Max(0L, x.Valor)));
        var maximo = CalcularTopeRedondeado(maxRaw);
        DibujarRejillaY(context, area, maximo, serie.Unidad);
        DibujarEtiquetasX(context, area, puntos, centrarEnBanda: true);

        var banda = area.Width / Math.Max(1, puntos.Count);
        var anchoBarra = Math.Clamp(banda * 0.56, 12, 64);
        for (var i = 0; i < puntos.Count; i++)
        {
            var valor = Math.Max(0L, puntos[i].Valor);
            var h = area.Height * Math.Clamp((double)valor / maximo, 0, 1);
            var x = area.Left + (i + 0.5) * banda - anchoBarra / 2;
            var y = area.Bottom - h;
            var pincel = DegradadosBarras[i % DegradadosBarras.Length];
            context.DrawRectangle(pincel, null, new Rect(x, y, anchoBarra, Math.Max(3, h)), 6, 6);

            var ft = Texto(AbreviarEje(valor, serie.Unidad), 10.5, PincelTextoFuerte, negrita: true);
            context.DrawText(ft, new Point(Math.Clamp(x + anchoBarra / 2 - ft.Width / 2, 0, Math.Max(0, rect.Width - ft.Width)), Math.Max(2, y - ft.Height - 4)));
        }
    }

    private void DibujarComparativo(DrawingContext context, Rect rect)
    {
        var serie = Serie;
        if (serie is null || serie.Puntos.Count == 0)
        {
            return;
        }
        var puntos = serie.Puntos;
        var area = AreaPlot(rect, izq: 62, der: 14, arr: 18, aba: 28);
        var maxRaw = Math.Max(1L, puntos.Max(static x => Math.Max(Math.Max(0L, x.Valor), Math.Max(Math.Max(0L, x.ValorSecundario), Math.Max(0L, x.ValorTerciario)))));
        var maximo = CalcularTopeRedondeado(maxRaw);
        DibujarRejillaY(context, area, maximo, serie.Unidad);
        DibujarEtiquetasX(context, area, puntos, centrarEnBanda: true);

        var banda = area.Width / Math.Max(1, puntos.Count);
        var anchoBarra = Math.Clamp(banda * 0.30, 6, 26);
        var puntosNeto = new Point[puntos.Count];
        for (var i = 0; i < puntos.Count; i++)
        {
            var p = puntos[i];
            var centro = area.Left + (i + 0.5) * banda;
            var h1 = area.Height * Math.Clamp((double)Math.Max(0L, p.Valor) / maximo, 0, 1);
            var h2 = area.Height * Math.Clamp((double)Math.Max(0L, p.ValorSecundario) / maximo, 0, 1);
            context.DrawRectangle(PincelMarino, null, new Rect(centro - anchoBarra - 2, area.Bottom - h1, anchoBarra, Math.Max(2, h1)), 4, 4);
            context.DrawRectangle(PincelTurquesa, null, new Rect(centro + 2, area.Bottom - h2, anchoBarra, Math.Max(2, h2)), 4, 4);
            var yNeto = area.Bottom - area.Height * Math.Clamp((double)Math.Max(0L, p.ValorTerciario) / maximo, 0, 1);
            puntosNeto[i] = new Point(centro, yNeto);
        }

        if (puntos.Any(static p => p.ValorTerciario != 0))
        {
            if (puntosNeto.Length >= 2)
            {
                var netGeom = new StreamGeometry();
                using (var g = netGeom.Open())
                {
                    g.BeginFigure(puntosNeto[0], false);
                    for (var i = 1; i < puntosNeto.Length; i++)
                    {
                        g.LineTo(puntosNeto[i]);
                    }
                    g.EndFigure(false);
                }
                context.DrawGeometry(null, LapizLineaNeto, netGeom);
            }
            foreach (var p in puntosNeto)
            {
                context.DrawEllipse(PincelBlanco, LapizBordeNeto, p, 3.6, 3.6);
            }
        }
    }

    private void DibujarDona(DrawingContext context, Rect rect)
    {
        var serie = Serie;
        if (serie is null)
        {
            return;
        }
        var items = AgruparCategorias(serie.Puntos);
        var vals = items.Select(static x => Math.Max(0L, x.Valor)).ToArray();
        var total = vals.Sum(static x => (double)x);
        var grosor = Math.Clamp(Math.Min(rect.Width, rect.Height) * 0.14, 16, 26);
        var radio = Math.Max(24, Math.Min(rect.Width, rect.Height) * 0.42 - grosor / 2);
        var centro = new Point(rect.Width / 2, rect.Height / 2);
        context.DrawEllipse(null, new ImmutablePen((IImmutableBrush?)PincelFondoPista, grosor), centro, radio, radio);
        if (total <= 0)
        {
            return;
        }

        var inicio = -90d;
        for (var i = 0; i < vals.Length; i++)
        {
            var barrido = 360d * vals[i] / total;
            if (barrido > 0.2)
            {
                var recorte = barrido >= 359.8 ? 359.8 : Math.Max(0.2, barrido - 2.2);
                var geometria = new StreamGeometry();
                using (var g = geometria.Open())
                {
                    var pInicio = Polar(centro, radio, inicio);
                    var pFin = Polar(centro, radio, inicio + recorte);
                    g.BeginFigure(pInicio, false);
                    g.ArcTo(pFin, new Size(radio, radio), 0, recorte > 180, SweepDirection.Clockwise);
                    g.EndFigure(false);
                }
                var pincel = PaletaPinceles[i % PaletaPinceles.Length];
                context.DrawGeometry(null, new Pen(pincel, grosor, lineCap: PenLineCap.Flat), geometria);
            }
            inicio += barrido;
        }
    }

    private static long CalcularTopeRedondeado(long maxRaw)
    {
        if (maxRaw <= 10)
        {
            return Math.Max(4, maxRaw);
        }
        var potencia = Math.Pow(10, Math.Floor(Math.Log10(maxRaw)));
        var normalizado = maxRaw / potencia;
        var multiplo = normalizado switch
        {
            <= 1.2 => 1.2,
            <= 2.0 => 2.0,
            <= 2.5 => 2.5,
            <= 4.0 => 4.0,
            <= 5.0 => 5.0,
            <= 6.0 => 6.0,
            <= 8.0 => 8.0,
            _ => 10.0,
        };
        return Math.Max(maxRaw, (long)Math.Ceiling(multiplo * potencia));
    }

    private static Point Polar(Point c, double r, double degrees)
    {
        var angle = Math.PI * degrees / 180;
        return new Point(c.X + Math.Cos(angle) * r, c.Y + Math.Sin(angle) * r);
    }

    internal static IReadOnlyList<PuntoTableroDatos> AgruparCategorias(IEnumerable<PuntoTableroDatos> puntos)
    {
        var ordenados = puntos.OrderByDescending(static x => Math.Max(0L, x.Valor)).ToArray();
        if (ordenados.Length <= 6)
        {
            return ordenados;
        }
        var visibles = ordenados.Take(5).ToList();
        var otros = ordenados.Skip(5).ToArray();
        visibles.Add(new PuntoTableroDatos
        {
            Etiqueta = "Otros",
            Categoria = "Otros",
            Valor = otros.Sum(static x => Math.Max(0L, x.Valor)),
            ValorSecundario = otros.Sum(static x => Math.Max(0L, x.ValorSecundario)),
            ValorTerciario = otros.Sum(static x => Math.Max(0L, x.ValorTerciario)),
            Cantidad = otros.Sum(static x => Math.Max(0, x.Cantidad)),
        });
        return visibles;
    }
}

public enum ModoGraficoNativo { Barras, Dona, Linea, Comparativo }

/// <summary>Fila exacta usada por el diálogo accesible de cada gráfico.</summary>
public sealed record FilaDatosGrafico(string Etiqueta, string Categoria, string Valor, string Secundario, string Terciario, string Cantidad, string Unidad);

/// <summary>Elemento visual para la leyenda vertical de la dona.</summary>
public sealed record ItemLeyendaDona(string Etiqueta, string Porcentaje, string Valor, IBrush Color);

public abstract partial class GraficoNativoBase : UserControl
{
    public static readonly StyledProperty<SerieTableroDatos?> SerieProperty =
        AvaloniaProperty.Register<GraficoNativoBase, SerieTableroDatos?>(nameof(Serie));
    public SerieTableroDatos? Serie { get => GetValue(SerieProperty); set => SetValue(SerieProperty, value); }
    protected abstract ModoGraficoNativo Modo { get; }
    protected VisualGraficoNativo? PlotControl => this.FindControl<VisualGraficoNativo>("Plot");

    protected void ConfigurarGrafico()
    {
        if (PlotControl is { } plot)
        {
            plot.Modo = Modo;
            plot.Serie = Serie;
        }
        ActualizarEstadoVisual();
        AlCambiarSerie();
    }

    protected virtual void AlCambiarSerie() { }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SerieProperty)
        {
            ActualizarEstadoVisual();
            AlCambiarSerie();
        }
    }

    private void ActualizarEstadoVisual()
    {
        if (PlotControl is { } plot)
        {
            plot.Opacity = 0.25;
            plot.Serie = Serie;
            ToolTip.SetTip(plot, Serie is { } serie
                ? string.Join(Environment.NewLine, serie.Puntos.Select(p => $"{p.Etiqueta}: {VisualGraficoNativo.FormatearValor(p.Valor, serie.Unidad)}"))
                : null);
            ActualizarEscalaYVacio();
            ActualizarTooltipsPorPunto();
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (PlotControl is { } actual)
                {
                    actual.Opacity = 1;
                }
            });
        }
    }

    private async void AlPulsarVerDatos(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (VisualRoot is Window owner && Serie is { } serie)
        {
            var dialogo = new DialogoDatosGrafico(serie);
            if (owner.DataContext is not MainWindowViewModel modelo)
            {
                await dialogo.ShowDialog(owner);
                return;
            }

            if (modelo.SesionBloqueada)
            {
                return;
            }

            void AlCambiarSesion(object? emisor, System.ComponentModel.PropertyChangedEventArgs cambio)
            {
                if ((cambio.PropertyName == nameof(MainWindowViewModel.SesionBloqueada) && modelo.SesionBloqueada)
                    || (cambio.PropertyName == nameof(MainWindowViewModel.EstaAutenticado) && !modelo.EstaAutenticado))
                {
                    dialogo.Close();
                }
            }

            void AlInteractuar(object? emisor, Avalonia.Interactivity.RoutedEventArgs entrada) =>
                modelo.RegistrarActividad();

            modelo.PropertyChanged += AlCambiarSesion;
            dialogo.AddHandler(KeyDownEvent, AlInteractuar, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            dialogo.AddHandler(PointerPressedEvent, AlInteractuar, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            dialogo.AddHandler(PointerWheelChangedEvent, AlInteractuar, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            try
            {
                await dialogo.ShowDialog(owner);
            }
            finally
            {
                modelo.PropertyChanged -= AlCambiarSesion;
                dialogo.RemoveHandler(KeyDownEvent, AlInteractuar);
                dialogo.RemoveHandler(PointerPressedEvent, AlInteractuar);
                dialogo.RemoveHandler(PointerWheelChangedEvent, AlInteractuar);
            }
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (PlotControl is { } plot)
        {
            plot.SizeChanged += AlCambiarTamanoGrafico;
            ActualizarEstadoVisual();
        }
        if (this.FindControl<Button>("VerDatos") is { } boton)
        {
            boton.Click += AlPulsarVerDatos;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (PlotControl is { } plot)
        {
            plot.SizeChanged -= AlCambiarTamanoGrafico;
        }
        if (this.FindControl<Button>("VerDatos") is { } boton)
        {
            boton.Click -= AlPulsarVerDatos;
        }
        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarTamanoGrafico(object? sender, SizeChangedEventArgs e) => ActualizarTooltipsPorPunto();

    private void ActualizarEscalaYVacio()
    {
        var vacio = Serie is null || Serie.Puntos.Count == 0
            || Serie.Puntos.All(static p => p.Valor == 0 && p.ValorSecundario == 0 && p.ValorTerciario == 0);
        if (this.FindControl<TextBlock>("EstadoVacio") is { } textoVacio)
        {
            textoVacio.IsVisible = vacio;
        }
    }

    private void ActualizarTooltipsPorPunto()
    {
        if (this.FindControl<Canvas>("PuntosTooltips") is not { } lienzo || PlotControl is not { } plot)
        {
            return;
        }

        lienzo.Children.Clear();
        if (Serie is not { Puntos.Count: > 0 } serie || plot.Bounds.Width <= 16 || plot.Bounds.Height <= 16)
        {
            return;
        }

        var puntos = serie.Puntos;
        var area = new Rect(60, 28, Math.Max(10, plot.Bounds.Width - 76), Math.Max(10, plot.Bounds.Height - 56));
        var maximo = Math.Max(1d, puntos.Max(static p => Math.Max(Math.Max(0L, p.Valor), Math.Max(0L, p.ValorSecundario))));
        var totalDona = puntos.Sum(static p => (double)Math.Max(0L, p.Valor));
        var recorridoDona = 0d;
        for (var indice = 0; indice < puntos.Count; indice++)
        {
            var punto = puntos[indice];
            double x;
            double y;
            if (Modo == ModoGraficoNativo.Dona && totalDona > 0)
            {
                var sweep = 360d * Math.Max(0L, punto.Valor) / totalDona;
                var angle = (recorridoDona + sweep / 2 - 90) * Math.PI / 180;
                var radio = Math.Max(20, Math.Min(plot.Bounds.Width, plot.Bounds.Height) * 0.34);
                x = plot.Bounds.Width / 2 + Math.Cos(angle) * radio;
                y = plot.Bounds.Height / 2 + Math.Sin(angle) * radio;
                recorridoDona += sweep;
            }
            else if (Modo == ModoGraficoNativo.Linea)
            {
                x = puntos.Count < 2 ? area.Center.X : area.Left + area.Width * indice / (puntos.Count - 1d);
                y = area.Bottom - area.Height * Math.Clamp(Math.Max(0L, punto.Valor) / maximo, 0, 1);
            }
            else
            {
                x = area.Left + (indice + 0.5) * area.Width / puntos.Count;
                y = area.Bottom - area.Height * Math.Clamp(Math.Max(0L, Math.Max(punto.Valor, punto.ValorSecundario)) / maximo, 0, 1);
            }

            var objetivo = new Border { Width = 26, Height = 26, Background = Brushes.Transparent };
            var textoTip = Modo == ModoGraficoNativo.Comparativo
                ? $"{punto.Etiqueta}\nEntradas: {VisualGraficoNativo.FormatearValor(punto.Valor, serie.Unidad)}\nSalidas: {VisualGraficoNativo.FormatearValor(punto.ValorSecundario, serie.Unidad)}\nNeto: {VisualGraficoNativo.FormatearValor(punto.ValorTerciario, serie.Unidad)}"
                : $"{punto.Etiqueta}: {VisualGraficoNativo.FormatearValor(punto.Valor, serie.Unidad)}";
            ToolTip.SetTip(objetivo, textoTip);
            Canvas.SetLeft(objetivo, Math.Clamp(x - 13, 0, Math.Max(0, plot.Bounds.Width - 26)));
            Canvas.SetTop(objetivo, Math.Clamp(y - 13, 0, Math.Max(0, plot.Bounds.Height - 26)));
            lienzo.Children.Add(objetivo);
        }
    }

    internal static ObservableCollection<FilaDatosGrafico> CrearFilas(SerieTableroDatos serie) =>
        new(serie.Puntos.Select(p => new FilaDatosGrafico(
            p.Etiqueta,
            p.Categoria,
            VisualGraficoNativo.FormatearValor(p.Valor, serie.Unidad),
            VisualGraficoNativo.FormatearValor(p.ValorSecundario, serie.Unidad),
            VisualGraficoNativo.FormatearValor(p.ValorTerciario, serie.Unidad),
            p.Cantidad.ToString("N0", CultureInfo.InvariantCulture),
            serie.Unidad)));
}
