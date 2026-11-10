using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

public sealed record AhorroTransferenciaParams(string NumeroCuentaOrigen);

public sealed partial class AhorroTransferenciaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty] private string _numeroCuentaOrigen = string.Empty;
    [ObservableProperty] private string _numeroCuentaDestino = string.Empty;
    [ObservableProperty] private CuentaAhorroDto? _cuentaOrigen;
    [ObservableProperty] private CuentaAhorroDto? _cuentaDestino;
    [ObservableProperty] private decimal? _monto;
    [ObservableProperty] private string _concepto = string.Empty;
    [ObservableProperty] private Guid _operacionId;
    [ObservableProperty] private bool _mostrarRecibo;

    public bool TieneOrigen => CuentaOrigen is not null;
    public bool TieneDestino => CuentaDestino is not null;
    public bool MostrarFormulario => TieneOrigen && TieneDestino && !MostrarRecibo;
    public bool CuentasIguales => CuentaOrigen is not null && CuentaDestino is not null && CuentaOrigen.Id == CuentaDestino.Id;
    public bool OrigenEsDpf => CuentaOrigen?.FechaVencimiento.HasValue == true;
    public bool DestinoEsDpf => CuentaDestino?.FechaVencimiento.HasValue == true;
    public bool MontoSuperaDisponible => CuentaOrigen is not null && Monto is > 0m && Monto > CuentaOrigen.SaldoDisponible;
    public decimal? DisponibleResultante => CuentaOrigen is not null && Monto is { } monto ? CuentaOrigen.SaldoDisponible - monto : null;
    public string CodigoOperacion => OperacionId == Guid.Empty ? string.Empty : $"N° {OperacionId.ToString()[..8].ToUpperInvariant()}";

    public AhorroTransferenciaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        BusyMessage = "Consultando libretas...";
    }

    public void Inicializar(AhorroTransferenciaParams? parametros)
    {
        if (string.IsNullOrWhiteSpace(parametros?.NumeroCuentaOrigen))
            return;

        NumeroCuentaOrigen = parametros.NumeroCuentaOrigen;
        IniciarCarga(ct => CargarCuentaAsync(esOrigen: true, NumeroCuentaOrigen, ct), _navigationStore.MostrarErrorInesperado);
    }

    partial void OnCuentaOrigenChanged(CuentaAhorroDto? value) => NotificarEstado();
    partial void OnCuentaDestinoChanged(CuentaAhorroDto? value) => NotificarEstado();
    partial void OnMontoChanged(decimal? value) => NotificarEstado();
    partial void OnConceptoChanged(string value) => ConfirmarCommand.NotifyCanExecuteChanged();
    partial void OnMostrarReciboChanged(bool value) => OnPropertyChanged(nameof(MostrarFormulario));

    [RelayCommand]
    private Task BuscarOrigenAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NumeroCuentaOrigen))
        {
            _navigationStore.MostrarError("Ingrese el número de la libreta de origen.");
            return Task.CompletedTask;
        }

        return CargarCuentaAsync(esOrigen: true, NumeroCuentaOrigen.Trim(), ct);
    }

    [RelayCommand]
    private Task BuscarDestinoAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NumeroCuentaDestino))
        {
            _navigationStore.MostrarError("Ingrese el número de la libreta de destino.");
            return Task.CompletedTask;
        }

        return CargarCuentaAsync(esOrigen: false, NumeroCuentaDestino.Trim(), ct);
    }

    [RelayCommand]
    private void IntercambiarCuentas()
    {
        (NumeroCuentaOrigen, NumeroCuentaDestino) = (NumeroCuentaDestino, NumeroCuentaOrigen);
        (CuentaOrigen, CuentaDestino) = (CuentaDestino, CuentaOrigen);
    }

    private bool PuedeConfirmar() =>
        MostrarFormulario
        && !CuentasIguales
        && !OrigenEsDpf
        && !DestinoEsDpf
        && CuentaOrigen?.EstaActiva == true
        && CuentaDestino?.EstaActiva == true
        && CuentaOrigen.BloqueoDeDebitos == false
        && CuentaDestino.BloqueoDeCreditos == false
        && Monto is > 0m
        && !MontoSuperaDisponible
        && Concepto.Trim().Length <= 200;

    [RelayCommand(CanExecute = nameof(PuedeConfirmar))]
    private Task ConfirmarAsync(CancellationToken ct)
    {
        if (!PuedeConfirmar() || CuentaOrigen is null || CuentaDestino is null || Monto is not { } monto)
            return Task.CompletedTask;

        var origen = CuentaOrigen;
        var destino = CuentaDestino;
        var concepto = string.IsNullOrWhiteSpace(Concepto) ? null : Concepto.Trim();
        _navigationStore.ShowConfirmation(
            title: "Transferir entre libretas",
            message: $"Se transferirán $ {monto:N2} de {origen.NumeroCuenta} a {destino.NumeroCuenta}. Esta operación mueve ambos lados en forma conjunta y no utiliza caja.",
            confirmText: "Confirmar transferencia",
            confirmCommand: new AsyncRelayCommand(token => EjecutarTransferenciaAsync(origen, destino, monto, concepto, token)),
            isDanger: false,
            details:
            [
                ("Origen:", origen.NumeroCuenta),
                ("Destino:", destino.NumeroCuenta),
                ("Monto:", $"$ {monto:N2}"),
                ("Concepto:", concepto ?? "Sin concepto"),
            ]);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private void NuevaTransferencia()
    {
        MostrarRecibo = false;
        OperacionId = Guid.Empty;
        Monto = null;
        Concepto = string.Empty;
    }

    [RelayCommand]
    private void VolverAlOrigen()
    {
        if (CuentaOrigen is null)
            _navigationStore.SolicitarNavegacion(Rutas.MenuAhorros);
        else
            _navigationStore.IrAAhorros(CuentaOrigen.NumeroCuenta);
    }

    private async Task CargarCuentaAsync(bool esOrigen, string numero, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new ObtenerCuentaAhorro(numero), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                if (esOrigen) CuentaOrigen = null; else CuentaDestino = null;
                return;
            }

            if (esOrigen)
            {
                CuentaOrigen = resultado.Valor;
                NumeroCuentaOrigen = resultado.Valor.NumeroCuenta;
            }
            else
            {
                CuentaDestino = resultado.Valor;
                NumeroCuentaDestino = resultado.Valor.NumeroCuenta;
            }
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Consultando la libreta...");
    }

    private async Task EjecutarTransferenciaAsync(
        CuentaAhorroDto origen,
        CuentaAhorroDto destino,
        decimal monto,
        string? concepto,
        CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new TransferirEntreCuentasAhorro(
                origen.Id, destino.Id, monto, _sesion.UsuarioId, concepto), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            OperacionId = resultado.Valor;
            await CargarCuentaAsync(esOrigen: true, origen.NumeroCuenta, ct);
            await CargarCuentaAsync(esOrigen: false, destino.NumeroCuenta, ct);
            MostrarRecibo = true;
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Transfiriendo fondos...");
    }

    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(TieneOrigen));
        OnPropertyChanged(nameof(TieneDestino));
        OnPropertyChanged(nameof(MostrarFormulario));
        OnPropertyChanged(nameof(CuentasIguales));
        OnPropertyChanged(nameof(OrigenEsDpf));
        OnPropertyChanged(nameof(DestinoEsDpf));
        OnPropertyChanged(nameof(MontoSuperaDisponible));
        OnPropertyChanged(nameof(DisponibleResultante));
        ConfirmarCommand.NotifyCanExecuteChanged();
    }
}
