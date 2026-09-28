using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Aportes;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Parámetro de navegación hacia compra/cierre con la cuenta ya identificada.
/// </summary>
public sealed record AporteCuentaParams(string NumeroCuenta, Guid SocioId);

/// <summary>
/// Ficha de cuenta de aportaciones: buscador, cabecera, movimientos y
/// accesos a comprar certificados, liquidar y excedentes.
/// </summary>
public sealed partial class AporteFichaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private ClienteDto? _socioTitular;

    [ObservableProperty]
    private ProductoAporteDto? _productoCuenta;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaAporteDto> CuentasDelSocio { get; } = [];
    public ObservableCollection<MovimientoAporteDto> Movimientos { get; } = [];
    public ObservableCollection<ProductoAporteDto> ProductosAporte { get; } = [];

    public string EncabezadoNombre => SocioTitular?.NombreCompleto ?? (Cuenta is null ? string.Empty : $"Cuenta {Cuenta.NumeroCuenta}");
    public string EncabezadoInfo => Cuenta is null
        ? string.Empty
        : $"{ProductoCuenta?.Nombre ?? "Aportaciones"} · {Cuenta.Certificados} cert. · Total $ {Cuenta.Total:N2}";
    public string Iniciales
    {
        get
        {
            var nombre = SocioTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return "AP";
            }

            var ap = SocioTitular?.Apellidos;
            return nombre[..1].ToUpperInvariant() + (string.IsNullOrWhiteSpace(ap) ? string.Empty : ap[..1].ToUpperInvariant());
        }
    }

    public string BadgeKind => Cuenta?.Estado switch
    {
        nameof(EstadoCuentaAporte.Activa) => "success",
        nameof(EstadoCuentaAporte.Cerrada) => "cancelled",
        _ => "active",
    };

    public bool PuedeOperar => Cuenta?.EstaActiva == true;

    public AporteFichaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Consultando cuenta de aportes...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
    }

    partial void OnCuentaChanged(CuentaAporteDto? value)
    {
        Movimientos.Clear();
        if (value != null)
        {
            foreach (var m in value.Movimientos.OrderByDescending(x => x.Fecha))
            {
                Movimientos.Add(m);
            }
        }

        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(EncabezadoInfo));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(PuedeOperar));
    }

    partial void OnSocioTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(Iniciales));
    }

    partial void OnProductoCuentaChanged(ProductoAporteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
    }

    public void CargarPorSocio(Guid socioId)
    {
        IniciarCarga(ct => CargarCuentasDeSocioAsync(socioId, ct), _navigationStore.MostrarErrorInesperado);
    }

    partial void OnBusquedaNumeroCuentaChanged(string value)
    {
        RevalidarSiTieneError(nameof(BusquedaNumeroCuenta), ValidarBusqueda);
        BuscarCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeBuscar() => !HasErrors;

    private bool ValidarBusqueda()
    {
        bool valido = !string.IsNullOrWhiteSpace(BusquedaNumeroCuenta);
        AsignarError(
            nameof(BusquedaNumeroCuenta),
            valido ? null : "Ingrese un número de cuenta de aportes o seleccione un socio con la lupa.");
        return valido;
    }

    public void CargarPorNumero(string numeroCuenta)
    {
        BusquedaNumeroCuenta = numeroCuenta;
        IniciarCarga(BuscarAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeBuscar))]
    private async Task BuscarAsync(CancellationToken ct)
    {
        if (!ValidarBusqueda())
        {
            BuscarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var numero = BusquedaNumeroCuenta.Trim();
            var existente = CuentasDelSocio.FirstOrDefault(c => c.NumeroCuenta.Equals(numero, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                await CargarDatosCompletosAsync(existente, ct);
                return;
            }

            _navigationStore.ShowError($"No se encontró la cuenta '{numero}'. Utilice el botón 'Buscar por Socio' para consultar el padrón.");
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        _dialogos.MostrarSelectorSocio(
            socio => IniciarCarga(ct => CargarCuentasDeSocioAsync(socio.Id, ct), _navigationStore.MostrarErrorInesperado),
            SocioTitular?.NumeroDocumento ?? string.Empty);
    }

    [RelayCommand]
    private async Task SeleccionarCuentaAsync(CuentaAporteDto cuenta, CancellationToken ct)
    {
        await CargarDatosCompletosAsync(cuenta, ct);
    }

    [RelayCommand]
    private void Comprar()
    {
        if (Cuenta is null)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.CompraCertificados, new AporteCuentaParams(Cuenta.NumeroCuenta, Cuenta.ClienteId));
    }

    [RelayCommand]
    private void IrCierre()
    {
        if (Cuenta is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.CierreAporte);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.CierreAporte, new AporteCuentaParams(Cuenta.NumeroCuenta, Cuenta.ClienteId));
    }

    [RelayCommand]
    private void IrExcedentes()
    {
        _navigationStore.SolicitarNavegacion(Rutas.ExcedentesAporte);
    }

    private async Task CargarCuentasDeSocioAsync(Guid socioId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarCuentasAporte(socioId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore.ShowError("El socio seleccionado no posee cuentas de aportación registradas.");
                return;
            }

            CuentasDelSocio.Clear();
            foreach (var c in r.Valor)
            {
                CuentasDelSocio.Add(c);
            }

            var primera = r.Valor.FirstOrDefault(c => c.EstaActiva) ?? r.Valor[0];
            await CargarDatosCompletosAsync(primera, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarDatosCompletosAsync(CuentaAporteDto dto, CancellationToken ct)
    {
        Cuenta = dto;
        BusquedaNumeroCuenta = dto.NumeroCuenta;

        try
        {
            var rSocio = await _mediador.Send(new ConsultarCliente(dto.ClienteId), ct);
            if (rSocio.EsExitoso)
            {
                SocioTitular = rSocio.Valor;
            }

            if (ProductosAporte.Count == 0)
            {
                var rProd = await _mediador.Send(new ListarProductosAporte(SoloActivos: false), ct);
                if (rProd.EsExitoso)
                {
                    foreach (var p in rProd.Valor)
                    {
                        ProductosAporte.Add(p);
                    }
                }
            }

            ProductoCuenta = ProductosAporte.FirstOrDefault(p => p.Id == dto.ProductoAporteId);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar el titular y el producto de la cuenta");
        }
    }
}
