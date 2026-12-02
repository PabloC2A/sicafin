using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using SICAFIN.Escritorio.Controles.Primitivos;

namespace SICAFIN.Escritorio.Controles.Tarjetas;

/// <summary>
/// Tarjeta de indicador operativo (KPI) con barra lateral de acento, icono vectorial, valor
/// tabular en texto y etiqueta semántica de tendencia sin aritmética financiera en cliente.
/// </summary>
public sealed partial class TarjetaKpi : UserControl
{
    /// <summary>Propiedad del icono vectorial mostrado junto a la etiqueta.</summary>
    public static readonly StyledProperty<IconoSicafin> IconoProperty =
        AvaloniaProperty.Register<TarjetaKpi, IconoSicafin>(nameof(Icono), IconoSicafin.Indicador);

    /// <summary>Propiedad del título corto del indicador.</summary>
    public static readonly StyledProperty<string> EtiquetaProperty =
        AvaloniaProperty.Register<TarjetaKpi, string>(nameof(Etiqueta), string.Empty);

    /// <summary>Propiedad del valor formateado para presentación.</summary>
    public static readonly StyledProperty<string?> ValorProperty =
        AvaloniaProperty.Register<TarjetaKpi, string?>(nameof(Valor));

    /// <summary>Propiedad del detalle complementario bajo el valor.</summary>
    public static readonly StyledProperty<string?> SubtextoProperty =
        AvaloniaProperty.Register<TarjetaKpi, string?>(nameof(Subtexto));

    /// <summary>Propiedad del texto descriptivo de tendencia.</summary>
    public static readonly StyledProperty<string?> TextoTendenciaProperty =
        AvaloniaProperty.Register<TarjetaKpi, string?>(nameof(TextoTendencia));

    /// <summary>Propiedad del tipo semántico de tendencia.</summary>
    public static readonly StyledProperty<string> TipoTendenciaProperty =
        AvaloniaProperty.Register<TarjetaKpi, string>(nameof(TipoTendencia), "neutra");

    /// <summary>Propiedad del pincel opcional de acento para la barra lateral.</summary>
    public static readonly StyledProperty<IBrush?> AcentoProperty =
        AvaloniaProperty.Register<TarjetaKpi, IBrush?>(nameof(Acento));

    private BindingExpressionBase? _suscripcionAcento;
    private BindingExpressionBase? _suscripcionTendencia;

    /// <summary>Icono vectorial mostrado en el encabezado de la tarjeta.</summary>
    public IconoSicafin Icono
    {
        get => GetValue(IconoProperty);
        set => SetValue(IconoProperty, value);
    }

    /// <summary>Etiqueta descriptiva del indicador.</summary>
    public string Etiqueta
    {
        get => GetValue(EtiquetaProperty);
        set => SetValue(EtiquetaProperty, value);
    }

    /// <summary>Valor formateado recibido desde el servicio.</summary>
    public string? Valor
    {
        get => GetValue(ValorProperty);
        set => SetValue(ValorProperty, value);
    }

    /// <summary>Subtexto informativo bajo el valor.</summary>
    public string? Subtexto
    {
        get => GetValue(SubtextoProperty);
        set => SetValue(SubtextoProperty, value);
    }

    /// <summary>Texto de tendencia mostrado al pie de la tarjeta.</summary>
    public string? TextoTendencia
    {
        get => GetValue(TextoTendenciaProperty);
        set => SetValue(TextoTendenciaProperty, value);
    }

    /// <summary>Tipo semántico (<c>positiva</c>, <c>negativa</c>, <c>advertencia</c>, <c>neutra</c>).</summary>
    public string TipoTendencia
    {
        get => GetValue(TipoTendenciaProperty);
        set => SetValue(TipoTendenciaProperty, value);
    }

    /// <summary>Pincel opcional para la barra lateral de acento.</summary>
    public IBrush? Acento
    {
        get => GetValue(AcentoProperty);
        set => SetValue(AcentoProperty, value);
    }

    /// <summary>Inicializa una nueva tarjeta KPI.</summary>
    public TarjetaKpi()
    {
        InitializeComponent();
        ActualizarAcento();
        ActualizarTendencia();
        ActualThemeVariantChanged += (_, _) =>
        {
            ActualizarAcento();
            ActualizarTendencia();
        };
    }

    /// <inheritdoc />
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        ActualizarAcento();
        ActualizarTendencia();
    }

    /// <inheritdoc />
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        _suscripcionAcento?.Dispose();
        _suscripcionAcento = null;
        _suscripcionTendencia?.Dispose();
        _suscripcionTendencia = null;
        base.OnUnloaded(e);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AcentoProperty)
        {
            ActualizarAcento();
        }
        else if (change.Property == TipoTendenciaProperty)
        {
            ActualizarTendencia();
        }
    }

    private void ActualizarAcento()
    {
        if (this.FindControl<Border>("BarraAcento") is not { } barra)
        {
            return;
        }

        _suscripcionAcento?.Dispose();
        _suscripcionAcento = null;

        if (Acento is { } pincel)
        {
            barra.Background = pincel;
            return;
        }

        _suscripcionAcento = barra.Bind(Border.BackgroundProperty, new DynamicResourceExtension("ColorSecundario"));
    }

    private void ActualizarTendencia()
    {
        if (this.FindControl<TextBlock>("TextoTendenciaBloque") is not { } texto)
        {
            return;
        }

        _suscripcionTendencia?.Dispose();
        _suscripcionTendencia = null;

        var claveRecurso = (TipoTendencia ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "positiva" or "alza" or "exito" => "ColorExitoOscuro",
            "negativa" or "baja" or "error" => "ColorTextoError",
            "advertencia" or "alerta" => "ColorTextoAdvertencia",
            _ => "ColorTextoSecundario",
        };

        _suscripcionTendencia = texto.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension(claveRecurso));
    }
}
