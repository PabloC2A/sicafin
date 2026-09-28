using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Mantenimiento de aportaciones: liquidación/cierre y excedentes de asamblea
/// (distribución masiva y pago de dividendos en ventanilla).
/// </summary>
public sealed partial class AporteMantenimientoViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private Guid _medioPagoLiquidacionId;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    [ObservableProperty]
    private int _ejercicio;

    [ObservableProperty]
    private decimal? _montoTotalExcedentes;

    [ObservableProperty]
    private FilaExcedenteDto? _cuentaExcedenteSeleccionada;

    [ObservableProperty]
    private Guid _medioPagoDividendoId;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaExcedenteDto> CuentasConExcedente { get; } = [];

    public string TurnoTexto => TurnoActivo is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

    public string AvisoExcedentes => CuentasConExcedente.Count == 0
        ? "No existen dividendos pendientes de cobro."
        : $"{CuentasConExcedente.Count} cuenta(s) con dividendos disponibles.";

    public AporteMantenimientoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando mantenimiento de aportes...";
        Ejercicio = fecha.Hoy.Year - 1;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnTurnoActivoChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoTexto));

    partial void OnMedioPagoLiquidacionIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(MedioPagoLiquidacionId), ValidarMedioLiquidacion);
        LiquidarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoTotalExcedentesChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoTotalExcedentes), ValidarMontoExcedentes);
        DistribuirExcedentesCommand.NotifyCanExecuteChanged();
    }

    partial void OnMedioPagoDividendoIdChanged(Guid value)
    {
        RevalidarSiTieneError(nameof(MedioPagoDividendoId), ValidarMedioDividendo);
        PagarDividendoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeLiquidar() => ObtenerError(nameof(MedioPagoLiquidacionId)) is null;

    private bool PuedeDistribuir() => ObtenerError(nameof(MontoTotalExcedentes)) is null;

    private bool PuedePagarDividendo() => ObtenerError(nameof(MedioPagoDividendoId)) is null;

    private bool ValidarMedioLiquidacion()
    {
        bool valido = MediosPago.Any(m => m.Id == MedioPagoLiquidacionId);
        AsignarError(
            nameof(MedioPagoLiquidacionId),
            valido ? null : "Seleccione el medio de pago para liquidar y devolver los haberes.");
        return valido;
    }

    private bool ValidarMontoExcedentes()
    {
        bool valido = MontoTotalExcedentes is > 0;
        AsignarError(
            nameof(MontoTotalExcedentes),
            valido ? null : "El monto total a distribuir debe ser mayor a cero.");
        return valido;
    }

    private bool ValidarMedioDividendo()
    {
        bool valido = MediosPago.Any(m => m.Id == MedioPagoDividendoId);
        AsignarError(
            nameof(MedioPagoDividendoId),
            valido ? null : "Seleccione un medio de pago de ventanilla.");
        return valido;
    }

    public void Inicializar(AporteCuentaParams? parametros)
    {
        IniciarCarga(ct => CargarAsync(parametros, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Volver()
    {
        if (Cuenta is null)
        {
            _navigationStore.SolicitarNavegacion(Rutas.Aportes);
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.Aportes, Cuenta.ClienteId);
    }

    [RelayCommand(CanExecute = nameof(PuedeLiquidar))]
    private async Task LiquidarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.ShowError("Seleccione una cuenta de aportaciones activa.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoLiquidacionId);
        if (medio is null)
        {
            ValidarMedioLiquidacion();
            LiquidarCommand.NotifyCanExecuteChanged();
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.ShowError("Regla de Ventanilla: la devolución en efectivo exige turno de caja abierto.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        var socioId = Cuenta.ClienteId;
        var total = Cuenta.Total;
        _navigationStore.ShowConfirmation(
            title: "Liquidación y cierre",
            message: $"¿Confirma liquidar la cuenta {numero} por $ {total:N2} y cerrarla formalmente?",
            confirmText: "Confirmar liquidación",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarLiquidacionAsync(numero, socioId, medio, token)),
            isDanger: true,
            details:
            [
                ("Cuenta:", numero),
                ("A liquidar:", $"$ {total:N2}"),
                ("Medio de pago:", medio.Nombre),
            ]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeDistribuir))]
    private async Task DistribuirExcedentesAsync(CancellationToken ct)
    {
        if (!ValidarMontoExcedentes())
        {
            DistribuirExcedentesCommand.NotifyCanExecuteChanged();
            return;
        }

        var monto = MontoTotalExcedentes;
        if (monto is null)
        {
            return;
        }

        decimal montoValor = monto.Value;
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = $"Distribuyendo excedentes del ejercicio {Ejercicio}...";
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new DistribuirExcedentes(Ejercicio, montoValor, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"¡Distribución completada! Se asignaron excedentes a {r.Valor} cuenta(s) de aportaciones activas.");
            MontoTotalExcedentes = null;
            await CargarExcedentesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedePagarDividendo))]
    private async Task PagarDividendoAsync(FilaExcedenteDto? fila, CancellationToken ct)
    {
        var seleccion = fila ?? CuentaExcedenteSeleccionada;
        if (seleccion is null)
        {
            _navigationStore.ShowError("Seleccione una cuenta de la lista para proceder con el pago del dividendo.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoDividendoId);
        if (medio is null)
        {
            ValidarMedioDividendo();
            PagarDividendoCommand.NotifyCanExecuteChanged();
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.ShowError("Regla de Ventanilla: el pago en efectivo exige turno de caja abierto.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;
            var r = await _mediador.Send(new PagarDividendo(
                seleccion.CuentaId, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"¡Dividendo pagado exitosamente! Monto: $ {r.Valor:N2}");
            CuentaExcedenteSeleccionada = null;
            await CargarExcedentesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Efectuando pago de dividendo en ventanilla...");
    }

    private async Task CargarAsync(AporteCuentaParams? parametros, CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPago.Add(medio);
                }

                var efectivo = MediosPago.FirstOrDefault(x => x.EsEfectivo)?.Id
                    ?? MediosPago.FirstOrDefault()?.Id ?? Guid.Empty;
                MedioPagoLiquidacionId = efectivo;
                MedioPagoDividendoId = efectivo;
            }

            var t = await _mediador.Send(new ObtenerTurnoDelOperador(), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor;
            }

            if (parametros != null)
            {
                var r = await _mediador.Send(new ListarCuentasAporte(parametros.SocioId), ct);
                if (r.EsExitoso)
                {
                    Cuenta = r.Valor.FirstOrDefault(c => c.NumeroCuenta.Equals(parametros.NumeroCuenta, StringComparison.OrdinalIgnoreCase))
                        ?? r.Valor.FirstOrDefault(c => c.EstaActiva)
                        ?? (r.Valor.Count > 0 ? r.Valor[0] : null);
                }
            }

            await CargarExcedentesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task CargarExcedentesAsync(CancellationToken ct)
    {
        var r = await _mediador.Send(new ListarCuentasConExcedente(), ct);
        if (!r.EsExitoso)
        {
            _navigationStore.MostrarErrores(r.Errores);
            return;
        }

        CuentasConExcedente.Clear();
        foreach (var f in r.Valor)
        {
            CuentasConExcedente.Add(f);
        }

        OnPropertyChanged(nameof(AvisoExcedentes));
    }

    private async Task EjecutarLiquidacionAsync(string numero, Guid socioId, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;

            var r = await _mediador.Send(new CerrarCuentaAporte(Cuenta!.Id, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess("La cuenta de aportaciones ha sido cerrada y liquidada formalmente.");
            _navigationStore.SolicitarNavegacion(Rutas.Aportes, socioId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Liquidando y cerrando cuenta de aportes...");
    }
}
