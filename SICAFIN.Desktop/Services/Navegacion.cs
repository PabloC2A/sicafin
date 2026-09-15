using SICAFIN.Desktop.ViewModels;
using SICAFIN.Desktop.ViewModels.Captaciones;
using SICAFIN.Desktop.ViewModels.Clientes;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Seguridad;

namespace SICAFIN.Desktop.Services;

/// <summary>
/// Navegación simple por ViewModel actual (patrón Mediator-lite):
/// el Shell publica, MainWindow muestra vía ViewLocator.
/// </summary>
public sealed class Navegacion
{
    private readonly IServiceProvider _proveedor;

    public Navegacion(IServiceProvider proveedor) => _proveedor = proveedor;

    public ViewModelBase Crear<T>() where T : ViewModelBase
        => (ViewModelBase)_proveedor.GetService(typeof(T))!;

    public static string Titulo(ViewModelBase vm) => vm switch
    {
        LoginViewModel => "Ingreso a ventanilla",
        DashboardViewModel => "Tablero de caja",
        ClientesViewModel => "Clientes",
        CreditosViewModel => "Colocaciones",
        AhorrosViewModel => "Captaciones",
        AportesViewModel => "Aportes y excedentes",
        ContabilidadViewModel => "Contabilidad",
        SeguridadViewModel => "Seguridad y accesos",
        _ => vm.GetType().Name
    };
}
