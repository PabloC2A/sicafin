using CommunityToolkit.Mvvm.ComponentModel;

namespace SICAFIN.Desktop.Navigation;

/// <summary>
/// Raíz observable de presentación: solo <see cref="ObservableObject"/> + partial
/// para el generador de CommunityToolkit. Sin estado ocupado ni helpers.
///
/// Jerarquía intencional (nombres distintos a propósito):
/// <see cref="ObservableViewModel"/> (infra de navegación: Shell, Sidebar, store)
/// ← <see cref="ViewModels.ViewModelBase"/> (pantallas: Ocupado + EjecutarOperacionAsync).
/// </summary>
public abstract partial class ObservableViewModel : ObservableObject
{
}
