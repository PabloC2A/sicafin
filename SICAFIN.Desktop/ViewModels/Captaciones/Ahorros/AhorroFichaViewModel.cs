using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Ficha de libreta (equivale al detalle de savings-account de Mifos):
/// buscador, cabecera, movimientos y accesos a operar.
/// </summary>
public sealed partial class AhorroFichaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Consultando libreta...";

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private ClienteDto? _clienteTitular;

    [ObservableProperty]
    private ProductoAhorroDto? _productoCuenta;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaAhorroDto> CuentasDelCliente { get; } = [];
    public ObservableCollection<MovimientoAhorroDto> Movimientos { get; } = [];
    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];

    public string EncabezadoNombre => ClienteTitular?.NombreCompleto ?? (Cuenta is null ? string.Empty : $"Libreta {Cuenta.NumeroCuenta}");
    public string EncabezadoInfo => Cuenta is null
        ? string.Empty
        : $"{ProductoCuenta?.Nombre ?? "Ahorro"} · Saldo $ {Cuenta.Saldo:N2}";
    public string Iniciales
    {
        get
        {
            var nombre = ClienteTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return "AH";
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

    public bool PuedeLiquidarDpf => Cuenta != null
        && Cuenta.Estado == "Activa"
        && Cuenta.FechaVencimiento.HasValue
        && Cuenta.FechaVencimiento.Value <= DateOnly.FromDateTime(DateTime.Today);

    public AhorroFichaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public AhorroFichaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(EncabezadoInfo));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(PuedeOperar));
        OnPropertyChanged(nameof(PuedeLiquidarDpf));
    }

    partial void OnClienteTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(Iniciales));
    }

    partial void OnProductoCuentaChanged(ProductoAhorroDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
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
            _navigationStore?.ShowError("Ingrese un número de cuenta (ej: AHO-01-000001) para consultar.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ObtenerCuentaAhorro(BusquedaNumeroCuenta.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            await CargarDatosCompletosAsync(r.Valor, ct);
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
            async cliente => await CargarCuentasDeSocioAsync(cliente.Id, ct: CancellationToken.None),
            ClienteTitular?.NumeroDocumento ?? string.Empty));
    }

    [RelayCommand]
    private async Task SeleccionarCuentaAsync(CuentaAhorroDto cuenta)
    {
        await CargarDatosCompletosAsync(cuenta, CancellationToken.None);
    }

    [RelayCommand]
    private void Depositar()
    {
        if (Cuenta is null)
        {
            return;
        }

        _navigationStore?.SolicitarNavegacion("DepositoAhorro", new AhorroOperacionParams(Cuenta.NumeroCuenta, true));
    }

    [RelayCommand]
    private void Retirar()
    {
        if (Cuenta is null)
        {
            return;
        }

        _navigationStore?.SolicitarNavegacion("RetiroAhorro", new AhorroOperacionParams(Cuenta.NumeroCuenta, false));
    }

    [RelayCommand]
    private void IrMantenimiento()
    {
        if (Cuenta is null)
        {
            _navigationStore?.SolicitarNavegacion("MantenimientoAhorro");
            return;
        }

        _navigationStore?.SolicitarNavegacion("MantenimientoAhorro", Cuenta.NumeroCuenta);
    }

    [RelayCommand]
    private void LiquidarDpf()
    {
        if (Cuenta is null || !Cuenta.FechaVencimiento.HasValue)
            return;

        var vencimiento = Cuenta.FechaVencimiento.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (Cuenta.FechaVencimiento.Value > DateOnly.FromDateTime(DateTime.Today))
        {
            _navigationStore?.ShowError($"El DPF aún no vence. Vence el {vencimiento}.");
            return;
        }

        _navigationStore?.ShowConfirmation(
            "Liquidar DPF",
            $"Capitaliza el interés pendiente, entrega el total y cierra la cuenta. Vence el {vencimiento}.",
            "Liquidar",
            new AsyncRelayCommand(async ct => await EjecutarLiquidarDpfAsync(ct)));
    }

    private async Task EjecutarLiquidarDpfAsync(CancellationToken ct)
    {
        if (Cuenta is null)
            return;

        try
        {
            Ocupado = true;
            BusyMessage = "Liquidando DPF...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";

            var turnos = await _mediador.Send(
                new SICAFIN.Application.Caja.Consultas.ListarTurnos(SoloAbiertos: true), ct);
            var turnoId = turnos.EsExitoso
                ? turnos.Valor.FirstOrDefault(x => x.Estado == "Abierto")?.Id
                : null;

            var medios = await _mediador.Send(
                new SICAFIN.Application.Catalogos.Consultas.ListarMediosPago(SoloActivos: true), ct);
            var medioId = medios.EsExitoso
                ? medios.Valor.FirstOrDefault(m => m.EsEfectivo)?.Id
                    ?? (medios.Valor.Count > 0 ? medios.Valor[0].Id : Guid.Empty)
                : Guid.Empty;
            if (medioId == Guid.Empty)
            {
                _navigationStore?.ShowError("No hay medios de pago activos.");
                return;
            }

            var r = await _mediador.Send(new SICAFIN.Application.Ahorros.Comandos.LiquidarDpf(
                Cuenta.Id, medioId, turnoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess($"DPF liquidado por $ {r.Valor:N2}.", "Liquidación exitosa");
            await BuscarAsync(ct);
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

    private async Task CargarCuentasDeSocioAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ListarCuentasAhorro(clienteId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore?.ShowError("El socio seleccionado no posee libretas de ahorro registradas.");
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

    private async Task CargarDatosCompletosAsync(CuentaAhorroDto dto, CancellationToken ct)
    {
        Cuenta = dto;
        BusquedaNumeroCuenta = dto.NumeroCuenta;

        Movimientos.Clear();
        foreach (var mov in dto.Movimientos.OrderByDescending(m => m.Fecha))
        {
            Movimientos.Add(mov);
        }

        try
        {
            var rCliente = await _mediador.Send(new ConsultarCliente(dto.ClienteId), ct);
            if (rCliente.EsExitoso)
            {
                ClienteTitular = rCliente.Valor;
            }

            if (ProductosAhorro.Count == 0)
            {
                var rProd = await _mediador.Send(new ListarProductosAhorro(SoloActivos: false), ct);
                if (rProd.EsExitoso)
                {
                    foreach (var p in rProd.Valor)
                    {
                        ProductosAhorro.Add(p);
                    }
                }
            }

            ProductoCuenta = ProductosAhorro.FirstOrDefault(p => p.Id == dto.ProductoAhorroId);
        }
        catch (OperationCanceledException) { }
        catch
        {
        }
    }
}
