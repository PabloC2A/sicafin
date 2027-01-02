using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Styling;
using Avalonia.VisualTree;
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
    internal static readonly Color ColorMarinoOscuro = Color.Parse("#94CADB");
    internal static readonly Color ColorVerdeAgua = Color.Parse("#2A9D8F");
    internal static readonly Color ColorLima = Color.Parse("#84CC16");
    internal static readonly Color ColorCeleste = Color.Parse("#38BDF8");
    internal static readonly Color ColorAmbar = Color.Parse("#F59E0B");
    internal static readonly Color ColorIndigo = Color.Parse("#6366F1");
    internal static readonly Color ColorIndigoOscuro = Color.Parse("#818CF8");
    internal static readonly Color ColorTurquesa = Color.Parse("#5DC1B9");

    internal static readonly Color[] PaletaColores =
    [
        ColorMarino, ColorVerdeAgua, ColorLima, ColorCeleste, ColorAmbar, ColorIndigo,
    ];

    internal static readonly Color[] PaletaColoresOscuro =
    [
        ColorMarinoOscuro, ColorTurquesa, ColorLima, ColorCeleste, ColorAmbar, ColorIndigoOscuro,
    ];

    internal static readonly IBrush[] PaletaPinceles = PaletaColores
        .Select(static c => (IBrush)new ImmutableSolidColorBrush(c))
        .ToArray();

    internal static readonly IBrush[] PaletaPincelesOscuro = PaletaColoresOscuro
        .Select(static c => (IBrush)new ImmutableSolidColorBrush(c))
        .ToArray();

    internal static IBrush[] ObtenerPaletaPinceles(ThemeVariant? tema) =>
        tema == ThemeVariant.Dark ? PaletaPincelesOscuro : PaletaPinceles;

    private static IBrush[] CrearDegradadosBarras(Color[] colores) => colores
        .Select(static c => (IBrush)new ImmutableLinearGradientBrush(
            [
                new ImmutableGradientStop(0, c),
                new ImmutableGradientStop(1, Color.FromArgb(190, c.R, c.G, c.B)),
            ],
            startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
            endPoint: new RelativePoint(0, 1, RelativeUnit.Relative)))
        .ToArray();

    private static readonly IBrush[] DegradadosBarrasClaro = CrearDegradadosBarras(PaletaColores);
    private static readonly IBrush[] DegradadosBarrasOscuro = CrearDegradadosBarras(PaletaColoresOscuro);

    private static readonly IBrush PincelMarino = new ImmutableSolidColorBrush(ColorMarino);
    private static readonly IBrush PincelMarinoOscuro = new ImmutableSolidColorBrush(ColorMarinoOscuro);
    private static readonly IBrush PincelVerdeAgua = new ImmutableSolidColorBrush(ColorVerdeAgua);
    private static readonly IBrush PincelTurquesa = new ImmutableSolidColorBrush(ColorTurquesa);
    private static readonly IBrush PincelBlanco = Brushes.White;
    private static readonly IBrush PincelTextoOscuro = new ImmutableSolidColorBrush(Color.Parse("#123042"));
    private static readonly IPen LapizLineaPrincipalDefecto = new ImmutablePen((IImmutableBrush?)PincelVerdeAgua, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IPen LapizLineaNetoClaro = new ImmutablePen((IImmutableBrush?)PincelMarino, 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IPen LapizLineaNetoOscuro = new ImmutablePen((IImmutableBrush?)PincelMarinoOscuro, 2.2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IPen LapizBordePuntoDefecto = new ImmutablePen((IImmutableBrush?)PincelVerdeAgua, 2.2);
    private static readonly IPen LapizBordeNetoClaro = new ImmutablePen((IImmutableBrush?)PincelMarino, 2);
    private static readonly IPen LapizBordeNetoOscuro = new ImmutablePen((IImmutableBrush?)PincelMarinoOscuro, 2);
    private static readonly Typeface FuenteBase = new(FontFamily.Default);
    private static readonly Typeface FuenteSemiBold = new(FontFamily.Default, weight: FontWeight.SemiBold);
    private static readonly FontFeatureCollection CaracteristicasTabulares = [FontFeature.Parse("tnum")];

    private static readonly IBrush DegradadoLineaDefecto = new ImmutableLinearGradientBrush(
        [
            new ImmutableGradientStop(0, Color.Parse("#4D5DC1B9")),
            new ImmutableGradientStop(1, Color.Parse("#055DC1B9")),
        ],
        startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
        endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));

    private sealed record PaletaTemaGrafico(
        bool EsOscuro,
        IBrush FondoPista,
        IBrush FondoPunto,
        IBrush Etiqueta,
        IBrush TextoFuerte,
        IBrush SeriePrimaria,
        Color ColorPrimarioTema,
        IBrush[] PincelesDona,
        IBrush[] DegradadosBarras,
        IPen LapizRejilla,
        IPen LapizEje,
        IPen LapizCero,
        IPen LapizAnilloVacio,
        IPen LapizLineaNeto,
        IPen LapizBordeNeto);

    private static readonly PaletaTemaGrafico PaletaClaro = new(
        EsOscuro: false,
        FondoPista: new ImmutableSolidColorBrush(Color.Parse("#E2E8F0")),
        FondoPunto: Brushes.White,
        Etiqueta: new ImmutableSolidColorBrush(Color.Parse("#546A76")),
        TextoFuerte: new ImmutableSolidColorBrush(Color.Parse("#123042")),
        SeriePrimaria: PincelMarino,
        ColorPrimarioTema: ColorMarino,
        PincelesDona: PaletaPinceles,
        DegradadosBarras: DegradadosBarrasClaro,
        LapizRejilla: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#E2E8F0")), 1),
        LapizEje: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#CBD5E1")), 1),
        LapizCero: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#64748B")), 1.4),
        LapizAnilloVacio: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#E2E8F0")), 16),
        LapizLineaNeto: LapizLineaNetoClaro,
        LapizBordeNeto: LapizBordeNetoClaro);

    private static readonly PaletaTemaGrafico PaletaOscuro = new(
        EsOscuro: true,
        FondoPista: new ImmutableSolidColorBrush(Color.Parse("#2A3B4C")),
        FondoPunto: new ImmutableSolidColorBrush(Color.Parse("#162633")),
        Etiqueta: new ImmutableSolidColorBrush(Color.Parse("#A8BBC8")),
        TextoFuerte: new ImmutableSolidColorBrush(Color.Parse("#E4EDF2")),
        SeriePrimaria: PincelMarinoOscuro,
        ColorPrimarioTema: ColorMarinoOscuro,
        PincelesDona: PaletaPincelesOscuro,
        DegradadosBarras: DegradadosBarrasOscuro,
        LapizRejilla: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#2A3B4C")), 1),
        LapizEje: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#475569")), 1),
        LapizCero: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#A8BBC8")), 1.4),
        LapizAnilloVacio: new ImmutablePen(new ImmutableSolidColorBrush(Color.Parse("#2A3B4C")), 16),
        LapizLineaNeto: LapizLineaNetoOscuro,
        LapizBordeNeto: LapizBordeNetoOscuro);

    private static readonly ConcurrentDictionary<long, IPen[]> CacheLapicesDona = [];
    private static readonly ConcurrentDictionary<long, IPen> CacheLapizPistaDona = [];

    private IReadOnlyList<PuntoTableroDatos> _puntosCache = [];
    private SerieTableroDatos? _serieCache;
    private ModoGraficoNativo _modoCache;
    private IPen _lapizLineaActivo = LapizLineaPrincipalDefecto;
    private IPen _lapizPuntoActivo = LapizBordePuntoDefecto;
    private IBrush _degradadoLineaActivo = DegradadoLineaDefecto;
    private IBrush? _pincelPillActivo;
    private Color? _colorPillActivo;

    public SerieTableroDatos? Serie { get => GetValue(SerieProperty); set => SetValue(SerieProperty, value); }
    public ModoGraficoNativo Modo { get => GetValue(ModoProperty); set => SetValue(ModoProperty, value); }
    public IBrush? Acento { get => GetValue(AcentoProperty); set => SetValue(AcentoProperty, value); }

    static VisualGraficoNativo() => AffectsRender<VisualGraficoNativo>(SerieProperty, ModoProperty, AcentoProperty);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ActualThemeVariantChanged += AlCambiarTema;
        ActualizarCacheAcento();
        InvalidateVisual();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ActualThemeVariantChanged -= AlCambiarTema;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SerieProperty || change.Property == ModoProperty)
        {
            _serieCache = null;
        }
        else if (change.Property == AcentoProperty)
        {
            ActualizarCacheAcento();
        }
    }

    private void AlCambiarTema(object? sender, EventArgs e) => InvalidateVisual();

    private void ActualizarCacheAcento()
    {
        if (Acento is ISolidColorBrush solido)
        {
            var c = solido.Color;
            var inmutable = new ImmutableSolidColorBrush(c);
            _lapizLineaActivo = new ImmutablePen(inmutable, 2.5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
            _lapizPuntoActivo = new ImmutablePen(inmutable, 2.2);
            _pincelPillActivo = inmutable;
            _colorPillActivo = c;
            _degradadoLineaActivo = new ImmutableLinearGradientBrush(
                [
                    new ImmutableGradientStop(0, Color.FromArgb(77, c.R, c.G, c.B)),
                    new ImmutableGradientStop(1, Color.FromArgb(5, c.R, c.G, c.B)),
                ],
                startPoint: new RelativePoint(0, 0, RelativeUnit.Relative),
                endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));
            return;
        }

        _lapizLineaActivo = LapizLineaPrincipalDefecto;
        _lapizPuntoActivo = LapizBordePuntoDefecto;
        _pincelPillActivo = null;
        _colorPillActivo = null;
        _degradadoLineaActivo = DegradadoLineaDefecto;
    }

    private static double LuminanciaRelativa(Color c)
    {
        static double Canal(byte b)
        {
            var s = b / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Canal(c.R) + 0.7152 * Canal(c.G) + 0.0722 * Canal(c.B);
    }

    private static IBrush TextoParaFondo(Color fondo) =>
        LuminanciaRelativa(fondo) > 0.35 ? PincelTextoOscuro : PincelBlanco;

    private PaletaTemaGrafico PaletaActual =>
        ActualThemeVariant == ThemeVariant.Dark ? PaletaOscuro : PaletaClaro;

    internal IReadOnlyList<PuntoTableroDatos> ObtenerPuntosCache()
    {
        if (Serie is not { } serie)
        {
            _serieCache = null;
            _puntosCache = [];
            return _puntosCache;
        }

        if (!ReferenceEquals(_serieCache, serie) || _modoCache != Modo)
        {
            _serieCache = serie;
            _modoCache = Modo;
            _puntosCache = ObtenerPuntosEfectivos(serie, Modo);
        }

        return _puntosCache;
    }

    internal static IReadOnlyList<PuntoTableroDatos> ObtenerPuntosEfectivos(SerieTableroDatos serie, ModoGraficoNativo modo) =>
        modo switch
        {
            ModoGraficoNativo.Barras => AgruparCategorias(serie.Puntos, permitirNegativos: true),
            ModoGraficoNativo.Dona => AgruparCategorias(serie.Puntos, permitirNegativos: false),
            _ => serie.Puntos,
        };

    internal static bool EstaVacia(SerieTableroDatos? serie, ModoGraficoNativo modo)
    {
        if (serie is null || serie.Puntos.Count == 0)
        {
            return true;
        }

        return modo == ModoGraficoNativo.Dona
            ? serie.Puntos.All(static x => x.Valor <= 0)
            : serie.Puntos.All(static x => x.Valor == 0 && x.ValorSecundario == 0 && x.ValorTerciario == 0);
    }

    internal static Rect ObtenerAreaPlot(Rect rect, ModoGraficoNativo modo) => modo switch
    {
        ModoGraficoNativo.Linea => new(62, 34, Math.Max(10, rect.Width - 80), Math.Max(10, rect.Height - 62)),
        ModoGraficoNativo.Comparativo => new(62, 18, Math.Max(10, rect.Width - 76), Math.Max(10, rect.Height - 46)),
        _ => new(60, 28, Math.Max(10, rect.Width - 74), Math.Max(10, rect.Height - 58)),
    };

    internal static (long Min, long Max) ObtenerDominio(IReadOnlyList<PuntoTableroDatos> puntos, ModoGraficoNativo modo)
    {
        if (puntos.Count == 0)
        {
            return (0L, 4L);
        }

        if (modo == ModoGraficoNativo.Linea)
        {
            var minRaw = puntos.Min(static x => x.Valor);
            var maxRaw = puntos.Max(static x => x.Valor);
            return CalcularDominioConSigno(minRaw, maxRaw);
        }

        if (modo == ModoGraficoNativo.Comparativo)
        {
            var minRaw = Math.Min(0L, puntos.Min(static x => Math.Min(x.Valor, Math.Min(x.ValorSecundario, x.ValorTerciario))));
            var maxRaw = Math.Max(0L, puntos.Max(static x => Math.Max(x.Valor, Math.Max(x.ValorSecundario, x.ValorTerciario))));
            return CalcularDominioConSigno(minRaw, maxRaw);
        }

        var minBarras = Math.Min(0L, puntos.Min(static x => x.Valor));
        var maxBarras = Math.Max(0L, puntos.Max(static x => x.Valor));
        return CalcularDominioConSigno(minBarras, maxBarras);
    }

    internal static (long Min, long Max) CalcularDominioConSigno(long minRaw, long maxRaw)
    {
        if (minRaw >= 0)
        {
            return (0L, CalcularTopeRedondeado(Math.Max(1L, maxRaw)));
        }

        if (maxRaw <= 0)
        {
            var absMin = NegativoSeguro(minRaw);
            return (-CalcularTopeRedondeado(Math.Max(1L, absMin)), 0L);
        }

        var topePos = CalcularTopeRedondeado(Math.Max(1L, maxRaw));
        var topeNeg = CalcularTopeRedondeado(Math.Max(1L, NegativoSeguro(minRaw)));
        return (-topeNeg, topePos);
    }

    internal static double PosicionY(Rect area, long valor, long min, long max)
    {
        var rango = (double)max - min;
        if (rango <= 0 || double.IsNaN(rango) || double.IsInfinity(rango))
        {
            return area.Bottom;
        }

        var fraccion = Math.Clamp(((double)valor - min) / rango, 0.0, 1.0);
        return area.Bottom - area.Height * fraccion;
    }

    private static long NegativoSeguro(long valor) => valor == long.MinValue ? long.MaxValue : Math.Abs(valor);

    internal static long SumarSaturado(IEnumerable<long> valores)
    {
        long total = 0;
        foreach (var v in valores)
        {
            if (v > 0 && total > long.MaxValue - v)
            {
                return long.MaxValue;
            }
            if (v < 0 && total < long.MinValue - v)
            {
                return long.MinValue;
            }
            total += v;
        }
        return total;
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var rect = new Rect(Bounds.Size);
        var paleta = PaletaActual;
        if (rect.Width < 16 || rect.Height < 16 || EstaVacia(Serie, Modo))
        {
            DibujarVacio(context, rect, paleta);
            return;
        }

        switch (Modo)
        {
            case ModoGraficoNativo.Dona: DibujarDona(context, rect, paleta); break;
            case ModoGraficoNativo.Linea: DibujarLinea(context, rect, paleta); break;
            case ModoGraficoNativo.Comparativo: DibujarComparativo(context, rect, paleta); break;
            default: DibujarBarras(context, rect, paleta); break;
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
            var prefijo = dolares < 0 ? "-$ " : "$ ";
            if (abs >= 1_000_000m)
            {
                return prefijo + (abs / 1_000_000m).ToString("0.#", CultureInfo.InvariantCulture) + "M";
            }
            if (abs >= 1_000m)
            {
                return prefijo + (abs / 1_000m).ToString("0.#", CultureInfo.InvariantCulture) + "k";
            }
            return prefijo + abs.ToString(abs < 10m ? "0.##" : "0", CultureInfo.InvariantCulture);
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

    private static TextLayout CrearTexto(string contenido, double tamano, IBrush brush, bool negrita = false) =>
        new(contenido,
            negrita ? FuenteSemiBold : FuenteBase,
            tamano,
            brush,
            TextAlignment.Left,
            TextWrapping.NoWrap,
            fontFeatures: CaracteristicasTabulares);

    private static void DibujarVacio(DrawingContext context, Rect rect, PaletaTemaGrafico paleta)
    {
        var radio = Math.Min(34, Math.Min(rect.Width, rect.Height) / 3.4);
        var centro = new Point(rect.Width / 2, rect.Height / 2 - 8);
        context.DrawEllipse(null, paleta.LapizAnilloVacio, centro, radio, radio);
        using var guion = CrearTexto("—", 18, paleta.Etiqueta, negrita: true);
        guion.Draw(context, new Point(centro.X - guion.Width / 2, centro.Y - guion.Height / 2));
    }

    private static void DibujarRejillaY(
        DrawingContext context, Rect area, long min, long max, string unidad, PaletaTemaGrafico paleta)
    {
        const int lineas = 4;
        var rango = (double)max - min;
        for (var i = 0; i <= lineas; i++)
        {
            var fraccion = (double)i / lineas;
            var y = area.Bottom - area.Height * fraccion;
            context.DrawLine(i == 0 ? paleta.LapizEje : paleta.LapizRejilla, new Point(area.Left, y), new Point(area.Right, y));
            var valorDouble = min + rango * fraccion;
            var valorNivel = valorDouble >= long.MaxValue
                ? long.MaxValue
                : valorDouble <= long.MinValue
                    ? long.MinValue
                    : (long)Math.Round(valorDouble, MidpointRounding.AwayFromZero);
            using var ft = CrearTexto(AbreviarEje(valorNivel, unidad), 10.5, paleta.Etiqueta);
            ft.Draw(context, new Point(Math.Max(0, area.Left - ft.Width - 8), y - ft.Height / 2));
        }

        if (min < 0 && max > 0)
        {
            var yCero = PosicionY(area, 0L, min, max);
            context.DrawLine(paleta.LapizCero, new Point(area.Left, yCero), new Point(area.Right, yCero));
        }
    }

    private static void DibujarEtiquetasX(
        DrawingContext context, Rect area, IReadOnlyList<PuntoTableroDatos> puntos, bool centrarEnBanda, PaletaTemaGrafico paleta)
    {
        var maxVisibles = Math.Max(2, (int)(area.Width / 64));
        var paso = Math.Max(1, (int)Math.Ceiling((double)puntos.Count / maxVisibles));
        for (var i = 0; i < puntos.Count; i++)
        {
            if (i % paso != 0 && i != puntos.Count - 1)
            {
                continue;
            }
            using var ft = CrearTexto(FormatearEtiquetaEjeX(puntos[i].Etiqueta), 10.5, paleta.Etiqueta);
            var x = centrarEnBanda
                ? area.Left + (i + 0.5) * area.Width / Math.Max(1, puntos.Count)
                : puntos.Count < 2
                    ? area.Center.X
                    : area.Left + area.Width * i / (puntos.Count - 1d);
            ft.Draw(context, new Point(Math.Clamp(x - ft.Width / 2, 0, Math.Max(0, area.Right - ft.Width)), area.Bottom + 7));
        }
    }

    private void DibujarLinea(DrawingContext context, Rect rect, PaletaTemaGrafico paleta)
    {
        var serie = Serie;
        var puntos = ObtenerPuntosCache();
        if (serie is null || puntos.Count == 0)
        {
            return;
        }
        var area = ObtenerAreaPlot(rect, ModoGraficoNativo.Linea);
        var (min, max) = ObtenerDominio(puntos, ModoGraficoNativo.Linea);
        DibujarRejillaY(context, area, min, max, serie.Unidad, paleta);
        DibujarEtiquetasX(context, area, puntos, centrarEnBanda: false, paleta);

        var yBase = min >= 0 ? area.Bottom : max <= 0 ? area.Top : PosicionY(area, 0L, min, max);
        var coords = new Point[puntos.Count];
        for (var i = 0; i < puntos.Count; i++)
        {
            var x = puntos.Count < 2 ? area.Center.X : area.Left + area.Width * i / (puntos.Count - 1d);
            var y = PosicionY(area, puntos[i].Valor, min, max);
            coords[i] = new Point(x, y);
        }

        if (coords.Length >= 2)
        {
            var areaGeom = new StreamGeometry();
            var lineaGeom = new StreamGeometry();
            using (var gArea = areaGeom.Open())
            using (var gLin = lineaGeom.Open())
            {
                gArea.BeginFigure(new Point(coords[0].X, yBase), true);
                gArea.LineTo(coords[0]);
                gLin.BeginFigure(coords[0], false);
                for (var i = 1; i < coords.Length; i++)
                {
                    gArea.LineTo(coords[i]);
                    gLin.LineTo(coords[i]);
                }
                gArea.LineTo(new Point(coords[^1].X, yBase));
                gArea.EndFigure(true);
                gLin.EndFigure(false);
            }
            context.DrawGeometry(_degradadoLineaActivo, null, areaGeom);
            context.DrawGeometry(null, _lapizLineaActivo, lineaGeom);
        }
        else
        {
            context.DrawLine(_lapizLineaActivo, new Point(area.Left, coords[0].Y), coords[0]);
        }

        var idxDestacado = coords.Length - 1;
        for (var i = 0; i < coords.Length; i++)
        {
            var radio = i == idxDestacado ? 5.0 : 3.6;
            context.DrawEllipse(paleta.FondoPunto, _lapizPuntoActivo, coords[i], radio, radio);
        }

        var destacado = puntos[idxDestacado];
        var colorPill = _colorPillActivo ?? paleta.ColorPrimarioTema;
        var pincelPill = _pincelPillActivo ?? paleta.SeriePrimaria;
        using var pillTexto = CrearTexto(FormatearValor(destacado.Valor, serie.Unidad), 11, TextoParaFondo(colorPill), negrita: true);
        var pillW = pillTexto.Width + 16;
        var pillH = pillTexto.Height + 6;
        var pillX = Math.Clamp(coords[idxDestacado].X - pillW / 2, area.Left, Math.Max(area.Left, area.Right - pillW));
        var pillY = Math.Max(2, coords[idxDestacado].Y - pillH - 10);
        context.DrawRectangle(pincelPill, null, new Rect(pillX, pillY, pillW, pillH), 6, 6);
        pillTexto.Draw(context, new Point(pillX + 8, pillY + 3));
    }

    private void DibujarBarras(DrawingContext context, Rect rect, PaletaTemaGrafico paleta)
    {
        var serie = Serie;
        var puntos = ObtenerPuntosCache();
        if (serie is null || puntos.Count == 0)
        {
            return;
        }
        var area = ObtenerAreaPlot(rect, ModoGraficoNativo.Barras);
        var (min, max) = ObtenerDominio(puntos, ModoGraficoNativo.Barras);
        DibujarRejillaY(context, area, min, max, serie.Unidad, paleta);
        DibujarEtiquetasX(context, area, puntos, centrarEnBanda: true, paleta);

        var yCero = PosicionY(area, 0L, min, max);
        var banda = area.Width / Math.Max(1, puntos.Count);
        var anchoBarra = Math.Clamp(banda * 0.56, 12, 64);
        for (var i = 0; i < puntos.Count; i++)
        {
            var valor = puntos[i].Valor;
            var yValor = PosicionY(area, valor, min, max);
            var x = area.Left + (i + 0.5) * banda - anchoBarra / 2;
            var yTop = yCero;
            var h = 0.0;
            if (valor > 0)
            {
                h = Math.Max(2, yCero - yValor);
                yTop = yCero - h;
                var pincel = paleta.DegradadosBarras[i % paleta.DegradadosBarras.Length];
                context.DrawRectangle(pincel, null, new Rect(x, yTop, anchoBarra, h), 6, 6);
            }
            else if (valor < 0)
            {
                h = Math.Max(2, yValor - yCero);
                yTop = yCero;
                var pincel = paleta.DegradadosBarras[i % paleta.DegradadosBarras.Length];
                context.DrawRectangle(pincel, null, new Rect(x, yTop, anchoBarra, h), 6, 6);
            }

            using var ft = CrearTexto(AbreviarEje(valor, serie.Unidad), 10.5, paleta.TextoFuerte, negrita: true);
            var yTexto = valor >= 0
                ? Math.Max(2, yTop - ft.Height - 4)
                : (yTop + h + 4 + ft.Height <= area.Bottom + 4
                    ? yTop + h + 4
                    : Math.Max(2, yTop - ft.Height - 4));
            ft.Draw(context, new Point(Math.Clamp(x + anchoBarra / 2 - ft.Width / 2, 0, Math.Max(0, rect.Width - ft.Width)), yTexto));
        }
    }

    private void DibujarComparativo(DrawingContext context, Rect rect, PaletaTemaGrafico paleta)
    {
        var serie = Serie;
        var puntos = ObtenerPuntosCache();
        if (serie is null || puntos.Count == 0)
        {
            return;
        }
        var area = ObtenerAreaPlot(rect, ModoGraficoNativo.Comparativo);
        var (min, max) = ObtenerDominio(puntos, ModoGraficoNativo.Comparativo);
        DibujarRejillaY(context, area, min, max, serie.Unidad, paleta);
        DibujarEtiquetasX(context, area, puntos, centrarEnBanda: true, paleta);

        var yCero = PosicionY(area, 0L, min, max);
        var banda = area.Width / Math.Max(1, puntos.Count);
        var anchoBarra = Math.Clamp(banda * 0.30, 6, 26);
        var puntosNeto = new Point[puntos.Count];
        for (var i = 0; i < puntos.Count; i++)
        {
            var p = puntos[i];
            var centro = area.Left + (i + 0.5) * banda;
            if (p.Valor != 0)
            {
                var y1 = PosicionY(area, p.Valor, min, max);
                var h1 = Math.Max(2, Math.Abs(yCero - y1));
                var yTop1 = p.Valor > 0 ? yCero - h1 : yCero;
                context.DrawRectangle(paleta.SeriePrimaria, null,
                    new Rect(centro - anchoBarra - 2, yTop1, anchoBarra, h1), 4, 4);
            }

            if (p.ValorSecundario != 0)
            {
                var y2 = PosicionY(area, p.ValorSecundario, min, max);
                var h2 = Math.Max(2, Math.Abs(yCero - y2));
                var yTop2 = p.ValorSecundario > 0 ? yCero - h2 : yCero;
                context.DrawRectangle(PincelTurquesa, null,
                    new Rect(centro + 2, yTop2, anchoBarra, h2), 4, 4);
            }

            puntosNeto[i] = new Point(centro, PosicionY(area, p.ValorTerciario, min, max));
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
                context.DrawGeometry(null, paleta.LapizLineaNeto, netGeom);
            }
            foreach (var p in puntosNeto)
            {
                context.DrawEllipse(paleta.FondoPunto, paleta.LapizBordeNeto, p, 3.6, 3.6);
            }
        }
    }

    private void DibujarDona(DrawingContext context, Rect rect, PaletaTemaGrafico paleta)
    {
        var items = ObtenerPuntosCache();
        if (items.Count == 0)
        {
            return;
        }
        var vals = items.Select(static x => Math.Max(0L, x.Valor)).ToArray();
        var total = vals.Sum(static x => (double)x);
        var grosor = Math.Clamp(Math.Min(rect.Width, rect.Height) * 0.14, 16, 26);
        var radio = Math.Max(24, Math.Min(rect.Width, rect.Height) * 0.42 - grosor / 2);
        var centro = new Point(rect.Width / 2, rect.Height / 2);
        context.DrawEllipse(null, ObtenerLapizPistaDona(grosor, paleta), centro, radio, radio);
        if (total <= 0)
        {
            return;
        }

        var lapices = ObtenerLapicesDona(grosor, paleta);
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
                context.DrawGeometry(null, lapices[i % lapices.Length], geometria);
            }
            inicio += barrido;
        }
    }

    private static long ClaveDona(double grosor, PaletaTemaGrafico paleta) =>
        ((long)Math.Round(grosor * 10) << 1) | (paleta.EsOscuro ? 1L : 0L);

    private static IPen ObtenerLapizPistaDona(double grosor, PaletaTemaGrafico paleta)
    {
        var clave = ClaveDona(grosor, paleta);
        if (CacheLapizPistaDona.Count > 32)
        {
            CacheLapizPistaDona.Clear();
        }
        return CacheLapizPistaDona.GetOrAdd(clave, _ => new ImmutablePen((IImmutableBrush?)paleta.FondoPista, grosor));
    }

    private static IPen[] ObtenerLapicesDona(double grosor, PaletaTemaGrafico paleta)
    {
        var clave = ClaveDona(grosor, paleta);
        if (CacheLapicesDona.Count > 32)
        {
            CacheLapicesDona.Clear();
        }
        return CacheLapicesDona.GetOrAdd(clave, _ => paleta.PincelesDona
            .Select(p => (IPen)new ImmutablePen((IImmutableBrush?)p, grosor, lineCap: PenLineCap.Flat))
            .ToArray());
    }

    internal static long CalcularTopeRedondeado(long maxRaw)
    {
        if (maxRaw <= 10)
        {
            return Math.Max(4, maxRaw);
        }
        if (maxRaw >= 9_000_000_000_000_000_000L)
        {
            return long.MaxValue;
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
        var resultado = Math.Ceiling(multiplo * potencia);
        if (resultado >= long.MaxValue || double.IsInfinity(resultado) || double.IsNaN(resultado))
        {
            return long.MaxValue;
        }
        return Math.Max(maxRaw, (long)resultado);
    }

    private static Point Polar(Point c, double r, double degrees)
    {
        var angle = Math.PI * degrees / 180;
        return new Point(c.X + Math.Cos(angle) * r, c.Y + Math.Sin(angle) * r);
    }

    internal static IReadOnlyList<PuntoTableroDatos> AgruparCategorias(IEnumerable<PuntoTableroDatos> puntos, bool permitirNegativos = false)
    {
        var ordenados = permitirNegativos
            ? puntos.OrderByDescending(static x => NegativoSeguro(x.Valor)).ToArray()
            : puntos.Where(static x => x.Valor > 0).OrderByDescending(static x => x.Valor).ToArray();
        if (ordenados.Length <= 6)
        {
            return ordenados;
        }
        var visibles = ordenados.Take(5).ToList();
        var otros = ordenados.Skip(5).ToArray();
        var cantidadOtros = 0L;
        foreach (var item in otros)
        {
            cantidadOtros += Math.Max(0, item.Cantidad);
        }
        visibles.Add(new PuntoTableroDatos
        {
            Etiqueta = "Otros",
            Categoria = "Otros",
            Valor = SumarSaturado(permitirNegativos
                ? otros.Select(static x => x.Valor)
                : otros.Select(static x => Math.Max(0L, x.Valor))),
            ValorSecundario = SumarSaturado(permitirNegativos
                ? otros.Select(static x => x.ValorSecundario)
                : otros.Select(static x => Math.Max(0L, x.ValorSecundario))),
            ValorTerciario = SumarSaturado(otros.Select(static x => x.ValorTerciario)),
            Cantidad = (int)Math.Min(int.MaxValue, cantidadOtros),
        });
        return visibles;
    }
}

