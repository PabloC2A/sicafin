using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Parámetro de navegación hacia compra/cierre con la cuenta ya identificada.
/// </summary>
public sealed record AporteCuentaParams(string NumeroCuenta, Guid ClienteId);

/// <summary>
/// Ficha de cuenta de aportaciones: buscador, cabecera, movimientos y
/// accesos a comprar certificados, liquidar y excedentes.
/// </summary>
public sealed partial class AporteFichaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Consultando cuenta de aportes...";

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private ClienteDto? _clienteTitular;

    [ObservableProperty]
    private ProductoAporteDto? _productoCuenta;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaAporteDto> CuentasDelCliente { get; } = [];
    public ObservableCollection<MovimientoAporteDto> Movimientos { get; } = [];
    public ObservableCollection<ProductoAporteDto> ProductosAporte { get; } = [];

    public string EncabezadoNombre => ClienteTitular?.NombreCompleto ?? (Cuenta is null ? string.Empty : $"Cuenta {Cuenta.NumeroCuenta}");
    public string EncabezadoInfo => Cuenta is null
        ? string.Empty
        : $"{ProductoCuenta?.Nombre ?? "Aportaciones"} · {Cuenta.Certificados} cert. · Total $ {Cuenta.Total:N2}";
    public string Iniciales
    {
        get
        {
            var nombre = ClienteTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return "AP";
            }

            var ap = ClienteTitular?.Apellidos;
            return nombre[..1].ToUpperInvariant() + (string.IsNullOrWhiteSpace(ap) ? string.Empty : ap[..1].ToUpperInvariant());
        }
    }

    public string BadgeKind => Cuenta?.Estado switch
    {
        "Activa" => "success",
        "Cerrada" => "cancelled",
        _ => "active",
    };

    public bool PuedeOperar => Cuenta != null && Cuenta.Estado == "Activa";

    public AporteFichaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AporteFichaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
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

    partial void OnClienteTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(Iniciales));
    }

    partial void OnProductoCuentaChanged(ProductoAporteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
    }

    public void CargarPorSocio(Guid clienteId)
    {
        _ = CargarCuentasDeSocioAsync(clienteId, CancellationToken.None);
    }

    public void CargarPorNumero(string numeroCuenta)
    {
        BusquedaNumeroCuenta = numeroCuenta;
        _ = BuscarAsync(CancellationToken.None);
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaNumeroCuenta))
        {
            _navigationStore?.ShowError("Ingrese un número de cuenta de aportes o seleccione un socio con la lupa.");
            return;
        }

        try
        {
            Ocupado = true;
            var numero = BusquedaNumeroCuenta.Trim();
            var existente = CuentasDelCliente.FirstOrDefault(c => c.NumeroCuenta.Equals(numero, StringComparison.OrdinalIgnoreCase));
            if (existente != null)
            {
                await CargarDatosCompletosAsync(existente, ct);
                return;
            }

            _navigationStore?.ShowError($"No se encontró la cuenta '{numero}'. Utilice el botón 'Buscar por Socio' para consultar el padrón.");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void AbrirSelectorSocio()
    {
        if (_navigationStore is null || _mediador is null)
        {
            return;
        }

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            async cliente => await CargarCuentasDeSocioAsync(cliente.Id, CancellationToken.None),
            ClienteTitular?.NumeroDocumento ?? string.Empty));
    }

    [RelayCommand]
    private async Task SeleccionarCuentaAsync(CuentaAporteDto cuenta)
    {
        await CargarDatosCompletosAsync(cuenta, CancellationToken.None);
    }

    [RelayCommand]
    private void Comprar()
    {
        if (Cuenta is null)
        {
            return;
        }

        _navigationStore?.SolicitarNavegacion("CompraCertificados", new AporteCuentaParams(Cuenta.NumeroCuenta, Cuenta.ClienteId));
    }

    [RelayCommand]
    private void IrCierre()
    {
        if (Cuenta is null)
        {
            _navigationStore?.SolicitarNavegacion("CierreAporte");
            return;
        }

        _navigationStore?.SolicitarNavegacion("CierreAporte", new AporteCuentaParams(Cuenta.NumeroCuenta, Cuenta.ClienteId));
    }

    [RelayCommand]
    private void IrExcedentes()
    {
        _navigationStore?.SolicitarNavegacion("ExcedentesAporte");
    }

    private async Task CargarCuentasDeSocioAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarCuentasAporte(clienteId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore?.ShowError("El socio seleccionado no posee cuentas de aportación registradas.");
                return;
            }

            CuentasDelCliente.Clear();
            foreach (var c in r.Valor)
            {
                CuentasDelCliente.Add(c);
            }

            var primera = r.Valor.FirstOrDefault(c => c.Estado == "Activa") ?? r.Valor[0];
            await CargarDatosCompletosAsync(primera, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarDatosCompletosAsync(CuentaAporteDto dto, CancellationToken ct)
    {
        Cuenta = dto;
        BusquedaNumeroCuenta = dto.NumeroCuenta;

        try
        {
            var rCliente = await _mediador.Send(new ConsultarCliente(dto.ClienteId), ct);
            if (rCliente.EsExitoso)
            {
                ClienteTitular = rCliente.Valor;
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
        catch
        {
        }
    }
}
