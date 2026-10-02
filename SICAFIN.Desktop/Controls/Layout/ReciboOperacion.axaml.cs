using Avalonia;
using Avalonia.Controls;

namespace SICAFIN.Desktop.Controls.Layout;

/// <summary>
/// Comprobante de ventanilla: solo presenta datos (sin lógica).
/// El llamador arma las filas en <see cref="Detalle"/> y los botones en
/// <see cref="Acciones"/>.
/// </summary>
public sealed partial class ReciboOperacion : UserControl
{
    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<ReciboOperacion, string>(nameof(Titulo), "Comprobante");

    public static readonly StyledProperty<string> CodigoProperty =
        AvaloniaProperty.Register<ReciboOperacion, string>(nameof(Codigo), string.Empty);

    public static readonly StyledProperty<string> FechaTextoProperty =
        AvaloniaProperty.Register<ReciboOperacion, string>(nameof(FechaTexto), string.Empty);

    public static readonly StyledProperty<object?> DetalleProperty =
        AvaloniaProperty.Register<ReciboOperacion, object?>(nameof(Detalle));

    public static readonly StyledProperty<object?> AccionesProperty =
        AvaloniaProperty.Register<ReciboOperacion, object?>(nameof(Acciones));

    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    public string Codigo
    {
        get => GetValue(CodigoProperty);
        set => SetValue(CodigoProperty, value);
    }

    public string FechaTexto
    {
        get => GetValue(FechaTextoProperty);
        set => SetValue(FechaTextoProperty, value);
    }

    public object? Detalle
    {
        get => GetValue(DetalleProperty);
        set => SetValue(DetalleProperty, value);
    }

    public object? Acciones
    {
        get => GetValue(AccionesProperty);
        set => SetValue(AccionesProperty, value);
    }

    public ReciboOperacion()
    {
        InitializeComponent();
    }
}
