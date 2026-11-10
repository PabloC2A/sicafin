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
    public bool PuedeCambiarRetencion => Cuenta?.EstaActiva == true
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
    private void BuscarOtroSocio() => _dialogos.MostrarSelectorSocio(socio =>
        IniciarCarga(async ct =>
        {
            var resultado = await _mediador.Send(new ListarCuentasAhorro(socio.Id), ct);
            if (!resultado.EsExitoso) { _navigationStore.MostrarErrores(resultado.Errores); return; }
            var primera = resultado.Valor.FirstOrDefault(c => c.EstaActiva) ?? (resultado.Valor.Count > 0 ? resultado.Valor[0] : null);
            if (primera is null) { _navigationStore.MostrarError("El socio seleccionado no posee libretas de ahorro registradas."); return; }
            BusquedaNumeroCuenta = primera.NumeroCuenta;
            await BuscarAsync(ct);
        }, _navigationStore.MostrarErrorInesperado));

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

    private bool PuedeAplicarCargo() => ObtenerError(nameof(MontoCargo)) is null;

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

            Cuenta = r.Valor;
            if (MediosPago.Count == 0)
                await CargarMediosPagoAsync(_mediador, ct);
            await CargarTurnoAsync(_mediador, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task CapitalizarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        _navigationStore.ShowConfirmation(
            title: "Confirmar capitalización",
            message: "¿Capitalizar el interés causado hasta hoy en la cuenta " + numero + "?",
            confirmText: "Capitalizar interés",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCapitalizacionManualAsync(cuentaId, token)),
            isDanger: false,
            details: [("Cuenta:", numero)]);
        await Task.CompletedTask;
    }

    private async Task EjecutarCapitalizacionManualAsync(Guid cuentaId, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CapitalizarInteresConRetencion(cuentaId, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Interés neto capitalizado: $ {r.Valor:N2}.");
            await RecargarCuentaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task CapitalizarAlCorteAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        _navigationStore.ShowConfirmation(
            title: "Capitalizar al corte",
            message: $"¿Capitaliza el interés acumulado desde el último corte de la libreta {numero} (prorrateo diario, sin retención manual)?",
            confirmText: "Capitalizar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCapitalizacionCorteAsync(cuentaId, token)),
            isDanger: false);
        await Task.CompletedTask;
    }

    private async Task EjecutarCapitalizacionCorteAsync(Guid cuentaId, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CapitalizarInteres(
                cuentaId, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito("Interés al corte capitalizado (si el cálculo dio cero, no hubo cambios).");
            await RecargarCuentaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Capitalizando interés al corte...");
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
            confirmCommand: new AsyncRelayCommand(token => EjecutarCambioRetencionAsync(cuentaId, aplicar, token)),
            isDanger: !aplicar,
            details: [("Libreta:", numero), ("Nuevo estado:", aplicar ? "Retiene impuesto" : "Exonerada")]);
    }

    private async Task EjecutarCambioRetencionAsync(Guid cuentaId, bool aplicar, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(
                new ActualizarRetencionCuentaAhorro(cuentaId, aplicar, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito(aplicar
                ? "Retención tributaria activada."
                : "La cuenta quedó exonerada de retención tributaria.");
            await RecargarCuentaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Actualizando retención tributaria...");
    }

    [RelayCommand(CanExecute = nameof(PuedeAplicarCargo))]
    private async Task AplicarCargoAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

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
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCargoAsync(cuentaId, monto, concepto, token)),
            isDanger: false,
            details: [("Cuenta:", numero), ("Monto:", $"$ {monto:N2}"), ("Concepto:", concepto)]);
        await Task.CompletedTask;
    }

    private async Task EjecutarCargoAsync(Guid cuentaId, decimal monto, string concepto, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new AplicarCargoAhorro(
                cuentaId, monto, _sesion.UsuarioId, concepto == "Sin concepto" ? null : concepto), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Cargo de $ {monto:N2} aplicado.");
            MontoCargo = null;
            await RecargarCuentaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Cerrar()
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte la libreta a liquidar.");
            return;
        }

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
        _navigationStore.ShowConfirmation(
            title: "Cierre definitivo de libreta",
            message: RetirarSaldoAlCerrar
                ? $"¿Confirma entregar el saldo de la cuenta {numero} y cerrarla definitivamente?"
                : $"¿Confirma el cierre de la cuenta {numero}? Es irreversible.",
            confirmText: "Cerrar libreta",
            confirmCommand: new AsyncRelayCommand(async ct => await EjecutarCierreAsync(ct)),
            isDanger: true,
            details:
            [
                ("Nº Libreta:", numero),
                ("Saldo a entregar:", RetirarSaldoAlCerrar ? $"$ {Cuenta.Saldo:N2}" : "$ 0.00"),
                ("Medio de pago:", medio?.Nombre ?? "No aplica"),
            ]);
    }

    [RelayCommand]
    private void InteresMensual()
    {
        _navigationStore.ShowConfirmation(
            title: "Interés mensual masivo",
            message: "Se devengará y abonará el interés de TODAS las libretas activas hasta hoy.",
            confirmText: "Ejecutar",
            confirmCommand: new AsyncRelayCommand(async ct => await EjecutarInteresMensualAsync(ct)),
            isDanger: true);
    }

    private async Task EjecutarCierreAsync(CancellationToken ct)
    {
        _navigationStore.CloseModal();
        if (Cuenta is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var numero = Cuenta.NumeroCuenta;
            var medio = MediosPago.FirstOrDefault(m => m.Id == MedioPagoId);
            var r = await _mediador.Send(new CerrarCuentaAhorro(
                Cuenta.Id,
                _sesion.UsuarioId,
                RetirarSaldoAlCerrar,
                RetirarSaldoAlCerrar ? MedioPagoId : null,
                RetirarSaldoAlCerrar && medio?.EsEfectivo == true ? TurnoActivo?.Id : null,
                RetirarSaldoAlCerrar && !string.IsNullOrWhiteSpace(Referencia) ? Referencia.Trim() : null,
                RetirarSaldoAlCerrar && !string.IsNullOrWhiteSpace(Banco) ? Banco.Trim() : null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Libreta {numero} cerrada.");
            await RecargarCuentaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarInteresMensualAsync(CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new EjecutarInteresMensual(_sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Interés mensual aplicado a {r.Valor} libretas.");
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Liquidando interés mensual...");
    }

    private async Task RecargarCuentaAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            return;
        }

        var r = await _mediador.Send(new ObtenerCuentaAhorro(Cuenta.NumeroCuenta), ct);
        if (r.EsExitoso)
        {
            Cuenta = r.Valor;
        }
    }
}
