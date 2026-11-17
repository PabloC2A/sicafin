using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Desktop.Navigation.Routes;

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
    [NotifyPropertyChangedFor(nameof(EsModuloInstitucion))]
    [NotifyPropertyChangedFor(nameof(EsModuloSocios))]
    [NotifyPropertyChangedFor(nameof(EsModuloCreditos))]
    [NotifyPropertyChangedFor(nameof(EsModuloCaptaciones))]
    [NotifyPropertyChangedFor(nameof(EsModuloCaja))]
    [NotifyPropertyChangedFor(nameof(EsModuloReportes))]
    [NotifyPropertyChangedFor(nameof(EsModuloContabilidad))]
    [NotifyPropertyChangedFor(nameof(EsModuloAdmin))]
    private string? _moduloActual;

    [ObservableProperty] private int _versionMenu;

    public bool PuedeNavegarA(string ruta)
        => _sesion.Autenticado && PermisosPorRuta.PuedeNavegar(ruta, _sesion.Tiene);

    public bool EsModuloInstitucion => EsModuloSocios || EsModuloCreditos || EsModuloCaptaciones || EsModuloCaja;

    public bool EsModuloSocios => ModuloActual == Modulos.Socios;
    public bool EsModuloCreditos => ModuloActual == Modulos.Creditos;
    public bool EsModuloCaptaciones => ModuloActual == Modulos.Captaciones;
    public bool EsModuloCaja => ModuloActual == Modulos.Caja;
    public bool EsModuloReportes => ModuloActual == Modulos.Reportes;
    public bool EsModuloContabilidad => ModuloActual == Modulos.Contabilidad;
    public bool EsModuloAdmin => ModuloActual == Modulos.Admin;
}
