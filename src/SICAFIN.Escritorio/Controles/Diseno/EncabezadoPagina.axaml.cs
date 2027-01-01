using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using FluentAvalonia.UI.Controls;
using SICAFIN.Escritorio.Controles.Primitivos;

namespace SICAFIN.Escritorio.Controles.Diseno;

/// <summary>
/// Encabezado de página adaptable con ruta de navegación, barra de acento, subtítulo y
/// acciones primaria y secundaria desacopladas de cualquier gestor de navegación concreto.
///</summary>
public sealed partial class EncabezadoPagina : UserControl
{
    /// <summary>Propiedad del título visible de la página.</summary>
    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<EncabezadoPagina, string>(nameof(Titulo), string.Empty);

    /// <summary>Propiedad de la ruta de navegación separada por <c>›</c>.</summary>
    public static readonly StyledProperty<string> RutaNavegacionProperty =
        AvaloniaProperty.Register<EncabezadoPagina, string>(nameof(RutaNavegacion), string.Empty);

    /// <summary>Propiedad del comando ejecutado al pulsar un nivel previo de la ruta.</summary>
    public static readonly StyledProperty<ICommand?> ComandoRutaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, ICommand?>(nameof(ComandoRuta));

    /// <summary>Propiedad de solo lectura con los segmentos visibles de la ruta de navegación.</summary>
    public static readonly DirectProperty<EncabezadoPagina, IReadOnlyList<string>> SegmentosRutaProperty =
        AvaloniaProperty.RegisterDirect<EncabezadoPagina, IReadOnlyList<string>>(
            nameof(SegmentosRuta), encabezado => encabezado.SegmentosRuta);

    /// <summary>Acción opcional para abrir la guía de la pantalla activa.</summary>
    public static readonly StyledProperty<ICommand?> ComandoGuiaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, ICommand?>(nameof(ComandoGuia));

    /// <summary>Acción opcional para actualizar los datos de la pantalla activa.</summary>
    public static readonly StyledProperty<ICommand?> ComandoRecargarProperty =
        AvaloniaProperty.Register<EncabezadoPagina, ICommand?>(nameof(ComandoRecargar));

    /// <summary>Indica si se muestra la acción de recarga cuando hay un comando.</summary>
    public static readonly StyledProperty<bool> MostrarRecargaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, bool>(nameof(MostrarRecarga), true);

    /// <summary>Indica si la pantalla permite usar la acción de recarga.</summary>
    public static readonly StyledProperty<bool> PermitirRecargaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, bool>(nameof(PermitirRecarga), true);

    /// <summary>Indica si la pantalla está ejecutando una recarga de datos.</summary>
    public static readonly StyledProperty<bool> EstaRecargandoProperty =
        AvaloniaProperty.Register<EncabezadoPagina, bool>(nameof(EstaRecargando));

    /// <summary>Propiedad del subtítulo descriptivo bajo el título.</summary>
    public static readonly StyledProperty<string> SubtituloProperty =
        AvaloniaProperty.Register<EncabezadoPagina, string>(nameof(Subtitulo), string.Empty);

    /// <summary>Propiedad de etiqueta de la acción primaria.</summary>
    public static readonly StyledProperty<string> TextoAccionPrimariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, string>(nameof(TextoAccionPrimaria), string.Empty);

    /// <summary>Propiedad del comando ejecutado por la acción primaria.</summary>
    public static readonly StyledProperty<ICommand?> ComandoAccionPrimariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, ICommand?>(nameof(ComandoAccionPrimaria));

    /// <summary>Propiedad de parámetro opcional enviado a <see cref="ComandoAccionPrimaria"/>.</summary>
    public static readonly StyledProperty<object?> ParametroAccionPrimariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, object?>(nameof(ParametroAccionPrimaria));

    /// <summary>Propiedad del icono vectorial de la acción primaria.</summary>
    public static readonly StyledProperty<IconoSicafin> IconoAccionPrimariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, IconoSicafin>(nameof(IconoAccionPrimaria), IconoSicafin.Agregar);

    /// <summary>Propiedad que habilita mostrar el botón de acción primaria.</summary>
    public static readonly StyledProperty<bool> MostrarAccionPrimariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, bool>(nameof(MostrarAccionPrimaria), true);

    /// <summary>Propiedad de etiqueta de la acción secundaria.</summary>
    public static readonly StyledProperty<string> TextoAccionSecundariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, string>(nameof(TextoAccionSecundaria), string.Empty);

    /// <summary>Propiedad del comando ejecutado por la acción secundaria.</summary>
    public static readonly StyledProperty<ICommand?> ComandoAccionSecundariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, ICommand?>(nameof(ComandoAccionSecundaria));

