using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Controles.Primitivos;

/// <summary>
/// Tarjeta informativa para listados o vistas sin registros disponibles, con acción primaria opcional.
/// </summary>
public sealed partial class EstadoVacio : UserControl
{
    /// <summary>Propiedad de icono vectorial mostrado en la cabecera.</summary>
    public static readonly StyledProperty<IconoSicafin> IconoProperty =
        AvaloniaProperty.Register<EstadoVacio, IconoSicafin>(nameof(Icono), IconoSicafin.BandejaVacia);

    /// <summary>Propiedad del título principal.</summary>
    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<EstadoVacio, string>(nameof(Titulo), "Sin registros");

    /// <summary>Propiedad del mensaje explicativo.</summary>
    public static readonly StyledProperty<string> MensajeProperty =
        AvaloniaProperty.Register<EstadoVacio, string>(nameof(Mensaje), "No hay datos para mostrar con los filtros actuales.");

    /// <summary>Propiedad de etiqueta del botón de acción opcional.</summary>
    public static readonly StyledProperty<string> TextoAccionProperty =
        AvaloniaProperty.Register<EstadoVacio, string>(nameof(TextoAccion), string.Empty);

    /// <summary>Propiedad del comando ejecutado por el botón de acción.</summary>
    public static readonly StyledProperty<ICommand?> ComandoAccionProperty =
        AvaloniaProperty.Register<EstadoVacio, ICommand?>(nameof(ComandoAccion));

    /// <summary>Propiedad de parámetro opcional enviado a <see cref="ComandoAccion"/>.</summary>
    public static readonly StyledProperty<object?> ParametroAccionProperty =
        AvaloniaProperty.Register<EstadoVacio, object?>(nameof(ParametroAccion));

    /// <summary>Propiedad que habilita mostrar el botón de acción cuando existe comando y texto.</summary>
    public static readonly StyledProperty<bool> MostrarAccionProperty =
        AvaloniaProperty.Register<EstadoVacio, bool>(nameof(MostrarAccion), true);

    /// <summary>Icono vectorial mostrado en el estado vacío.</summary>
    public IconoSicafin Icono
    {
        get => GetValue(IconoProperty);
        set => SetValue(IconoProperty, value);
    }

    /// <summary>Título principal del estado vacío.</summary>
    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    /// <summary>Mensaje descriptivo del estado vacío.</summary>
    public string Mensaje
    {
        get => GetValue(MensajeProperty);
        set => SetValue(MensajeProperty, value);
    }

    /// <summary>Texto del botón de acción opcional.</summary>
    public string TextoAccion
    {
        get => GetValue(TextoAccionProperty);
        set => SetValue(TextoAccionProperty, value);
    }

    /// <summary>Comando ejecutado al pulsar el botón de acción.</summary>
    public ICommand? ComandoAccion
    {
        get => GetValue(ComandoAccionProperty);
        set => SetValue(ComandoAccionProperty, value);
    }

    /// <summary>Parámetro opcional pasado a <see cref="ComandoAccion"/>.</summary>
    public object? ParametroAccion
    {
        get => GetValue(ParametroAccionProperty);
        set => SetValue(ParametroAccionProperty, value);
    }

    /// <summary>Indica si se permite mostrar el botón de acción.</summary>
    public bool MostrarAccion
    {
        get => GetValue(MostrarAccionProperty);
        set => SetValue(MostrarAccionProperty, value);
    }

    /// <summary>Inicializa un nuevo control de estado vacío.</summary>
    public EstadoVacio()
    {
        InitializeComponent();
        ActualizarVisibilidadAccion();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MostrarAccionProperty
            || change.Property == TextoAccionProperty
            || change.Property == ComandoAccionProperty)
        {
            ActualizarVisibilidadAccion();
        }
    }

    private void ActualizarVisibilidadAccion()
    {
        var boton = this.FindControl<Button>("BotonAccion");
        if (boton is not null)
        {
            boton.IsVisible = MostrarAccion && ComandoAccion is not null && !string.IsNullOrWhiteSpace(TextoAccion);
        }
    }
}
