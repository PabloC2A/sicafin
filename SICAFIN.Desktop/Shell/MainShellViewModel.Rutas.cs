using CommunityToolkit.Mvvm.ComponentModel;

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

    private static readonly Dictionary<string, string> ModulosPorRuta = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Socios"] = "Socios",
        ["RegistrarSocio"] = "Socios",
        ["FichaSocio"] = "Socios",
        ["EditarSocio"] = "Socios",
        ["Clientes"] = "Socios",
        ["PadronClientes"] = "Socios",
        ["RegistrarCliente"] = "Socios",
        ["ActualizarCliente"] = "Socios",
        ["FichaCliente"] = "Socios",
        ["Creditos"] = "Creditos",
        ["Prestamos"] = "Creditos",
        ["SolicitudCredito"] = "Creditos",
        ["NuevoCredito"] = "Creditos",
        ["CobroCredito"] = "Creditos",
        ["AprobacionCredito"] = "Creditos",
        ["CarteraCredito"] = "Creditos",
        ["Restructuracion"] = "Creditos",
        ["CobranzaRecuperacion"] = "Creditos",
        ["Ahorros"] = "Captaciones",
        ["AperturaAhorro"] = "Captaciones",
        ["DepositoAhorro"] = "Captaciones",
        ["RetiroAhorro"] = "Captaciones",
        ["MantenimientoAhorro"] = "Captaciones",
        ["LiquidacionAhorro"] = "Captaciones",
        ["DepositoPlazoFijo"] = "Captaciones",
        ["PagosPlazoFijo"] = "Captaciones",
        ["InteresAnticipado"] = "Captaciones",
        ["Aportes"] = "Captaciones",
        ["AperturaAporte"] = "Captaciones",
        ["CompraCertificados"] = "Captaciones",
        ["CierreAporte"] = "Captaciones",
        ["LiquidacionAporte"] = "Captaciones",
        ["ExcedentesAporte"] = "Captaciones",
        ["MenuSocios"] = "Socios",
        ["MenuPrestamos"] = "Creditos",
        ["MenuAhorros"] = "Captaciones",
        ["MenuAportes"] = "Captaciones",
        ["MenuDPF"] = "Captaciones",
        ["MenuVentanilla"] = "Caja",
        ["MenuProductos"] = "Admin",
        ["MenuPuntosCaja"] = "Admin",
        ["MenuCatalogos"] = "Admin",
        ["Caja"] = "Caja",
        ["Reportes"] = "Reportes",
        ["Contabilidad"] = "Contabilidad",
        ["Administracion"] = "Admin",
        ["TurnoCaja"] = "Caja",
        ["AperturaTurno"] = "Caja",
        ["ArqueoCaja"] = "Caja",
        ["HistorialTurnos"] = "Caja",
        ["LibroDiario"] = "Contabilidad",
        ["Balance"] = "Contabilidad",
        ["AsientoManual"] = "Contabilidad",
        ["PeriodoContable"] = "Contabilidad",
        ["PlanCuentas"] = "Contabilidad",
        ["Seguridad"] = "Admin",
        ["UsuariosSistema"] = "Admin",
        ["RolesPermisos"] = "Admin",
        ["CambiarClave"] = "Admin",
        ["Productos"] = "Admin",
        ["ProductosCredito"] = "Admin",
        ["ProductosAhorro"] = "Admin",
        ["ProductosAporte"] = "Admin",
        ["TerminalesCaja"] = "Admin",
        ["Personal"] = "Admin",
        ["Sucursales"] = "Admin",
        ["CatalogosMediosPago"] = "Admin",
        ["CatalogosCalendario"] = "Admin",
        ["CatalogosRiesgo"] = "Admin",
        ["CatalogosProcesos"] = "Admin",
    };
}
