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

    [RelayCommand]
    private async Task EjecutarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            _navigationStore.ShowError("El crédito no posee garantes solidarios para ejecutar.");
            return;
        }

        if (MontoEjecucionGarante is null or <= 0)
        {
            _navigationStore.ShowError("El monto a ejecutar debe ser mayor a $ 0.00.");
            return;
        }

        if (IndiceGarante < 0 || IndiceGarante >= Credito.Garantes.Count)
        {
            _navigationStore.ShowError("Seleccione un garante válido de la lista.");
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

        try
        {
            Ocupado = true;
            BusyMessage = "Ejecutando cobro al garante solidario...";
            var usuarioId = UsuarioActual();
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;
            var monto = MontoEjecucionGarante.Value;

            var r = await _mediador.Send(new EjecutarGarante(
                Credito.Id, IndiceGarante, monto, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess($"Garante ejecutado por $ {monto:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = null;
            var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), ct);
            if (recarga.EsExitoso)
            {
                Credito = recarga.Valor;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }
}
