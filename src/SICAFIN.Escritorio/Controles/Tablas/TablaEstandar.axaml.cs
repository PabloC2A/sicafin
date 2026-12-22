using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace SICAFIN.Escritorio.Controles.Tablas;

/// <summary>
/// Tabla estándar con encabezado fijo de marca, sincronización automática de ancho mínimo
/// y pie opcional para paginación (migrada 1:1 de <c>StandardTable</c>).
///</summary>
public sealed partial class TablaEstandar : UserControl
{
    /// <summary>Propiedad de solo lectura con el ancho calculado del contenido de columnas.</summary>
    public static readonly DirectProperty<TablaEstandar, double> AnchoContenidoProperty =
        AvaloniaProperty.RegisterDirect<TablaEstandar, double>(nameof(AnchoContenido), tabla => tabla.AnchoContenido);

    /// <summary>Propiedad del ancho mínimo compartido que evita comprimir columnas.</summary>
    public static readonly StyledProperty<double> AnchoMinimoContenidoProperty =
        AvaloniaProperty.Register<TablaEstandar, double>(nameof(AnchoMinimoContenido), 0);

    /// <summary>Limita las filas al espacio disponible para permitir desplazamiento interno.</summary>
    public static readonly StyledProperty<bool> DesplazamientoVerticalInternoProperty =
        AvaloniaProperty.Register<TablaEstandar, bool>(nameof(DesplazamientoVerticalInterno));

    /// <summary>Activa el diseño con filas acotadas y pie fijo.</summary>
    public bool DesplazamientoVerticalInterno
    {
        get => GetValue(DesplazamientoVerticalInternoProperty);
        set => SetValue(DesplazamientoVerticalInternoProperty, value);
    }

    /// <summary>Propiedad de la cabecera de columnas de la tabla.</summary>
    public static readonly StyledProperty<object?> EncabezadoProperty =
        AvaloniaProperty.Register<TablaEstandar, object?>(nameof(Encabezado));

    /// <summary>Propiedad del bloque de filas de la tabla.</summary>
    public static readonly StyledProperty<object?> FilasProperty =
        AvaloniaProperty.Register<TablaEstandar, object?>(nameof(Filas));

    /// <summary>Propiedad del pie opcional fuera del área desplazable.</summary>
    public static readonly StyledProperty<Control?> PieProperty =
        AvaloniaProperty.Register<TablaEstandar, Control?>(nameof(Pie));

    private readonly ScrollViewer? _visor;
    private double _anchoContenido;

    /// <summary>Inicializa la tabla estándar y conecta la sincronización del visor.</summary>
    public TablaEstandar()
    {
        InitializeComponent();
        _visor = this.FindControl<ScrollViewer>("VisorTabla");

    }

    /// <summary>Ancho efectivo compartido entre la cabecera y las filas.</summary>
    public double AnchoContenido => _anchoContenido;

    /// <summary>Ancho mínimo compartido que impide comprimir columnas en ventanas estrechas.</summary>
    public double AnchoMinimoContenido
    {
        get => GetValue(AnchoMinimoContenidoProperty);
        set => SetValue(AnchoMinimoContenidoProperty, value);
    }

    /// <summary>Contenido mostrado en la franja superior de columnas.</summary>
    public object? Encabezado
    {
        get => GetValue(EncabezadoProperty);
        set => SetValue(EncabezadoProperty, value);
    }

    /// <summary>Listado o contenido de filas de la tabla.</summary>
    public object? Filas
    {
        get => GetValue(FilasProperty);
        set => SetValue(FilasProperty, value);
    }

    /// <summary>Control opcional colocado en el pie fijo de la tabla.</summary>
    public Control? Pie
    {
        get => GetValue(PieProperty);
        set => SetValue(PieProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DesplazamientoVerticalInternoProperty)
        {
            if (this.FindControl<Grid>("Distribucion") is { } distribucion)
            {
                distribucion.RowDefinitions = new RowDefinitions(DesplazamientoVerticalInterno ? "*,Auto" : "Auto,Auto");
            }

            if (this.FindControl<Grid>("ContenidoTabla") is { } contenido)
            {
                contenido.RowDefinitions = new RowDefinitions(DesplazamientoVerticalInterno ? "Auto,*" : "Auto,Auto");
            }
        }

        if (change.Property == EncabezadoProperty && Encabezado is Grid grilla)
        {
            ActualizarAnchoMinimo(grilla);
        }

        if (change.Property == BoundsProperty || change.Property == AnchoMinimoContenidoProperty)
        {
            ActualizarAnchoContenido();
        }
    }

    /// <inheritdoc />
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (Encabezado is Grid grilla)
        {
            ActualizarAnchoMinimo(grilla);
        }

        ActualizarAnchoContenido();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (_visor is not null)
        {
            _visor.ScrollChanged += AlCambiarDesplazamiento;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_visor is not null)
        {
            _visor.ScrollChanged -= AlCambiarDesplazamiento;
        }

        base.OnDetachedFromVisualTree(e);
    }

    private void AlCambiarDesplazamiento(object? sender, ScrollChangedEventArgs e)
    {
        if (e.ViewportDelta.X != 0)
        {
            ActualizarAnchoContenido();
        }
    }

    private void ActualizarAnchoMinimo(Grid grilla)
    {
        double minimo = 32 + (Math.Max(0, grilla.ColumnDefinitions.Count - 1) * grilla.ColumnSpacing);
        foreach (var columna in grilla.ColumnDefinitions)
        {
            minimo += Math.Max(columna.MinWidth, columna.Width.IsAbsolute ? columna.Width.Value : 0);
        }

        SetCurrentValue(AnchoMinimoContenidoProperty, Math.Max(AnchoMinimoContenido, minimo));
    }

    private void ActualizarAnchoContenido()
    {
        var disponible = _visor is { Viewport.Width: > 0 } ? _visor.Viewport.Width : Bounds.Width - 2;
        SetAndRaise(AnchoContenidoProperty, ref _anchoContenido, Math.Max(AnchoMinimoContenido, disponible));
    }
}