    /// <summary>Propiedad de parámetro opcional enviado a <see cref="ComandoAccionSecundaria"/>.</summary>
    public static readonly StyledProperty<object?> ParametroAccionSecundariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, object?>(nameof(ParametroAccionSecundaria));

    /// <summary>Propiedad del icono vectorial de la acción secundaria.</summary>
    public static readonly StyledProperty<IconoSicafin> IconoAccionSecundariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, IconoSicafin>(nameof(IconoAccionSecundaria), IconoSicafin.Actualizar);

    /// <summary>Propiedad que habilita mostrar el botón de acción secundaria.</summary>
    public static readonly StyledProperty<bool> MostrarAccionSecundariaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, bool>(nameof(MostrarAccionSecundaria), false);

    /// <summary>Propiedad de acciones visuales adicionales colocadas antes de los botones estándar.</summary>
    public static readonly StyledProperty<object?> AccionesAdicionalesProperty =
        AvaloniaProperty.Register<EncabezadoPagina, object?>(nameof(AccionesAdicionales));

    /// <summary>Título de la página.</summary>
    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    /// <summary>Ruta jerárquica (por ejemplo <c>Inicio › Socios › Personas</c>).</summary>
    public string RutaNavegacion
    {
        get => GetValue(RutaNavegacionProperty);
        set => SetValue(RutaNavegacionProperty, value);
    }

    /// <summary>Comando opcional de la guía contextual.</summary>
    public ICommand? ComandoGuia
    {
        get => GetValue(ComandoGuiaProperty);
        set => SetValue(ComandoGuiaProperty, value);
    }

    /// <summary>Comando opcional para actualizar los datos de la pantalla.</summary>
    public ICommand? ComandoRecargar
    {
        get => GetValue(ComandoRecargarProperty);
        set => SetValue(ComandoRecargarProperty, value);
    }

    /// <summary>Visibilidad de la recarga cuando se ha asignado un comando.</summary>
    public bool MostrarRecarga
    {
        get => GetValue(MostrarRecargaProperty);
        set => SetValue(MostrarRecargaProperty, value);
    }

    /// <summary>Permite la recarga cuando no se está ejecutando.</summary>
    public bool PermitirRecarga
    {
        get => GetValue(PermitirRecargaProperty);
        set => SetValue(PermitirRecargaProperty, value);
    }

    /// <summary>Indica si hay una recarga de datos en curso.</summary>
    public bool EstaRecargando
    {
        get => GetValue(EstaRecargandoProperty);
        set => SetValue(EstaRecargandoProperty, value);
    }

    /// <summary>Comando ejecutado al pulsar un segmento previo de <see cref="RutaNavegacion"/>.</summary>
    public ICommand? ComandoRuta
    {
        get => GetValue(ComandoRutaProperty);
        set => SetValue(ComandoRutaProperty, value);
    }

    /// <summary>Segmentos visibles de la ruta de navegación.</summary>
    public IReadOnlyList<string> SegmentosRuta => _segmentosRuta;

    /// <summary>Subtítulo descriptivo de la pantalla.</summary>
    public string Subtitulo
    {
        get => GetValue(SubtituloProperty);
        set => SetValue(SubtituloProperty, value);
    }

    /// <summary>Etiqueta del botón de acción primaria.</summary>
    public string TextoAccionPrimaria
    {
        get => GetValue(TextoAccionPrimariaProperty);
        set => SetValue(TextoAccionPrimariaProperty, value);
    }

    /// <summary>Comando de la acción primaria.</summary>
    public ICommand? ComandoAccionPrimaria
    {
        get => GetValue(ComandoAccionPrimariaProperty);
        set => SetValue(ComandoAccionPrimariaProperty, value);
    }

    /// <summary>Parámetro opcional de la acción primaria.</summary>
    public object? ParametroAccionPrimaria
    {
        get => GetValue(ParametroAccionPrimariaProperty);
        set => SetValue(ParametroAccionPrimariaProperty, value);
    }

    /// <summary>Icono vectorial de la acción primaria.</summary>
    public IconoSicafin IconoAccionPrimaria
    {
        get => GetValue(IconoAccionPrimariaProperty);
        set => SetValue(IconoAccionPrimariaProperty, value);
    }

    /// <summary>Indica si el botón primario se muestra cuando tiene texto.</summary>
    public bool MostrarAccionPrimaria
    {
        get => GetValue(MostrarAccionPrimariaProperty);
        set => SetValue(MostrarAccionPrimariaProperty, value);
    }

    /// <summary>Etiqueta del botón de acción secundaria.</summary>
    public string TextoAccionSecundaria
    {
        get => GetValue(TextoAccionSecundariaProperty);
        set => SetValue(TextoAccionSecundariaProperty, value);
    }

