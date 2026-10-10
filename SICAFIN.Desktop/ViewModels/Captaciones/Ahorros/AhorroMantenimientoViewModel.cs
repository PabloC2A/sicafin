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
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;

/// <summary>
/// Mantenimiento de libreta: capitalización de intereses, cargos,
/// cierre e interés mensual masivo.
/// </summary>
public sealed partial class AhorroMantenimientoViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigationStore;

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

    public bool TieneCuenta => Cuenta != null;

    public AhorroMantenimientoViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Procesando...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    partial void OnCuentaChanged(CuentaAhorroDto? value) => OnPropertyChanged(nameof(TieneCuenta));

    partial void OnBusquedaNumeroCuentaChanged(string value)
    {
        RevalidarSiTieneError(nameof(BusquedaNumeroCuenta), ValidarBusqueda);
        BuscarCommand.NotifyCanExecuteChanged();
    }

    partial void OnDiasInteresChanged(int? value)
    {
        RevalidarSiTieneError(nameof(DiasInteres), ValidarDias);
        CapitalizarCommand.NotifyCanExecuteChanged();
        InteresMensualCommand.NotifyCanExecuteChanged();
    }

    partial void OnMontoCargoChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoCargo), ValidarMontoCargo);
        AplicarCargoCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeBuscar() => ObtenerError(nameof(BusquedaNumeroCuenta)) is null;

    private bool PuedeCapitalizar() => ObtenerError(nameof(DiasInteres)) is null;

    private bool PuedeAplicarCargo() => ObtenerError(nameof(MontoCargo)) is null;

    private bool PuedeInteresMensual() => ObtenerError(nameof(DiasInteres)) is null;

    private bool ValidarBusqueda()
    {
        bool valido = !string.IsNullOrWhiteSpace(BusquedaNumeroCuenta);
        AsignarError(nameof(BusquedaNumeroCuenta), valido ? null : TextosComunes.IngreseNumeroCuenta);
        return valido;
    }

    private bool ValidarDias()
    {
        bool valido = ValidarEnteroPositivo(DiasInteres, nameof(DiasInteres), "número de días");
        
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
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand(CanExecute = nameof(PuedeCapitalizar))]
    private async Task CapitalizarAsync(CancellationToken ct)
    {
        if (Cuenta is null)
        {
            _navigationStore.MostrarError("Consulte una libreta primero.");
            return;
        }

        if (!ValidarDias())
        {
            CapitalizarCommand.NotifyCanExecuteChanged();
            return;
        }

        var cuentaId = Cuenta.Id;
        var numero = Cuenta.NumeroCuenta;
        var dias = DiasInteres ?? 0;
        _navigationStore.ShowConfirmation(
            title: "Confirmar capitalización",
            message: $"¿Capitalizar el interés de {dias} días en la cuenta {numero}?",
            confirmText: "Capitalizar interés",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCapitalizacionManualAsync(cuentaId, dias, token)),
            isDanger: false,
            details: [("Cuenta:", numero), ("Días a liquidar:", dias.ToString(System.Globalization.CultureInfo.InvariantCulture))]);
        await Task.CompletedTask;
    }

    private async Task EjecutarCapitalizacionManualAsync(Guid cuentaId, int dias, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new CapitalizarInteresConRetencion(
                cuentaId, dias, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Interés neto capitalizado: $ {r.Valor:N2} ({dias} días).");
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

        if (Cuenta.Saldo > 0)
        {
            _navigationStore.MostrarError($"Para cerrar, el saldo debe ser $ 0.00. Actual: $ {Cuenta.Saldo:N2}.");
            return;
        }

        var numero = Cuenta.NumeroCuenta;
        _navigationStore.ShowConfirmation(
            title: "Cierre definitivo de libreta",
            message: $"¿Confirma el cierre de la cuenta {numero}? Es irreversible.",
            confirmText: "Cerrar libreta",
            confirmCommand: new AsyncRelayCommand(async ct => await EjecutarCierreAsync(ct)),
            isDanger: true,
            details: [("Nº Libreta:", numero), ("Saldo final:", "$ 0.00")]);
    }

    [RelayCommand(CanExecute = nameof(PuedeInteresMensual))]
    private void InteresMensual()
    {
        if (!ValidarDias())
        {
            InteresMensualCommand.NotifyCanExecuteChanged();
            return;
        }

        var dias = DiasInteres ?? 0;
        _navigationStore.ShowConfirmation(
            title: "Interés mensual masivo",
            message: $"Se liquidará interés de {dias} días a TODAS las libretas activas.",
            confirmText: "Ejecutar",
            confirmCommand: new AsyncRelayCommand(async ct => await EjecutarInteresMensualAsync(dias, ct)),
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
            var r = await _mediador.Send(new CerrarCuentaAhorro(Cuenta.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Libreta {numero} cerrada.");
            await RecargarCuentaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task EjecutarInteresMensualAsync(int dias, CancellationToken ct)
    {
        _navigationStore.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new EjecutarInteresMensual(dias, _sesion.UsuarioId), ct);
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
