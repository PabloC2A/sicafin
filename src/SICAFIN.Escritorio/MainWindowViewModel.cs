using CommunityToolkit.Mvvm.ComponentModel;

namespace SICAFIN.Escritorio;

/// <summary>Estado de la ventana principal; sin lógica de negocio (U-00 CA-6).</summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    /// <summary>Título de la ventana.</summary>
    [ObservableProperty]
    public partial string Titulo { get; set; } = "SICAFIN";
}
