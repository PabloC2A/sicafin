using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Ficha de libreta (equivale al detalle de savings-account de Mifos):
/// buscador, cabecera, movimientos y accesos a operar.
/// </summary>
public sealed partial class AhorroFichaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;
    private readonly IFechaOperativa _fecha;

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private ClienteDto? _socioTitular;

    [ObservableProperty]
    private ProductoAhorroDto? _productoCuenta;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CuentaAhorroDto> CuentasDelSocio { get; } = [];
    public ObservableCollection<MovimientoAhorroDto> Movimientos { get; } = [];
    public ObservableCollection<ProductoAhorroDto> ProductosAhorro { get; } = [];

    public string EncabezadoNombre => SocioTitular?.NombreCompleto ?? (Cuenta is null ? string.Empty : $"Libreta {Cuenta.NumeroCuenta}");
    public string EncabezadoInfo => Cuenta is null
        ? string.Empty
        : $"{ProductoCuenta?.Nombre ?? "Ahorro"} · Saldo $ {Cuenta.Saldo:N2}";
    public string Iniciales
    {
        get
        {
            var nombre = SocioTitular?.Nombres;
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return "AH";
            }

            var ap = SocioTitular?.Apellidos;
            return nombre[..1].ToUpperInvariant() + (string.IsNullOrWhiteSpace(ap) ? string.Empty : ap[..1].ToUpperInvariant());
        }
    }

    public string BadgeKind => Cuenta?.Estado switch
    {
        nameof(EstadoCuentaAhorro.Activa) => "success",
        nameof(EstadoCuentaAhorro.Cerrada) => "cancelled",
        _ => "active",
    };

    public bool PuedeOperar => Cuenta?.EstaActiva == true;

    public bool PuedeLiquidarDpf => Cuenta?.PuedeLiquidarseEl(_fecha.Hoy) == true;

    public AhorroFichaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha, IDialogService dialogos)
    {
        BusyMessage = "Consultando libreta...";
        _fecha = fecha;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(EncabezadoInfo));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(PuedeOperar));
        OnPropertyChanged(nameof(PuedeLiquidarDpf));
    }

    partial void OnSocioTitularChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoNombre));
        OnPropertyChanged(nameof(Iniciales));
    }

    partial void OnProductoCuentaChanged(ProductoAhorroDto? value)
    {
        OnPropertyChanged(nameof(EncabezadoInfo));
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
            valido ? null : "Ingrese un número de cuenta (ej: AHO-01-000001) para consultar.");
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
            var r = await _mediador.Send(new ObtenerCuentaAhorro(BusquedaNumeroCuenta.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            await CargarDatosCompletosAsync(r.Valor, ct);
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
    private async Task SeleccionarCuentaAsync(CuentaAhorroDto cuenta, CancellationToken ct)
    {
        await CargarDatosCompletosAsync(cuenta, ct);
    }

    [RelayCommand]
    private void Depositar()
    {
        if (Cuenta is null)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.DepositoAhorro, new AhorroOperacionParams(Cuenta.NumeroCuenta, true));
    }

    [RelayCommand]
    private void Retirar()
    {
        if (Cuenta is null)
        {
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.RetiroAhorro, new AhorroOperacionParams(Cuenta.NumeroCuenta, false));
    }

    [RelayCommand]
    private void IrMantenimiento()
    {
        if (Cuenta is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.MantenimientoAhorro);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.MantenimientoAhorro, Cuenta.NumeroCuenta);
    }

    [RelayCommand]
    private void LiquidarDpf()
    {
        if (Cuenta is null || !Cuenta.FechaVencimiento.HasValue)
            return;

        var vencimiento = Cuenta.FechaVencimiento.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        if (Cuenta.FechaVencimiento.Value > _fecha.Hoy)
        {
            _navigationStore.ShowError($"El DPF aún no vence. Vence el {vencimiento}.");
            return;
        }

        _navigationStore.ShowConfirmation(
            "Liquidar DPF",
            $"Capitaliza el interés pendiente, entrega el total y cierra la cuenta. Vence el {vencimiento}.",
            "Liquidar",
            new AsyncRelayCommand(async ct => await EjecutarLiquidarDpfAsync(ct)));
    }

    private async Task EjecutarLiquidarDpfAsync(CancellationToken ct)
    {
        if (Cuenta is null)
            return;

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;

            var turno = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            var turnoId = turno.EsExitoso ? turno.Valor?.Id : null;

            var medios = await _mediador.Send(
                new SICAFIN.Application.Catalogos.Consultas.ListarMediosPago(SoloActivos: true), ct);
            var medioId = medios.EsExitoso
                ? medios.Valor.FirstOrDefault(m => m.EsEfectivo)?.Id
                    ?? (medios.Valor.Count > 0 ? medios.Valor[0].Id : Guid.Empty)
                : Guid.Empty;
            if (medioId == Guid.Empty)
            {
                _navigationStore.ShowError("No hay medios de pago activos.");
                return;
            }

            var r = await _mediador.Send(new SICAFIN.Application.Ahorros.Comandos.LiquidarDpf(
                Cuenta.Id, medioId, turnoId, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess($"DPF liquidado por $ {r.Valor:N2}.", "Liquidación exitosa");
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Liquidando DPF...");
    }

    private async Task CargarCuentasDeSocioAsync(Guid socioId, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ListarCuentasAhorro(socioId), ct);
            if (!r.EsExitoso || r.Valor.Count == 0)
            {
                _navigationStore.ShowError("El socio seleccionado no posee libretas de ahorro registradas.");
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
            var rSocio = await _mediador.Send(new ConsultarCliente(dto.ClienteId), ct);
            if (rSocio.EsExitoso)
            {
                SocioTitular = rSocio.Valor;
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
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudieron cargar el titular y el producto de la cuenta");
        }
    }
}
