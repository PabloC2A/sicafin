using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Encabezado estándar para modales y paneles laterales de formulario.</summary>
public sealed partial class EncabezadoDialogo : UserControl
{
    /// <summary>Propiedad del título del diálogo.</summary>
    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<EncabezadoDialogo, string>(nameof(Titulo), string.Empty);

    /// <summary>Propiedad del subtítulo explicativo del diálogo.</summary>
    public static readonly StyledProperty<string> SubtituloProperty =
        AvaloniaProperty.Register<EncabezadoDialogo, string>(nameof(Subtitulo), string.Empty);

    /// <summary>Propiedad del comando ejecutado al pulsar cerrar.</summary>
    public static readonly StyledProperty<ICommand?> ComandoCerrarProperty =
        AvaloniaProperty.Register<EncabezadoDialogo, ICommand?>(nameof(ComandoCerrar));

    /// <summary>Propiedad que controla si se muestra el botón de cierre superior.</summary>
    public static readonly StyledProperty<bool> MostrarCerrarProperty =
        AvaloniaProperty.Register<EncabezadoDialogo, bool>(nameof(MostrarCerrar), true);

    /// <summary>Inicializa el encabezado de diálogo.</summary>
    public EncabezadoDialogo()
    {
        InitializeComponent();
        ActualizarSubtitulo();
    }

    /// <summary>Título principal del diálogo.</summary>
    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    /// <summary>Subtítulo descriptivo bajo el título.</summary>
    public string Subtitulo
    {
        get => GetValue(SubtituloProperty);
        set => SetValue(SubtituloProperty, value);
    }

    /// <summary>Comando ejecutado al pulsar el botón cerrar.</summary>
    public ICommand? ComandoCerrar
    {
        get => GetValue(ComandoCerrarProperty);
        set => SetValue(ComandoCerrarProperty, value);
    }

    /// <summary>Indica si se muestra el botón de cierre.</summary>
    public bool MostrarCerrar
    {
        get => GetValue(MostrarCerrarProperty);
        set => SetValue(MostrarCerrarProperty, value);
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SubtituloProperty)
        {
            ActualizarSubtitulo();
        }
    }

    private void ActualizarSubtitulo()
    {
        if (this.FindControl<TextBlock>("TextoSubtitulo") is { } subtitulo)
        {
            subtitulo.IsVisible = !string.IsNullOrWhiteSpace(Subtitulo);
        }
    }
}
