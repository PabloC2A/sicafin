using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Mantenimiento de libreta: capitalización de intereses, cargos,
/// cierre e interés mensual masivo.
/// </summary>
public sealed partial class AhorroMantenimientoViewModel : MediosPagoBase
{
    private long _revisionCarga;
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida;
        var version = _sesion.Version;
        var revision = _revisionCarga;
        var entidad = Cuenta?.Id;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revisionCarga && entidad == Cuenta?.Id;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
    {
        var contexto = CapturarContexto();
        var modal = _navigationStore.CurrentModalViewModel;
        return SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion,
            () => contexto() && ReferenceEquals(modal, _navigationStore.CurrentModalViewModel), TokenVida, ct);
    }

    private IAsyncRelayCommand CrearConfirmacionVigente(Func<CancellationToken, Task> ejecutar)
    {
        var contexto = CapturarContexto();
        return ConfirmacionVigente.Crear(_sesion, ejecutar, () => contexto() && !IsBusy, TokenVida);
    }

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private string _busquedaNumeroCuenta = string.Empty;

    [ObservableProperty]
    private CuentaAhorroDto? _cuenta;

    [ObservableProperty]
    private int? _diasInteres = 30;

    [ObservableProperty]
    private decimal? _montoCargo;

    [ObservableProperty]
    private string _conceptoCargo = "Gasto administrativo";

    [ObservableProperty]
    private bool _retirarSaldoAlCerrar;

    public bool TieneCuenta => Cuenta != null;
    public bool PuedeCambiarRetencion => Cuenta?.EstaActiva == true && !IsBusy && !HayErrorConsulta
        && _sesion.Tiene(Permisos.ContabilidadRegistrar)
        && (Cuenta.RetieneImpuesto || Cuenta.GrupoImpuestoId is not null);
    public string EstadoRetencion => Cuenta?.RetieneImpuesto == true ? "Activa" : "No aplica";
    public string AccionRetencion => Cuenta?.RetieneImpuesto == true ? "Exonerar retención" : "Activar retención";
    public string AyudaRetencion => Cuenta is null
        ? string.Empty
        : Cuenta.RetieneImpuesto
            ? "La retención se descontará de los próximos intereses abonados."
            : Cuenta.GrupoImpuestoId is null
                ? "No puede activarse porque la cuenta se abrió sin un grupo tributario."
                : "Puede activarse para los próximos intereses abonados.";

    public AhorroMantenimientoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService? dialogos = null)
    {
        BusyMessage = "Procesando...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos ?? new DialogService(mediador, navigationStore);
    }

    [RelayCommand]
    private void VolverALibreta() => _navigationStore.IrAAhorros(Cuenta?.NumeroCuenta);

    [RelayCommand]
    private void BuscarOtroSocio()
    {
        var vigente = CapturarContexto();
        _dialogos.MostrarSelectorSocio(socio =>
        {
            if (!vigente()) return;
            IniciarCarga(async ct =>
        {
            var resultado = await EnviarAsync(new ListarCuentasAhorro(socio.Id), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            var primera = resultado.Valor.FirstOrDefault(c => c.EstaActiva) ?? (resultado.Valor.Count > 0 ? resultado.Valor[0] : null);
            if (primera is null) { _navigationStore.MostrarError("El socio seleccionado no posee libretas de ahorro registradas."); return; }
            BusquedaNumeroCuenta = primera.NumeroCuenta;
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
        });
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value)
    {
        OnPropertyChanged(nameof(TieneCuenta));
        RetirarSaldoAlCerrar = false;
        OnPropertyChanged(nameof(MostrarMedioPagoCierre));
        OnPropertyChanged(nameof(PuedeCambiarRetencion));
        OnPropertyChanged(nameof(EstadoRetencion));
        OnPropertyChanged(nameof(AccionRetencion));
        OnPropertyChanged(nameof(AyudaRetencion));
        CambiarRetencionCommand.NotifyCanExecuteChanged();
    }

    partial void OnRetirarSaldoAlCerrarChanged(bool value)
    {
        OnPropertyChanged(nameof(MostrarMedioPagoCierre));
    }

    public bool MostrarMedioPagoCierre => RetirarSaldoAlCerrar && Cuenta?.Saldo != 0m;

    partial void OnBusquedaNumeroCuentaChanged(string value)
    {
        RevalidarSiTieneError(nameof(BusquedaNumeroCuenta), ValidarBusqueda);
        BuscarCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCargoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCargo), ValidarMontoCargo);
        AplicarCargoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeBuscar() => ObtenerError(nameof(BusquedaNumeroCuenta)) is null;

    private bool PuedeAplicarCargo() => PuedeOperarCuenta && ObtenerError(nameof(MontoCargo)) is null;

    private bool ValidarBusqueda()
    {
        bool valido = !string.IsNullOrWhiteSpace(BusquedaNumeroCuenta);
        AsignarError(nameof(BusquedaNumeroCuenta), valido ? null : TextosComunes.IngreseNumeroCuenta);
        return valido;
    }

    private bool ValidarMontoCargo()
    {
        return ValidarMontoPositivo(MontoCargo, nameof(MontoCargo), "monto del cargo");
    }

    public void CargarPorNumero(string numeroCuenta)
    {
        BusquedaNumeroCuenta = numeroCuenta;
        IniciarCarga(BuscarAsync, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeBuscar))]
    private async Task BuscarAsync(CancellationToken ct)
    {
        _revisionCarga++;
        if (!ValidarBusqueda())
        {
            BuscarCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            await ConsultarCuentaAsync(BusquedaNumeroCuenta.Trim(), ct);
            if (HayErrorConsulta) return;
            MediosPago.Clear(); MedioPagoId = Guid.Empty;
            if (MediosPago.Count == 0)
                await CargarMediosPagoAsync(token => EnviarAsync(new SICAFIN.Application.Catalogos.Consultas.ListarMediosPago(SoloActivos: true), token), ct);
            await CargarTurnoAsync(token => EnviarAsync(new SICAFIN.Application.Caja.Consultas.ObtenerTurnoDelOperador(), token), ct);
        }, ex => { ErrorConsulta = "No se pudo consultar la cuenta. Intente nuevamente."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    [RelayCommand(CanExecute = nameof(PuedeCapitalizar))]
    private async Task CapitalizarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

        if (!PuedeCapitalizar) return;
        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        _navigationStore.ShowConfirmation(
            title: "Confirmar capitalización",
            message: "¿Capitalizar el interés causado hasta hoy en la cuenta " + numero + "?",
            confirmText: "Capitalizar interés",
            confirmCommand: CrearAccionMantenimiento(new CapitalizarInteresConRetencion(cuentaId, _sesion.UsuarioId), cuentaId, Permisos.ContabilidadRegistrar, neto => $"Interés neto capitalizado: $ {neto:N2}."),
            isDanger: false,
            details: [("Cuenta:", numero)]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeCapitalizar))]
    private async Task CapitalizarAlCorteAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

        if (!PuedeCapitalizar) return;
        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        _navigationStore.ShowConfirmation(
            title: "Capitalizar al corte",
            message: $"¿Capitaliza el interés acumulado desde el último corte de la libreta {numero} (según las condiciones y la retención tributaria de la cuenta)?",
            confirmText: "Capitalizar",
            confirmCommand: CrearAccionMantenimiento(new CapitalizarInteres(cuentaId, _sesion.UsuarioId), cuentaId, Permisos.ContabilidadRegistrar, _ => "Interés al corte capitalizado (si el cálculo dio cero, no hubo cambios)."),
            isDanger: false);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeCambiarRetencion))]
    private void CambiarRetencion()
    {
        if (Cuenta is null || !PuedeCambiarRetencion)
            return;

        var aplicar = !Cuenta.RetieneImpuesto;
        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        _navigationStore.ShowConfirmation(
            title: aplicar ? "Activar retención tributaria" : "Exonerar retención tributaria",
            message: aplicar
                ? $"La retención se aplicará a los próximos intereses abonados en la libreta {numero}."
                : $"Los próximos intereses de la libreta {numero} se abonarán sin retención tributaria.",
            confirmText: aplicar ? "Activar retención" : "Exonerar",
            confirmCommand: CrearAccionMantenimiento(new ActualizarRetencionCuentaAhorro(cuentaId, aplicar, _sesion.UsuarioId), cuentaId, Permisos.ContabilidadRegistrar, _ => aplicar ? "Retención tributaria activada." : "La cuenta quedó exonerada de retención tributaria."),
            isDanger: !aplicar,
            details: [("Libreta:", numero), ("Nuevo estado:", aplicar ? "Retiene impuesto" : "Exonerada")]);
    }

    [RelayCommand(CanExecute = nameof(PuedeAplicarCargo))]
    private async Task AplicarCargoAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

        if (!PuedeOperarCuenta) return;
        if (!ValidarMontoCargo())
        {
            AplicarCargoCommand.NotifyCanExecuteChanged();
            return;
        }

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        var monto = MontoCargo ?? 0m;
        var concepto = string.IsNullOrWhiteSpace(ConceptoCargo) ? "Sin concepto" : ConceptoCargo.Trim();
        _navigationStore.ShowConfirmation(
            title: "Confirmar cargo administrativo",
            message: $"¿Aplicar un cargo de $ {monto:N2} a la cuenta {numero}?",
            confirmText: "Aplicar cargo",
            confirmCommand: CrearAccionMantenimiento(new AplicarCargoAhorro(cuentaId, monto, _sesion.UsuarioId, concepto == "Sin concepto" ? null : concepto), cuentaId, Permisos.AhorrosOperar, _ => $"Cargo de $ {monto:N2} aplicado.", () => MontoCargo = null),
            isDanger: false,
            details: [("Cuenta:", numero), ("Monto:", $"$ {monto:N2}"), ("Concepto:", concepto)]);
        await Task.CompletedTask;
    }

    [RelayCommand(CanExecute = nameof(PuedeOperarCuenta))]
    private void Cerrar()
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte la libreta a liquidar.");
            return;
        }

        if (!PuedeOperarCuenta) return;
        if (Cuenta.Saldo != 0m && !RetirarSaldoAlCerrar)
        {
            _navigationStore.MostrarError($"Para cerrar sin entregar fondos, el saldo debe ser $ 0.00. Actual: $ {Cuenta.Saldo:N2}. También puede activar «Entregar el saldo».");
            return;
        }

        MedioPagoDto? medio = null;
        if (RetirarSaldoAlCerrar)
        {
            medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoId);
            if (medio is null || !ValidarMedioPago() || !ValidarReferencia())
            {
                _navigationStore.MostrarError("Elija y complete el medio con el que se entregará el saldo.");
                return;
            }

            if (medio.EsEfectivo && TurnoActivo is null)
            {
                _navigationStore.MostrarError("La entrega en efectivo requiere un turno de caja abierto.");
                return;
            }
        }

        var numero = Cuenta.NumeroCuenta;
        var entregar = RetirarSaldoAlCerrar;
        var turnoId = entregar && medio?.EsEfectivo == true ? TurnoActivo?.Id : null;
        var referencia = entregar && medio?.EsEfectivo == false && !string.IsNullOrWhiteSpace(Referencia) ? Referencia.Trim() : null;
        var banco = entregar && medio?.EsEfectivo == false && !string.IsNullOrWhiteSpace(Banco) ? Banco.Trim() : null;
        var comando = new CerrarCuentaAhorro(Cuenta.Id, _sesion.UsuarioId, entregar, entregar ? medio?.Id : null, turnoId, referencia, banco);
        _navigationStore.ShowConfirmation(
            title: "Cierre definitivo de libreta",
            message: RetirarSaldoAlCerrar
                ? $"¿Confirma entregar el saldo de la cuenta {numero} y cerrarla definitivamente?"
                : $"¿Confirma el cierre de la cuenta {numero}? Es irreversible.",
            confirmText: "Cerrar libreta",
            confirmCommand: CrearAccionMantenimiento(comando, Cuenta.Id, Permisos.AhorrosOperar, _ => $"Libreta {numero} cerrada.", turnoRevisado: turnoId),
            isDanger: true,
            details:
            [
                ("Nº Libreta:", numero),
                ("Saldo actual antes de liquidar interés:", RetirarSaldoAlCerrar ? $"$ {Cuenta.Saldo:N2}" : "$ 0.00"),
                ("Medio de pago:", medio?.Nombre ?? "No aplica"),
            ]);
    }

    [RelayCommand(CanExecute = nameof(PuedeEjecutarInteres))]
    private void InteresMensual()
    {
        if (!PuedeEjecutarInteres) return;
        _navigationStore.ShowConfirmation(
            title: "Interés mensual masivo",
            message: "Se devengará y abonará el interés de TODAS las libretas activas hasta hoy.",
            confirmText: "Ejecutar",
            confirmCommand: CrearAccionMantenimiento(new EjecutarInteresMensual(_sesion.UsuarioId), null, Permisos.ContabilidadRegistrar, total => $"Interés mensual aplicado a {total} libretas."),
            isDanger: true);
    }

}
