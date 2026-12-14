using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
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

    /// <summary>Acción opcional para abrir la guía de la pantalla activa.</summary>
    public static readonly StyledProperty<ICommand?> ComandoGuiaProperty =
        AvaloniaProperty.Register<EncabezadoPagina, ICommand?>(nameof(ComandoGuia));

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

    /// <summary>Comando ejecutado al pulsar un segmento previo de <see cref="RutaNavegacion"/>.</summary>
    public ICommand? ComandoRuta
    {
        get => GetValue(ComandoRutaProperty);
        set => SetValue(ComandoRutaProperty, value);
    }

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
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ComandoRutaProperty || change.Property == RutaNavegacionProperty)
        {
            ActualizarEnlacesRuta();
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

    /// <inheritdoc />
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        ActualizarEnlacesRuta();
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

    private void ActualizarEnlacesRuta()
    {
        var panel = this.FindControl<WrapPanel>("EnlacesRuta");
        if (panel is null)
        {
            return;
        }

        panel.Children.Clear();
        var activo = !string.IsNullOrWhiteSpace(RutaNavegacion);
        panel.IsVisible = activo;
        if (!activo)
        {
            return;
        }

        var partes = RutaNavegacion.Split('›', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < partes.Length; i++)
        {
            if (i > 0)
            {
                panel.Children.Add(CrearEtiqueta(" › "));
            }

            if (i == partes.Length - 1 || ComandoRuta is null)
            {
                panel.Children.Add(CrearEtiqueta(partes[i]));
                continue;
            }

            var boton = new Button
            {
                Content = partes[i],
                Padding = new Thickness(4, 2),
                MinHeight = 24,
                MinWidth = 24,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Command = ComandoRuta,
                CommandParameter = partes[i],
            };
            boton.Classes.Add("enlace-ruta");
            boton.Bind(FontSizeProperty, new DynamicResourceExtension("TamanoTextoLeyenda"));
            boton.Bind(ForegroundProperty, new DynamicResourceExtension("ColorTextoSecundario"));
            AutomationProperties.SetName(boton, "Ir a " + partes[i]);
            ToolTip.SetTip(boton, "Ir a " + partes[i]);
            panel.Children.Add(boton);
        }
    }

    private static TextBlock CrearEtiqueta(string texto)
    {
        var etiqueta = new TextBlock
        {
            Text = texto,
            VerticalAlignment = VerticalAlignment.Center,
        };
        etiqueta.Bind(TextBlock.FontSizeProperty, new DynamicResourceExtension("TamanoTextoLeyenda"));
        etiqueta.Bind(TextBlock.ForegroundProperty, new DynamicResourceExtension("ColorTextoSecundario"));
        return etiqueta;
    }
}
