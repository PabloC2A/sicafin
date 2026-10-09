using System;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class GestionCarteraPresenter
{
    [RelayCommand(CanExecute = nameof(PuedeReasignarOficial))]
    private async Task ReasignarOficialAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            Navigation.MostrarError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarReasignacionOficial())
        {
            ReasignarOficialCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await Mediador.Send(new ReasignarOficial(
                Credito.Id, NuevoOficialId, MotivoReasignacion.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Oficial del crédito reasignado.");
            MotivoReasignacion = string.Empty;
            await CargarGestionAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Reasignando oficial...");
    }

    [RelayCommand(CanExecute = nameof(PuedeReasignarCartera))]
    private async Task ReasignarCarteraAsync(CancellationToken ct)
    {
        if (!ValidarTraspaso())
        {
            ReasignarCarteraCommand.NotifyCanExecuteChanged();
            return;
        }

        var origen = CarteraOrigenId;
        var destino = CarteraDestinoId;
        if (origen is null || destino is null)
        {
            return;
        }

        Guid origenValor = origen.Value;
        Guid destinoValor = destino.Value;
        var motivo = MotivoReasignacionCartera.Trim();
        Navigation.ShowConfirmation(
            title: "Traspasar cartera",
            message: "¿Confirma mover todos los créditos activos del oficial origen al destino?",
            confirmText: "Traspasar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReasignacionCarteraAsync(origenValor, destinoValor, motivo, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarReasignacionCarteraAsync(Guid origen, Guid destino, string motivo, CancellationToken ct)
    {
        Navigation.CloseModal();

        await EjecutarOperacionAsync(async () =>
        {
            var r = await Mediador.Send(new ReasignarCartera(origen, destino, motivo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito($"Cartera traspasada: {r.Valor} crédito(s) movidos.");
            MotivoReasignacionCartera = string.Empty;
            await Contexto.RecargarCarteraAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Traspasando cartera...");
    }

}
