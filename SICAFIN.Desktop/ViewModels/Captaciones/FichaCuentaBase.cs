using CommunityToolkit.Mvvm.ComponentModel;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;

namespace SICAFIN.Desktop.ViewModels.Captaciones;

/// <summary>
/// Fichas de cuenta (libreta de ahorros / cuenta de aportes) en un solo lugar.
/// Centraliza el buscador por número, el socio titular, las iniciales y la
/// validación de búsqueda. Cambiar aquí aplica a ambas fichas.
/// </summary>
public abstract partial class FichaCuentaBase : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayErrorConsulta))]
    private string? _errorConsulta;

    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private ClienteDto? _socioTitular;

    public string Iniciales
    {
        get
        {
            var nombre = SocioTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return InicialesPorDefecto;
            }

            var ap = SocioTitular?.Apellidos;
            return nombre[..1].ToUpperInvariant() + (string.IsNullOrWhiteSpace(ap) ? string.Empty : ap[..1].ToUpperInvariant());
        }
    }

    /// <summary>Iniciales cuando aún no hay socio (AH / AP según la ficha).</summary>
    protected virtual string InicialesPorDefecto => "SO";

    /// <summary>Mensaje cuando el buscador está vacío.</summary>
    protected virtual string MensajeBusquedaVacia => TextosComunes.IngreseNumeroCuenta;

    /// <summary>Hook para refrescar el CanExecute del Buscar de cada ficha.</summary>
    protected virtual void AlCambiarBusqueda()
    {
    }

    /// <summary>Hook para refrescar el encabezado de cada ficha.</summary>
    protected virtual void AlCambiarSocioTitular()
    {
    }

    protected bool ValidarBusqueda()
    {
        bool valido = !string.IsNullOrWhiteSpace(BusquedaNumeroCuenta);
        AsignarError(nameof(BusquedaNumeroCuenta), valido ? null : MensajeBusquedaVacia);
        return valido;
    }

    partial void OnSocioTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(Iniciales));
        AlCambiarSocioTitular();
    }

    partial void OnBusquedaNumeroCuentaChanged(string value)
    {
        RevalidarSiTieneError(nameof(BusquedaNumeroCuenta), ValidarBusqueda);
        AlCambiarBusqueda();
    }
}
