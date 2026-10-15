using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

public sealed partial class AporteMantenimientoViewModel
{
    public ObservableCollection<CuentaAhorroDto> CuentasAhorroParaDividendo { get; } = [];

    [ObservableProperty]
    private CuentaAhorroDto? _cuentaAhorroDividendoSeleccionada;

    [ObservableProperty]
    private bool _cargandoCuentasAhorro;

    public bool PuedePagarDividendoEnAhorro => _sesion.Tiene(Permisos.ContabilidadRegistrar);
    public bool MostrarPagoEnAhorro => CuentaExcedenteSeleccionada is not null && PuedePagarDividendoEnAhorro;
    public bool HayCuentasAhorroParaDividendo => CuentasAhorroParaDividendo.Count > 0;
    public bool MostrarSinCuentasAhorroParaDividendo => !CargandoCuentasAhorro && !HayCuentasAhorroParaDividendo;

    partial void OnCuentaExcedenteSeleccionadaChanged(FilaExcedenteDto? value)
    {
        OnPropertyChanged(nameof(MostrarPagoEnAhorro));
        PagarDividendoEnAhorroCommand.NotifyCanExecuteChanged();
    }

    partial void OnCuentaAhorroDividendoSeleccionadaChanged(CuentaAhorroDto? value) =>
        PagarDividendoEnAhorroCommand.NotifyCanExecuteChanged();

    partial void OnCargandoCuentasAhorroChanged(bool value) =>
        OnPropertyChanged(nameof(MostrarSinCuentasAhorroParaDividendo));

    [RelayCommand]
    private void PrepararPagoEnAhorro(FilaExcedenteDto fila)
    {
        if (!PuedePagarDividendoEnAhorro)
            return;

        CuentaExcedenteSeleccionada = fila;
        CuentaAhorroDividendoSeleccionada = null;
        IniciarCarga(ct => CargarCuentasAhorroDelSocioAsync(fila.ClienteId, ct), _navigationStore.MostrarErrorInesperado);
    }

    private bool PuedeConfirmarPagoEnAhorro() =>
        PuedePagarDividendoEnAhorro
        && CuentaExcedenteSeleccionada is not null
        && CuentaAhorroDividendoSeleccionada is not null;

    [RelayCommand(CanExecute = nameof(PuedeConfirmarPagoEnAhorro))]
    private Task PagarDividendoEnAhorroAsync(CancellationToken ct)
    {
        if (CuentaExcedenteSeleccionada is null || CuentaAhorroDividendoSeleccionada is null)
            return Task.CompletedTask;

        var aporte = CuentaExcedenteSeleccionada;
        var ahorro = CuentaAhorroDividendoSeleccionada;
        _navigationStore.ShowConfirmation(
            title: "Depositar ganancia en libreta",
            message: $"Se acreditarán $ {aporte.ExcedentePorPagar:N2} directamente en la libreta {ahorro.NumeroCuenta}. No se utiliza caja ni medio de pago.",
            confirmText: "Depositar en libreta",
            confirmCommand: new AsyncRelayCommand(token => EjecutarPagoEnAhorroAsync(aporte, ahorro, token)),
            details:
            [
                ("Cuenta de aportes:", aporte.NumeroCuenta),
                ("Libreta de ahorro:", ahorro.NumeroCuenta),
                ("Monto:", $"$ {aporte.ExcedentePorPagar:N2}"),
            ]);
        return Task.CompletedTask;
    }

    private async Task CargarCuentasAhorroDelSocioAsync(Guid clienteId, CancellationToken ct)
    {
        CargandoCuentasAhorro = true;
        try
        {
            var resultado = await _mediador.Send(new ListarCuentasAhorro(clienteId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            CuentasAhorroParaDividendo.Clear();
            foreach (var cuenta in resultado.Valor.Where(c =>
                         c.EstaActiva
                         && !c.FechaVencimiento.HasValue
                         && !c.BloqueoDeCreditos))
                CuentasAhorroParaDividendo.Add(cuenta);

            CuentaAhorroDividendoSeleccionada = CuentasAhorroParaDividendo.FirstOrDefault();
            OnPropertyChanged(nameof(HayCuentasAhorroParaDividendo));
            OnPropertyChanged(nameof(MostrarSinCuentasAhorroParaDividendo));
        }
        finally
        {
            CargandoCuentasAhorro = false;
        }
    }

    private async Task EjecutarPagoEnAhorroAsync(
        FilaExcedenteDto aporte,
        CuentaAhorroDto ahorro,
        CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var resultado = await _mediador.Send(new PagarDividendoACuentaAhorro(
                aporte.CuentaId, ahorro.Id, _sesion.UsuarioId), ct);
            if (!resultado.EsExitoso)
            {
                _navigationStore.MostrarErrores(resultado.Errores);
                return;
            }

            _navigationStore.MostrarExito(
                $"Se depositaron $ {resultado.Valor:N2} en la libreta {ahorro.NumeroCuenta}.",
                "Ganancia acreditada");
            CuentaExcedenteSeleccionada = null;
            CuentaAhorroDividendoSeleccionada = null;
            CuentasAhorroParaDividendo.Clear();
            OnPropertyChanged(nameof(HayCuentasAhorroParaDividendo));
            OnPropertyChanged(nameof(MostrarSinCuentasAhorroParaDividendo));
            await CargarExcedentesAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Depositando la ganancia en la libreta...");
    }
}