    /// <summary>Comando de la acción secundaria.</summary>
    public ICommand? ComandoAccionSecundaria
    {
        get => GetValue(ComandoAccionSecundariaProperty);
        set => SetValue(ComandoAccionSecundariaProperty, value);
    }

    /// <summary>Parámetro opcional de la acción secundaria.</summary>
    public object? ParametroAccionSecundaria
    {
        get => GetValue(ParametroAccionSecundariaProperty);
        set => SetValue(ParametroAccionSecundariaProperty, value);
    }

    /// <summary>Icono vectorial de la acción secundaria.</summary>
    public IconoSicafin IconoAccionSecundaria
    {
        get => GetValue(IconoAccionSecundariaProperty);
        set => SetValue(IconoAccionSecundariaProperty, value);
    }

    /// <summary>Indica si el botón secundario se muestra cuando tiene texto.</summary>
    public bool MostrarAccionSecundaria
    {
        get => GetValue(MostrarAccionSecundariaProperty);
        set => SetValue(MostrarAccionSecundariaProperty, value);
    }

    /// <summary>Contenido adicional en la barra de acciones.</summary>
    public object? AccionesAdicionales
    {
        get => GetValue(AccionesAdicionalesProperty);
        set => SetValue(AccionesAdicionalesProperty, value);
    }

    /// <summary>Inicializa un nuevo encabezado de página.</summary>
    public EncabezadoPagina()
    {
        InitializeComponent();
        ActualizarVisibilidad();
        ActualizarRuta();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == RutaNavegacionProperty)
        {
            ActualizarRuta();
        }

        if (change.Property == BoundsProperty)
        {
            ActualizarDisposicionAdaptable();
        }

        if (change.Property == MostrarAccionPrimariaProperty
            || change.Property == TextoAccionPrimariaProperty
            || change.Property == ComandoAccionPrimariaProperty
            || change.Property == MostrarAccionSecundariaProperty
            || change.Property == TextoAccionSecundariaProperty
            || change.Property == ComandoAccionSecundariaProperty
            || change.Property == SubtituloProperty)
        {
            ActualizarVisibilidad();
        }
    }

    private void ActualizarDisposicionAdaptable()
    {
        var disposicion = this.FindControl<Grid>("DisposicionEncabezado");
        var acciones = this.FindControl<WrapPanel>("AccionesEncabezado");
        if (disposicion is null || acciones is null)
        {
            return;
        }

        var compacto = Bounds.Width > 0 && Bounds.Width < 720;
        if (disposicion.ColumnDefinitions.Count != (compacto ? 1 : 2))
        {
            disposicion.ColumnDefinitions = new ColumnDefinitions(compacto ? "*" : "*,Auto");
            disposicion.RowDefinitions = new RowDefinitions(compacto ? "Auto,Auto" : "Auto");
            disposicion.RowSpacing = compacto ? 12 : 0;
        }

        Grid.SetColumn(acciones, compacto ? 0 : 1);
        Grid.SetRow(acciones, compacto ? 1 : 0);
        acciones.HorizontalAlignment = compacto ? HorizontalAlignment.Left : HorizontalAlignment.Right;
    }

    private void ActualizarVisibilidad()
    {
        if (this.FindControl<Button>("BotonPrimario") is { } primario)
        {
            primario.IsVisible = MostrarAccionPrimaria
                && !string.IsNullOrWhiteSpace(TextoAccionPrimaria)
                && ComandoAccionPrimaria is not null;
        }

        if (this.FindControl<Button>("BotonSecundario") is { } secundario)
        {
            secundario.IsVisible = MostrarAccionSecundaria
                && !string.IsNullOrWhiteSpace(TextoAccionSecundaria)
                && ComandoAccionSecundaria is not null;
        }

        if (this.FindControl<TextBlock>("TextoSubtitulo") is { } subtitulo)
        {
            subtitulo.IsVisible = !string.IsNullOrWhiteSpace(Subtitulo);
        }
    }

    private void ActualizarRuta()
    {
        var segmentos = string.IsNullOrWhiteSpace(RutaNavegacion)
            ? Array.Empty<string>()
            : RutaNavegacion.Split('›', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        SetAndRaise(SegmentosRutaProperty, ref _segmentosRuta, segmentos);
        if (this.FindControl<FABreadcrumbBar>("EnlacesRuta") is { } ruta)
        {
            ruta.IsVisible = segmentos.Length > 0;
        }
    }

    private void OnRutaItemClicked(FABreadcrumbBar sender, FABreadcrumbBarItemClickedEventArgs args)
    {
        if (args.Item is not string segmento || ComandoRuta is not { } comando)
        {
            return;
        }

        if (comando.CanExecute(segmento))
        {
            comando.Execute(segmento);
        }
    }

    private IReadOnlyList<string> _segmentosRuta = Array.Empty<string>();
}
