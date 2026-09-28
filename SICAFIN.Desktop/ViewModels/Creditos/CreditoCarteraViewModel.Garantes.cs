using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Ejecución de garantes solidarios sobre el saldo del crédito.
/// </summary>
public sealed partial class CreditoCarteraViewModel
{
    [ObservableProperty]
    private decimal? _montoEjecucionGarante;

    [ObservableProperty]
    private int _indiceGarante;

    partial void OnMontoEjecucionGaranteChanged(decimal? value)
    {
        RevalidarSiTieneError(nameof(MontoEjecucionGarante), ValidarMontoEjecucion);
        EjecutarGaranteCommand.NotifyCanExecuteChanged();
    }

    partial void OnIndiceGaranteChanged(int value)
    {
        RevalidarSiTieneError(nameof(IndiceGarante), ValidarIndiceGarante);
        EjecutarGaranteCommand.NotifyCanExecuteChanged();
    }

    private bool PuedeEjecutarGarante() =>
        ObtenerError(nameof(MontoEjecucionGarante)) is null
        && ObtenerError(nameof(IndiceGarante)) is null;

    private bool ValidarMontoEjecucion()
    {
        bool valido = MontoEjecucionGarante is > 0;
        AsignarError(nameof(MontoEjecucionGarante), valido ? null : "El monto a ejecutar debe ser mayor a $ 0.00.");
        return valido;
    }

    private bool ValidarIndiceGarante()
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            AsignarError(nameof(IndiceGarante), null);
            return true;
        }

        bool valido = IndiceGarante >= 0 && IndiceGarante < Credito.Garantes.Count;
        AsignarError(nameof(IndiceGarante), valido ? null : "Seleccione un garante válido de la lista.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeEjecutarGarante))]
    private async Task EjecutarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            _navigationStore.ShowError("El crédito no posee garantes solidarios para ejecutar.");
            return;
        }

        bool valido = ValidarMontoEjecucion();
        valido &= ValidarIndiceGarante();
        if (!valido)
        {
            EjecutarGaranteCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.EsEfectivo) ?? MediosPago.FirstOrDefault();
        if (medio is null)
        {
            _navigationStore.ShowError("No hay medios de pago disponibles.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore.ShowError("La ejecución en efectivo exige turno de caja abierto.");
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;
            var monto = MontoEjecucionGarante;
            if (monto is null)
            {
                return;
            }

            decimal montoValor = monto.Value;
            var r = await _mediador.Send(new EjecutarGarante(
                Credito.Id, IndiceGarante, montoValor, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.ShowSuccess($"Garante ejecutado por $ {montoValor:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = null;
            var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), ct);
            if (recarga.EsExitoso)
            {
                Credito = recarga.Valor;
            }
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Ejecutando cobro al garante solidario...");
    }
}
