using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Material.Icons;
using Material.Icons.Avalonia;

namespace SICAFIN.Escritorio.Controles.Primitivos;

/// <summary>
/// Contenido combinado de icono Material y texto para botones y encabezados institucionales.
/// </summary>
public sealed partial class EtiquetaIcono : UserControl
{
    /// <summary>Propiedad del icono Material mostrado.</summary>
    public static readonly StyledProperty<MaterialIconKind> IconoProperty =
        AvaloniaProperty.Register<EtiquetaIcono, MaterialIconKind>(nameof(Icono), MaterialIconKind.HelpCircleOutline);

    /// <summary>Propiedad del texto mostrado junto al icono.</summary>
    public static readonly StyledProperty<string> TextoProperty =
        AvaloniaProperty.Register<EtiquetaIcono, string>(nameof(Texto), string.Empty);

    /// <summary>Propiedad del pincel explícito aplicado al icono.</summary>
    public static readonly StyledProperty<IBrush?> PincelIconoProperty =
        AvaloniaProperty.Register<EtiquetaIcono, IBrush?>(nameof(PincelIcono));

    /// <summary>Propiedad del tamaño en píxeles del icono.</summary>
    public static readonly StyledProperty<double> TamanoIconoProperty =
        AvaloniaProperty.Register<EtiquetaIcono, double>(nameof(TamanoIcono), 18);

    /// <summary>Propiedad del espacio horizontal entre icono y texto.</summary>
    public static readonly StyledProperty<double> SeparacionProperty =
        AvaloniaProperty.Register<EtiquetaIcono, double>(nameof(Separacion), 6);

    /// <summary>Propiedad que define si el texto usa peso seminegrita.</summary>
    public static readonly StyledProperty<bool> NegritaProperty =
        AvaloniaProperty.Register<EtiquetaIcono, bool>(nameof(Negrita), true);

    /// <summary>Icono Material mostrado a la izquierda del texto.</summary>
    public MaterialIconKind Icono
    {
        get => GetValue(IconoProperty);
        set => SetValue(IconoProperty, value);
    }

    /// <summary>Texto descriptivo junto al icono.</summary>
    public string Texto
    {
        get => GetValue(TextoProperty);
        set => SetValue(TextoProperty, value);
    }

    /// <summary>Pincel personalizado del icono; cuando es <c>null</c> acompaña al texto.</summary>
    public IBrush? PincelIcono
    {
        get => GetValue(PincelIconoProperty);
        set => SetValue(PincelIconoProperty, value);
    }

    /// <summary>Tamaño cuadrado del icono en píxeles.</summary>
    public double TamanoIcono
    {
        get => GetValue(TamanoIconoProperty);
        set => SetValue(TamanoIconoProperty, value);
    }

    /// <summary>Separación horizontal entre el icono y el texto.</summary>
    public double Separacion
    {
        get => GetValue(SeparacionProperty);
        set => SetValue(SeparacionProperty, value);
    }

    /// <summary>Indica si el texto se renderiza con peso seminegrita.</summary>
    public bool Negrita
    {
        get => GetValue(NegritaProperty);
        set => SetValue(NegritaProperty, value);
    }

    /// <summary>Inicializa la etiqueta con icono y sincroniza su estilo tipográfico.</summary>
    public EtiquetaIcono()
    {
        InitializeComponent();
        ActualizarPeso();
        ActualizarPincelIcono();
    }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PincelIconoProperty)
        {
            ActualizarPincelIcono();
        }

        if (change.Property == NegritaProperty)
        {
            ActualizarPeso();
        }
    }

    private void ActualizarPincelIcono()
    {
        var icono = this.FindControl<MaterialIcon>("IconoEtiqueta");
        if (icono is null)
        {
            return;
        }

        if (PincelIcono is { } pincel)
        {
            icono.Foreground = pincel;
        }
        else
        {
            icono.ClearValue(TemplatedControl.ForegroundProperty);
        }
    }

    private void ActualizarPeso()
    {
        var etiqueta = this.FindControl<TextBlock>("TextoEtiqueta");
        if (etiqueta is not null)
        {
            etiqueta.FontWeight = Negrita ? FontWeight.SemiBold : FontWeight.Normal;
        }
    }
}
