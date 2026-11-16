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
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        return () => !vida.IsCancellationRequested && version == _sesion.Version;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        var origen = CuentaOrigen?.Id;
        var destino = CuentaDestino?.Id;
        var consultaOrigen = _consultaOrigen;
        var consultaDestino = _consultaDestino;
        bool MismaTransferencia() => solicitud is not TransferirEntreCuentasAhorro || (origen == CuentaOrigen?.Id && destino == CuentaDestino?.Id && consultaOrigen == _consultaOrigen && consultaDestino == _consultaDestino);
        var modal = _navigationStore.CurrentModalViewModel;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => contexto() && MismaTransferencia() && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private long _consultaOrigen;
    private long _consultaDestino;

    [ObservableProperty] private string _numeroCuentaOrigen = string.Empty;
    [ObservableProperty] private string _numeroCuentaDestino = string.Empty;
    [ObservableProperty] private CuentaAhorroDto? _cuentaOrigen;
    [ObservableProperty] private CuentaAhorroDto? _cuentaDestino;
    [ObservableProperty] private decimal? _monto;
    [ObservableProperty] private string _concepto = string.Empty;
    [ObservableProperty] private Guid _operacionId;
    [ObservableProperty] private bool _mostrarRecibo;
    [ObservableProperty] private string _origenRecibo = string.Empty;
    [ObservableProperty] private string _destinoRecibo = string.Empty;
    [ObservableProperty] private string? _errorConsulta;
    public bool HayErrorConsulta => !string.IsNullOrWhiteSpace(ErrorConsulta);
    partial void OnErrorConsultaChanged(string? value) { OnPropertyChanged(nameof(HayErrorConsulta)); NotificarEstado(); }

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
        if (IsBusy || MostrarRecibo) return;
        (NumeroCuentaOrigen, NumeroCuentaDestino) = (NumeroCuentaDestino, NumeroCuentaOrigen);
        (CuentaOrigen, CuentaDestino) = (CuentaDestino, CuentaOrigen);
    }

    private bool PuedeConfirmar() =>
        !IsBusy && !HayErrorConsulta && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar)
        && MostrarFormulario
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
        bool registrada = false;
        _navigationStore.ShowConfirmation(
            title: "Transferir entre libretas",
            message: $"Se transferirán $ {monto:N2} de {origen.NumeroCuenta} a {destino.NumeroCuenta}. Esta operación mueve ambos lados en forma conjunta y no utiliza caja.",
            confirmText: "Confirmar transferencia",
            confirmCommand: CrearConfirmacionVigente(async token =>
            {
                if (registrada || IsBusy || MostrarRecibo || CuentaOrigen?.Id != origen.Id || CuentaDestino?.Id != destino.Id
                    || !_sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.AhorrosOperar)) return;
                await EjecutarTransferenciaAsync(origen, destino, monto, concepto, () => registrada = true, token);
            }),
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
        if (IsBusy) return;
        // Después de un fallo de consulta se exigen ambas consultas antes de volver a operar.
        if (HayErrorConsulta) { CuentaOrigen = null; CuentaDestino = null; }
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
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = linked.Token;
        var version = esOrigen ? ++_consultaOrigen : ++_consultaDestino;
        bool Vigente() => version == (esOrigen ? _consultaOrigen : _consultaDestino);
        if (esOrigen) CuentaOrigen = null; else CuentaDestino = null;
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new ObtenerCuentaAhorro(numero), ct);
            ct.ThrowIfCancellationRequested();
            if (!Vigente()) return;
            if (!resultado.EsExitoso)
            {
                ErrorConsulta = "No se pudo actualizar la libreta. Consulte ambos lados antes de volver a operar.";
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
            if (CuentaOrigen is not null && CuentaDestino is not null) ErrorConsulta = null;
        }, ex => { if (!Vigente()) return; ErrorConsulta = "No se pudo actualizar la libreta. Consulte ambos lados antes de volver a operar."; _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Consultando la libreta...", sigueVigente: Vigente);
    }

    private async Task EjecutarTransferenciaAsync(
        CuentaAhorroDto origen,
        CuentaAhorroDto destino,
        decimal monto,
        string? concepto,
        Action alRegistrar,
        CancellationToken ct)
    {
        var vigente = CapturarContexto();
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await EnviarAsync(new TransferirEntreCuentasAhorro(
                origen.Id, destino.Id, monto, _sesion.UsuarioId, concepto), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            OperacionId = resultado.Valor;
            alRegistrar();
            OrigenRecibo = origen.NumeroCuenta; DestinoRecibo = destino.NumeroCuenta;
            // El registro ya existe, aunque las consultas siguientes fallen.
            Monto = monto; Concepto = concepto ?? string.Empty;
            MostrarRecibo = true;
            OnPropertyChanged(nameof(CodigoOperacion));
            await CargarCuentaAsync(esOrigen: true, origen.NumeroCuenta, ct);
            if (!vigente()) return;
            await CargarCuentaAsync(esOrigen: false, destino.NumeroCuenta, ct);
            if (!vigente()) return;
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

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy)) ConfirmarCommand.NotifyCanExecuteChanged();
    }
}
