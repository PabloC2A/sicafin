using Avalonia;
using Avalonia.Controls;
using Material.Icons;
using System.Windows.Input;

namespace SICAFIN.Desktop.Controls.Cards;

/// <summary>
/// Tarjeta de descarga de reporte en un solo lugar: icono + título +
/// descripción + descarga. Cambiar aquí aplica a los 5 reportes.
/// </summary>
public sealed partial class ReportDownloadCard : UserControl
{
    public static readonly StyledProperty<MaterialIconKind> IconoProperty =
        AvaloniaProperty.Register<ReportDownloadCard, MaterialIconKind>(nameof(Icono), MaterialIconKind.FilePdfBox);

    public static readonly StyledProperty<string> TituloProperty =
        AvaloniaProperty.Register<ReportDownloadCard, string>(nameof(Titulo), string.Empty);

    public static readonly StyledProperty<string> DescripcionProperty =
        AvaloniaProperty.Register<ReportDownloadCard, string>(nameof(Descripcion), string.Empty);

    public static readonly StyledProperty<ICommand?> ComandoProperty =
        AvaloniaProperty.Register<ReportDownloadCard, ICommand?>(nameof(Comando));

    public MaterialIconKind Icono
    {
        get => GetValue(IconoProperty);
        set => SetValue(IconoProperty, value);
    }

    public string Titulo
    {
        get => GetValue(TituloProperty);
        set => SetValue(TituloProperty, value);
    }

    public string Descripcion
    {
        get => GetValue(DescripcionProperty);
        set => SetValue(DescripcionProperty, value);
    }

    public ICommand? Comando
    {
        get => GetValue(ComandoProperty);
        set => SetValue(ComandoProperty, value);
    }

    public ReportDownloadCard()
    {
        InitializeComponent();
    }
}
