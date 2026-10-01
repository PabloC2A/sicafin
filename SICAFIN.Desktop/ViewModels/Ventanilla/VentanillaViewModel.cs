using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Tablero de ventanilla: estado del turno abierto, movimientos del día
/// y registro de entradas/salidas/ajustes de efectivo.
/// </summary>
public sealed partial class VentanillaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private TurnoCajaDto? _turnoAbierto;

    [ObservableProperty]
    private string _tipoMovimiento = "Entrada";

    [ObservableProperty]
    private decimal? _montoMovimiento;

    [ObservableProperty]
    private string? _descripcionMovimiento;

    [ObservableProperty]
    private int _pasoMovimiento;

    public ObservableCollection<MovimientoCajaDto> Movimientos { get; } = [];

    public PaginadorLista<MovimientoCajaDto> PaginadorMovimientos { get; } = new(8);
    public ObservableCollection<string> TiposMovimiento { get; } = ["Entrada", "Salida", "Ajuste"];

    public bool HayTurnoAbierto => TurnoAbierto is not null;

    public string EstadoTexto => TurnoAbierto is null
        ? "Ventanilla cerrada — abra un turno para operar"
        : $"Turno abierto desde {TurnoAbierto.AperturaEn:dd/MM/yyyy HH:mm} · Saldo $ {TurnoAbierto.SaldoSistema:N2}";

    /// <summary>
    /// Saldo que quedaría tras registrar el movimiento (vista previa del paso 3).
    /// El ajuste va firmado: suma o resta según su signo.
    /// </summary>
    public decimal? SaldoResultante => (TurnoAbierto?.SaldoSistema, MontoMovimiento) switch
    {
        (decimal saldo, decimal monto) => TipoMovimiento switch
        {
            "Entrada" => saldo + monto,
            "Salida" => saldo - monto,
            "Ajuste" => saldo + monto,
            _ => null,
        },
        _ => null,
    };

    public bool EsAjuste => TipoMovimiento == "Ajuste";

    /// <summary>Mínimo del campo monto: el ajuste admite negativos.</summary>
    public decimal MinimoMonto => EsAjuste ? -999999999m : 0m;

    /// <summary>
    /// Validador por paso del asistente de movimiento: paso 1 exige monto
    /// y descripción (el ajuste la pide firmada); el resto avanza libre.
    /// </summary>
    public Func<int, bool> ValidadorPaso => ValidarPaso;

    private bool ValidarPaso(int paso) => paso switch
    {
        1 => ValidarMonto() & ValidarDescripcion(),
        _ => true,
    };

    public VentanillaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando ventanilla...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        IniciarCarga(CargarAsync, _navigationStore.MostrarErrorInesperado);
    }

    partial void OnTurnoAbiertoChanged(TurnoCajaDto? value)
    {
        Movimientos.Clear();
        if (value != null)
        {
            foreach (var m in value.Movimientos.OrderByDescending(x => x.Fecha))
            {
                Movimientos.Add(m);
            }
        }

        PaginadorMovimientos.RefrescarFuente(Movimientos);
        OnPropertyChanged(nameof(HayTurnoAbierto));
        OnPropertyChanged(nameof(EstadoTexto));
        OnPropertyChanged(nameof(SaldoResultante));
    }

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        await CargarAsync(ct);
    }

    [RelayCommand]
    private void IrApertura()
    {
        _navigationStore.SolicitarNavegacion(Rutas.AperturaTurno);
    }

    [RelayCommand]
    private void IrArqueo()
    {
        _navigationStore.SolicitarNavegacion(Rutas.ArqueoCaja);
    }

    [RelayCommand]
    private void IrHistorial()
    {
        _navigationStore.SolicitarNavegacion(Rutas.HistorialTurnos);
    }

    partial void OnTipoMovimientoChanged(string value)
    {
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(EsAjuste));
        OnPropertyChanged(nameof(MinimoMonto));
        RevalidarSiTieneError(nameof(MontoMovimiento), ValidarMonto);
        RevalidarSiTieneError(nameof(DescripcionMovimiento), ValidarDescripcion);
        RegistrarMovimientoCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoMovimientoChanged(decimal? value)
    {
        OnPropertyChanged(nameof(SaldoResultante));
        RevalidarSiTieneError(nameof(MontoMovimiento), ValidarMonto);
        RegistrarMovimientoCommand.NotifyCanExecuteChanged();
    }

    partial void OnDescripcionMovimientoChanged(string? value)
    {
        RevalidarSiTieneError(nameof(DescripcionMovimiento), ValidarDescripcion);
        RegistrarMovimientoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrarMovimiento() => !HasErrors;

    [RelayCommand]
    private void LimpiarMovimiento()
    {
        TipoMovimiento = "Entrada";
        MontoMovimiento = null;
        DescripcionMovimiento = null;
        LimpiarErrores();
        PasoMovimiento = 0;
    }

    private bool ValidarMonto()
    {
        if (EsAjuste)
        {
            bool distintoCero = MontoMovimiento is not null && MontoMovimiento.Value != 0;
            AsignarError(nameof(MontoMovimiento), distintoCero ? null : "El ajuste no puede ser cero (use negativo para restar).");
            return distintoCero;
        }

        return ValidarMontoPositivo(MontoMovimiento, nameof(MontoMovimiento), "monto");
    }

    private bool ValidarDescripcion()
    {
        bool exige = TipoMovimiento == "Ajuste";
        bool valido = !exige || !string.IsNullOrWhiteSpace(DescripcionMovimiento);
        AsignarError(
            nameof(DescripcionMovimiento),
            valido ? null : "El ajuste exige descripción firmada obligatoria.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeRegistrarMovimiento))]
    private async Task RegistrarMovimientoAsync(CancellationToken ct)
    {
        if (TurnoAbierto is null)
        {
            _navigationStore.ShowError("No hay turno abierto. Abra la ventanilla primero.");
            return;
        }

        bool valido = ValidarMonto();
        valido &= ValidarDescripcion();
        if (!valido)
        {
            RegistrarMovimientoCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new RegistrarMovimientoTurno(
                TurnoAbierto.Id, TipoMovimiento, MontoMovimiento ?? 0m, usuarioId,
                string.IsNullOrWhiteSpace(DescripcionMovimiento) ? null : DescripcionMovimiento.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Movimiento de {TipoMovimiento} por $ {MontoMovimiento:N2} registrado.");
            TipoMovimiento = "Entrada";
            MontoMovimiento = null;
            DescripcionMovimiento = null;
            LimpiarErrores();
            PasoMovimiento = 0;
            await CargarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Registrando movimiento...");
    }

    private async Task CargarAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            TurnoAbierto = r.Valor;
        }, _navigationStore.MostrarErrorInesperado);
    }
}