public enum ModoGraficoNativo { Barras, Dona, Linea, Comparativo }

/// <summary>Fila exacta usada por el diálogo accesible de cada gráfico.</summary>
public sealed record FilaDatosGrafico(string Etiqueta, string Categoria, string Valor, string Secundario, string Terciario, string Cantidad, string Unidad);

/// <summary>Elemento visual para la leyenda vertical de la dona.</summary>
public sealed record ItemLeyendaDona(string Etiqueta, string Porcentaje, string Valor, IBrush Color);

/// <summary>Host ligero que instancia únicamente el tipo de gráfico requerido por la serie.</summary>
public sealed class GraficoSerieHost : ContentControl
{
    public static readonly StyledProperty<SerieTableroDatos?> SerieProperty =
        AvaloniaProperty.Register<GraficoSerieHost, SerieTableroDatos?>(nameof(Serie));

    private string? _tipoActual;

    public SerieTableroDatos? Serie
    {
        get => GetValue(SerieProperty);
        set => SetValue(SerieProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SerieProperty)
        {
            ActualizarGrafico();
        }
    }

    private void ActualizarGrafico()
    {
        if (Serie is not { } serie)
        {
            Content = null;
            _tipoActual = null;
            return;
        }

        if (Content is not GraficoNativoBase control || !string.Equals(_tipoActual, serie.Tipo, StringComparison.Ordinal))
        {
            _tipoActual = serie.Tipo;
            control = serie.Tipo switch
            {
                "DONA" => new GraficoDona(),
                "LINEA" => new GraficoLinea(),
                "COMPARATIVA" => new GraficoComparativo(),
                _ => new GraficoBarras(),
            };
            Content = control;
        }

        control.Serie = serie;
    }
}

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
            plot.SetCurrentValue(OpacityProperty, 0.25);
            plot.Serie = Serie;
            var vacio = VisualGraficoNativo.EstaVacia(Serie, Modo);
            IReadOnlyList<PuntoTableroDatos> puntos = Serie is { } serieActual
                ? VisualGraficoNativo.ObtenerPuntosEfectivos(serieActual, Modo)
                : [];
            ToolTip.SetTip(plot, !vacio && Serie is { } serie && puntos.Count > 0
                ? string.Join(Environment.NewLine, puntos.Select(p => $"{p.Etiqueta}: {VisualGraficoNativo.FormatearValor(p.Valor, serie.Unidad)}"))
                : null);
            var descripcion = !vacio && Serie is { Puntos.Count: > 0 } s
                ? $"{s.Titulo}: {puntos.Count} categorías. Use el botón de tabla para consultar valores exactos."
                : "Gráfico sin datos registrados en el período.";
            AutomationProperties.SetName(plot, descripcion);
            ActualizarEscalaYVacio();
            ActualizarTooltipsPorPunto();
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (this.IsAttachedToVisualTree() && PlotControl is { } actual && actual.IsAttachedToVisualTree())
                {
                    actual.SetCurrentValue(OpacityProperty, 1.0);
                }
            });
        }
    }

    private async void AlPulsarVerDatos(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        try
        {
            if (VisualRoot is not Window owner || Serie is not { } serie)
            {
                return;
            }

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
        catch (Exception ex)
        {
            Trace.TraceWarning("Error al abrir la vista tabular del gráfico: {0}", ex.GetType().Name);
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
        var vacio = VisualGraficoNativo.EstaVacia(Serie, Modo);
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
        if (Serie is not { Puntos.Count: > 0 } serie
            || VisualGraficoNativo.EstaVacia(serie, Modo)
            || plot.Bounds.Width <= 16
            || plot.Bounds.Height <= 16)
        {
            return;
        }

        var rect = new Rect(plot.Bounds.Size);
        var puntos = VisualGraficoNativo.ObtenerPuntosEfectivos(serie, Modo);
        var area = VisualGraficoNativo.ObtenerAreaPlot(rect, Modo);
        var (min, max) = VisualGraficoNativo.ObtenerDominio(puntos, Modo);
        var totalDona = puntos.Sum(static p => (double)Math.Max(0L, p.Valor));
        if (Modo == ModoGraficoNativo.Dona && totalDona <= 0)
        {
            return;
        }

        var esIngresosGastos = string.Equals(serie.Clave, "INGRESOS_GASTOS", StringComparison.Ordinal);
        var tieneNeto = puntos.Any(static p => p.ValorTerciario != 0);
        var etiqueta1 = esIngresosGastos ? "Ingresos" : "Entradas";
        var etiqueta2 = esIngresosGastos ? "Gastos" : "Salidas";
        var etiqueta3 = esIngresosGastos ? "Resultado" : "Neto";
        var recorridoDona = 0d;
        for (var indice = 0; indice < puntos.Count; indice++)
        {
            var punto = puntos[indice];
            if (Modo == ModoGraficoNativo.Dona && punto.Valor <= 0)
            {
                continue;
            }

            var textoTip = Modo == ModoGraficoNativo.Comparativo
                ? (tieneNeto
                    ? $"{punto.Etiqueta}\n{etiqueta1}: {VisualGraficoNativo.FormatearValor(punto.Valor, serie.Unidad)}\n{etiqueta2}: {VisualGraficoNativo.FormatearValor(punto.ValorSecundario, serie.Unidad)}\n{etiqueta3}: {VisualGraficoNativo.FormatearValor(punto.ValorTerciario, serie.Unidad)}"
                    : $"{punto.Etiqueta}\n{etiqueta1}: {VisualGraficoNativo.FormatearValor(punto.Valor, serie.Unidad)}\n{etiqueta2}: {VisualGraficoNativo.FormatearValor(punto.ValorSecundario, serie.Unidad)}")
                : $"{punto.Etiqueta}: {VisualGraficoNativo.FormatearValor(punto.Valor, serie.Unidad)}";

            if (Modo == ModoGraficoNativo.Comparativo)
            {
                var yCero = VisualGraficoNativo.PosicionY(area, 0L, min, max);
                var y1 = VisualGraficoNativo.PosicionY(area, punto.Valor, min, max);
                var y2 = VisualGraficoNativo.PosicionY(area, punto.ValorSecundario, min, max);
                var y3 = VisualGraficoNativo.PosicionY(area, punto.ValorTerciario, min, max);
                var yMin = Math.Min(Math.Min(yCero, y1), Math.Min(y2, y3)) - 10;
                var yMax = Math.Max(Math.Max(yCero, y1), Math.Max(y2, y3)) + 10;
                var anchoBanda = Math.Max(26, area.Width / puntos.Count);
                var xCentro = area.Left + (indice + 0.5) * area.Width / puntos.Count;
                var xIzq = Math.Clamp(xCentro - anchoBanda / 2, 0, Math.Max(0, rect.Width - anchoBanda));
                var top = Math.Clamp(yMin, 0, Math.Max(0, rect.Height - 26));
                var alto = Math.Clamp(yMax - top, 26, Math.Max(26, rect.Height - top));
                var objetivoComp = new Border { Width = anchoBanda, Height = alto, Background = Brushes.Transparent };
                ToolTip.SetTip(objetivoComp, textoTip);
                Canvas.SetLeft(objetivoComp, xIzq);
                Canvas.SetTop(objetivoComp, top);
                lienzo.Children.Add(objetivoComp);
                continue;
            }

            double x;
            double y;
            if (Modo == ModoGraficoNativo.Dona)
            {
                var sweep = 360d * Math.Max(0L, punto.Valor) / totalDona;
                var angle = (recorridoDona + sweep / 2 - 90) * Math.PI / 180;
                var grosor = Math.Clamp(Math.Min(rect.Width, rect.Height) * 0.14, 16, 26);
                var radio = Math.Max(24, Math.Min(rect.Width, rect.Height) * 0.42 - grosor / 2);
                x = rect.Width / 2 + Math.Cos(angle) * radio;
                y = rect.Height / 2 + Math.Sin(angle) * radio;
                recorridoDona += sweep;
            }
            else if (Modo == ModoGraficoNativo.Linea)
            {
                x = puntos.Count < 2 ? area.Center.X : area.Left + area.Width * indice / (puntos.Count - 1d);
                y = VisualGraficoNativo.PosicionY(area, punto.Valor, min, max);
            }
            else
            {
                x = area.Left + (indice + 0.5) * area.Width / puntos.Count;
                y = VisualGraficoNativo.PosicionY(area, punto.Valor, min, max);
            }

            var objetivo = new Border { Width = 26, Height = 26, Background = Brushes.Transparent };
            ToolTip.SetTip(objetivo, textoTip);
            Canvas.SetLeft(objetivo, Math.Clamp(x - 13, 0, Math.Max(0, rect.Width - 26)));
            Canvas.SetTop(objetivo, Math.Clamp(y - 13, 0, Math.Max(0, rect.Height - 26)));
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
