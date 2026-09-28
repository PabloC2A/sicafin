using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Navigation;

namespace SICAFIN.Desktop.Shell;

/// <summary>
/// Módulo activo de la topbar del Shell (Socios, Creditos, Captaciones, Caja,
/// Contabilidad, Admin). Nulo cuando la ruta no pertenece a un módulo.
/// La tabla de rutas vive en ShellNavigator.Rutas.cs; NavegarA actualiza
/// esta propiedad con el módulo que el navegador devuelve.
/// </summary>
public sealed partial class MainShellViewModel
{
    /// <summary>
    /// Módulo activo de la topbar (Socios, Creditos, Captaciones, Caja,
    /// Contabilidad, Admin). Nulo cuando la ruta no pertenece a un módulo.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsModuloSocios))]
    [NotifyPropertyChangedFor(nameof(EsModuloCreditos))]
    [NotifyPropertyChangedFor(nameof(EsModuloCaptaciones))]
    [NotifyPropertyChangedFor(nameof(EsModuloCaja))]
    [NotifyPropertyChangedFor(nameof(EsModuloReportes))]
    [NotifyPropertyChangedFor(nameof(EsModuloContabilidad))]
    [NotifyPropertyChangedFor(nameof(EsModuloAdmin))]
    private string? _moduloActual;

    public bool EsModuloSocios => ModuloActual == "Socios";
    public bool EsModuloCreditos => ModuloActual == "Creditos";
    public bool EsModuloCaptaciones => ModuloActual == "Captaciones";
    public bool EsModuloCaja => ModuloActual == "Caja";
    public bool EsModuloReportes => ModuloActual == "Reportes";
    public bool EsModuloContabilidad => ModuloActual == "Contabilidad";
    public bool EsModuloAdmin => ModuloActual == "Admin";
}
