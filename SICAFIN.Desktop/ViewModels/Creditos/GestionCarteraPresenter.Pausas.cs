using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class GestionCarteraPresenter
{
    [RelayCommand(CanExecute = nameof(PuedeRegistrarPausa))]
    private async Task RegistrarPausaAsync(CancellationToken ct)
    {
        if (!PuedeRegistrarPausa()) return;
        if (Credito is null)
        {
            Navigation.MostrarError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarPausa())
        {
            RegistrarPausaCommand.NotifyCanExecuteChanged();
            return;
        }

        var pausaDesde = PausaDesde;
        var pausaHasta = PausaHasta;
        if (pausaDesde is null || pausaHasta is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new RegistrarPausaMora(
                Credito.Id, pausaDesde.Value, pausaHasta.Value,
                MotivoPausa.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Atraso pausado. El proceso diario no sumará días en ese rango.");
            MotivoPausa = string.Empty;
            await CargarGestionVigenteAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Pausando el atraso...");
    }

}
