using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

/// <summary>
/// Mantenimiento de aportaciones: liquidación/cierre y excedentes de asamblea
/// (distribución masiva y pago de dividendos en ventanilla).
/// </summary>
public sealed partial class AporteMantenimientoViewModel : TurnoCajaBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

    [ObservableProperty]
    private CuentaAporteDto? _cuenta;

    [ObservableProperty]
    private Guid _medioPagoLiquidacionId;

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

    public string AvisoExcedentes => CuentasConExcedente.Count == 0
        ? "No hay ganancias por cobrar."
        : $"{CuentasConExcedente.Count} con ganancias disponibles.";

    public AporteMantenimientoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IFechaOperativa fecha)
    {
        BusyMessage = "Cargando mantenimiento de aportes...";
        Ejercicio = fecha.Hoy.Year - 1;
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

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
            valido ? null : "Elija cómo devolver el dinero.");
        return valido;
    }

    private bool ValidarMontoExcedentes()
    {
        bool valido = ValidarMontoPositivo(MontoTotalExcedentes, nameof(MontoTotalExcedentes), "monto total a distribuir");
        return valido;
    }

    private bool ValidarMedioDividendo()
    {
        bool valido = MediosPago.Any(m => m.Id == MedioPagoDividendoId);
        AsignarError(
            nameof(MedioPagoDividendoId),
            valido ? null : "Elija cómo se paga en ventanilla.");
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
            _navigationStore.IrAAportes();
            return;
        }

        _navigationStore.IrAAportes(Cuenta.ClienteId);
    }

    [RelayCommand(CanExecute = nameof(PuedeLiquidar))]
    private async Task LiquidarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Elija una cuenta de aportes activa.");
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
            _navigationStore.MostrarError("Regla de Ventanilla: la devolución en efectivo exige turno de caja abierto.");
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
        var ejercicio = Ejercicio;
        _navigationStore.ShowConfirmation(
            title: "Confirmar reparto de ganancias",
            message: $"¿Distribuir $ {montoValor:N2} entre todas las cuentas de aportes activas del ejercicio {ejercicio}?",
            confirmText: "Distribuir ganancias",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarDistribucionAsync(ejercicio, montoValor, token)),
            isDanger: true,
            details: [("Ejercicio:", ejercicio.ToString(System.Globalization.CultureInfo.InvariantCulture)), ("Monto total:", $"$ {montoValor:N2}"), ("Alcance:", "Todas las cuentas activas")]);
        await Task.CompletedTask;
    }

    private async Task EjecutarDistribucionAsync(int ejercicio, decimal montoValor, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            BusyMessage = $"Distribuyendo excedentes del ejercicio {ejercicio}...";
            var usuarioId = _sesion.UsuarioId;
            var r = await _mediador.Send(new DistribuirExcedentes(ejercicio, montoValor, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"¡Distribución completada! Se asignaron excedentes a {r.Valor} cuenta(s) de aportaciones activas.");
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
            _navigationStore.MostrarError("Elija la cuenta para pagar la ganancia.");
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
            _navigationStore.MostrarError("Regla de Ventanilla: el pago en efectivo exige turno de caja abierto.");
            return;
        }

        var cuentaId = seleccion.CuentaId;
        var numero = seleccion.NumeroCuenta;
        var monto = seleccion.ExcedentePorPagar;
        _navigationStore.ShowConfirmation(
            title: "Confirmar pago de ganancia",
            message: $"¿Pagar $ {monto:N2} a la cuenta {numero}?",
            confirmText: "Pagar ganancia",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarPagoDividendoAsync(cuentaId, numero, monto, medio, token)),
            isDanger: false,
            details: [("Cuenta:", numero), ("Monto:", $"$ {monto:N2}"), ("Forma de pago:", medio.Nombre)]);
        await Task.CompletedTask;
    }

    private async Task EjecutarPagoDividendoAsync(Guid cuentaId, string numero, decimal monto, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = TurnoCaja.TurnoIdParaEfectivo(TurnoActivo, medio.EsEfectivo);
            var r = await _mediador.Send(new PagarDividendo(
                cuentaId, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Ganancia pagada a la cuenta {numero}. Monto: $ {r.Valor:N2}");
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

            await CargarTurnoAsync(_mediador, ct);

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
        if (!await CargaColecciones.CargarAsync(CuentasConExcedente, token => _mediador.Send(new ListarCuentasConExcedente(), token), _navigationStore, ct))
        {
            return;
        }

        OnPropertyChanged(nameof(AvisoExcedentes));
    }

    private async Task EjecutarLiquidacionAsync(string numero, Guid socioId, MedioPagoDto medio, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = _sesion.UsuarioId;
            var turnoId = TurnoCaja.TurnoIdParaEfectivo(TurnoActivo, medio.EsEfectivo);

            var r = await _mediador.Send(new CerrarCuentaAporte(Cuenta!.Id, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito("La cuenta de aportaciones ha sido cerrada y liquidada formalmente.");
            _navigationStore.IrAAportes(socioId);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Liquidando y cerrando cuenta de aportes...");
    }
}
