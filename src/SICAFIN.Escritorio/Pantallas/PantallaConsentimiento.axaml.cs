using Avalonia.Controls;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de consentimiento de datos del módulo Socios.</summary>
public sealed partial class PantallaConsentimiento : UserControl
{
    /// <summary>Inicializa los controles declarados en XAML.</summary>
    public PantallaConsentimiento()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaConsentimientoViewModel modelo)
            {
                modelo.ConectarArchivos(new ArchivosConsentimientoAvalonia(
                    () => TopLevel.GetTopLevel(this)?.StorageProvider
                        ?? throw new InvalidOperationException("La ventana no está disponible.")));
            }
        };
    }
}
