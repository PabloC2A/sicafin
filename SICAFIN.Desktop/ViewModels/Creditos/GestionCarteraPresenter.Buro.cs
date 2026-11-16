using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Creditos.Comandos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

public sealed partial class GestionCarteraPresenter
{
    [RelayCommand(CanExecute = nameof(PuedeRegistrarBuro))]
    private async Task RegistrarBuroAsync(CancellationToken ct)
    {
        if (!PuedeRegistrarBuro()) return;
        if (Credito is null)
        {
            Navigation.MostrarError("Consulte un crédito primero.");
            return;
        }

        if (!ValidarBuro())
        {
            RegistrarBuroCommand.NotifyCanExecuteChanged();
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new RegistrarVerificacionBuro(
                Credito.Id, BuroFuente.Trim(), BuroScore, BuroRespuesta, BuroScoreMinimo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                Navigation.MostrarErrores(r.Errores);
                return;
            }

            Navigation.MostrarExito("Verificación de buró registrada.");
            BuroRespuesta = null;
            await CargarGestionVigenteAsync(ct);
        }, Navigation.MostrarErrorInesperado, mensaje: "Registrando verificación de buró...");
    }

}
