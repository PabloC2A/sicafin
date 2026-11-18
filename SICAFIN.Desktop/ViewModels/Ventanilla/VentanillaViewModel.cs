using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Tablero de ventanilla: estado del turno abierto, movimientos del día
/// y registro de entradas/salidas/ajustes de efectivo.
/// </summary>
public sealed partial class VentanillaViewModel : ConsultaTurnoViewModelBase
{

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is nameof(IsBusy) or nameof(ErrorCarga) or nameof(TurnoAbierto))
        {
            RegistrarMovimientoCommand.NotifyCanExecuteChanged();
        }
    }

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

    public string EstadoTexto => TurnoAbierto is null
        ? "Su usuario no tiene un turno asignado. Revise la disponibilidad de las cajas antes de abrir uno."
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

    public string DescripcionEtiqueta => EsAjuste ? "Descripción *" : "Descripción";
    public decimal EntradasTurno => Movimientos.Where(m => m.Tipo == "Entrada").Sum(m => m.Monto);
    public decimal SalidasTurno => Movimientos.Where(m => m.Tipo == "Salida").Sum(m => m.Monto);
    public decimal AjustesTurno => Movimientos.Where(m => m.Tipo == "Ajuste").Sum(m => m.Efecto);
    public bool HayMovimientos => Movimientos.Count > 0;
    public bool SaldoPrevistoDisponible => SaldoResultante is not null;

    public bool EsAjuste => TipoMovimiento == "Ajuste";

    /// <summary>Mínimo del campo monto: el ajuste admite negativos.</summary>
    public decimal MinimoMonto => EsAjuste ? -999999999m : 0m;

    /// <summary>
    /// Validador por paso del asistente de movimiento: paso 1 exige monto
    /// y descripción (el ajuste la pide firmada); el resto avanza libre.
    /// </summary>
    public Func<int, bool> ValidadorPaso => ValidarPaso;

    private bool ValidarPaso(int paso)
    {
        if (paso != 1) return true;
        var montoValido = ValidarMonto();
        var descripcionValida = ValidarDescripcion();
        return montoValido && descripcionValida;
    }

    public VentanillaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
        : base(mediador, sesion, navigationStore)
    {
        BusyMessage = "Cargando ventanilla...";
        IniciarCarga(CargarAsync, Navegacion.MostrarErrorInesperado);
    }

    protected override void AlCambiarTurno(TurnoCajaDto? value)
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
        OnPropertyChanged(nameof(EntradasTurno));
        OnPropertyChanged(nameof(SalidasTurno));
        OnPropertyChanged(nameof(AjustesTurno));
        OnPropertyChanged(nameof(HayMovimientos));
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(SaldoPrevistoDisponible));
    }

    [RelayCommand]
    private async Task RefrescarAsync(CancellationToken ct)
    {
        if (IsBusy) return;
        await CargarAsync(ct);
    }

    [RelayCommand]
    private void IrApertura()
    {
        Navegacion.SolicitarNavegacion(Rutas.AperturaTurno);
    }

    [RelayCommand]
    private void IrArqueo()
    {
        Navegacion.SolicitarNavegacion(Rutas.ArqueoCaja);
    }

    [RelayCommand]
    private void IrHistorial()
    {
        Navegacion.SolicitarNavegacion(Rutas.HistorialTurnos);
    }

    partial void OnTipoMovimientoChanged(string value)
    {
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(SaldoPrevistoDisponible));
        OnPropertyChanged(nameof(EsAjuste));
        OnPropertyChanged(nameof(DescripcionEtiqueta));
        OnPropertyChanged(nameof(MinimoMonto));
        RevalidarSiTieneError(nameof(MontoMovimiento), ValidarMonto);
        RevalidarSiTieneError(nameof(DescripcionMovimiento), ValidarDescripcion);
        RegistrarMovimientoCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoMovimientoChanged(decimal? value)
    {
        OnPropertyChanged(nameof(SaldoResultante));
        OnPropertyChanged(nameof(SaldoPrevistoDisponible));
        RevalidarSiTieneError(nameof(MontoMovimiento), ValidarMonto);
        RegistrarMovimientoCommand.NotifyCanExecuteChanged();
    }

    partial void OnDescripcionMovimientoChanged(string? value)
    {
        RevalidarSiTieneError(nameof(DescripcionMovimiento), ValidarDescripcion);
        RegistrarMovimientoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeRegistrarMovimiento() => TienePermisoOperacion && PuedeEditar && !HasErrors;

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
        if (!TienePermisoOperacion || !PuedeEditar) return;
        if (TurnoAbierto is null)
        {
            Navegacion.MostrarError("No hay turno abierto. Abra la ventanilla primero.");
            return;
        }

        bool valido = ValidarMonto();
        valido &= ValidarDescripcion();
        if (!valido)
        {
            RegistrarMovimientoCommand.NotifyCanExecuteChanged();
            return;
        }

        var turnoId = TurnoAbierto.Id; var tipo = TipoMovimiento; var monto = MontoMovimiento!.Value;
        var descripcion = string.IsNullOrWhiteSpace(DescripcionMovimiento) ? null : DescripcionMovimiento.Trim();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = Sesion.UsuarioId;
            var r = await EnviarAsync(new RegistrarMovimientoTurno(
                turnoId, tipo, monto, usuarioId, descripcion), ct);
            if (!r.EsExitoso)
            {
                Navegacion.MostrarErrores(r.Errores);
                return;
            }

            Navegacion.MostrarExito($"Movimiento de {tipo} por $ {monto:N2} registrado.");
            TipoMovimiento = "Entrada";
            MontoMovimiento = null;
            DescripcionMovimiento = null;
            LimpiarErrores();
            PasoMovimiento = 0;
            await CargarAsync(ct);
        }, Navegacion.MostrarErrorInesperado, mensaje: "Registrando movimiento...");
    }

    private Task CargarAsync(CancellationToken ct)
        => CargarTurnoActualAsync(ct);
}
