using MediatR;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Navigation.Services;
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
public sealed partial class GarantesCarteraPresenter : AccionCarteraPresenter
{
    public GarantesCarteraPresenter(IMediator mediador, SesionActual sesion,
        NavigationStore navigationStore, IContextoAccionesCartera contexto)
        : base(mediador, sesion, navigationStore, contexto)
    {
    }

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
        return ValidarMontoPositivo(MontoEjecucionGarante, nameof(MontoEjecucionGarante), "monto a ejecutar");
    }

    private bool ValidarIndiceGarante()
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            AsignarError(nameof(IndiceGarante), null);
            return true;
        }

        bool valido = IndiceGarante >= 0 && IndiceGarante < Credito.Garantes.Count;
        AsignarError(nameof(IndiceGarante), valido ? null : "Elija la persona que respalda.");
        return valido;
    }

    [RelayCommand(CanExecute = nameof(PuedeEjecutarGarante))]
    private async Task EjecutarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            Navigation.MostrarError("El crédito no posee garantes solidarios para ejecutar.");
            return;
        }

        bool valido = ValidarMontoEjecucion();
        valido &= ValidarIndiceGarante();
        if (!valido)
        {
            EjecutarGaranteCommand.NotifyCanExecuteChanged();
            return;
        }

        var medio = Contexto.MediosPago.FirstOrDefault(m => m.EsEfectivo)
            ?? (Contexto.MediosPago.Count > 0 ? Contexto.MediosPago[0] : null);
        if (medio is null)
        {
            Navigation.MostrarError("No hay formas de pago disponibles.");
            return;
        }

        if (medio.EsEfectivo && Contexto.TurnoActivo is null)
        {
            Navigation.MostrarError("El cobro en efectivo necesita un turno de caja abierto.");
            return;
        }

        var monto = MontoEjecucionGarante;
        if (monto is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        var numero = Credito.NumeroCredito;
        var indice = IndiceGarante;
        var montoValor = monto.Value;
        Navigation.ShowConfirmation(
            title: "Confirmar cobro al respaldo",
            message: $"¿Confirma cobrar $ {montoValor:N2} al respaldo solidario y aplicarlo a la deuda del crédito {numero}?",
            confirmText: "Confirmar cobro",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarCobroGaranteAsync(creditoId, indice, montoValor, medio.Id, medio.EsEfectivo, token)),
            isDanger: true,
            details: [("Crédito:", numero), ("Monto:", $"$ {montoValor:N2}"), ("Respaldo:", $"N.º {indice + 1}")]);
        await Task.CompletedTask;
    }

    private async Task EjecutarCobroGaranteAsync(Guid creditoId, int indice, decimal monto, Guid medioId, bool esEfectivo, CancellationToken ct)
    {
        Navigation.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var turnoId = TurnoCaja.TurnoIdParaEfectivo(Contexto.TurnoActivo, esEfectivo);
            var r = await Mediador.Send(new EjecutarGarante(
                creditoId, indice, monto, medioId, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito($"Respaldo cobrado por $ {monto:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = null;
            var recarga = await Mediador.Send(new ObtenerCredito(creditoId), ct);
            if (recarga.EsExitoso)
            {
                Contexto.ActualizarCredito(recarga.Valor);
            }
        }, Navigation.MostrarErrorInesperado, mensaje: "Ejecutando cobro al garante solidario...");
    }
}
