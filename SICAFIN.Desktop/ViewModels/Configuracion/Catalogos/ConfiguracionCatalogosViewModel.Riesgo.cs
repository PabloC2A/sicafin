using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Consultas;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    [RelayCommand]
    private async Task CargarCanastasMoraAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {

            await CargaAdministracion.CargarAsync(CanastasMora, token => _mediador.Send(new ListarCanastasMora(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
            await CargaAdministracion.CargarAsync(RangosMora, token => _mediador.Send(new ListarRangosMora(), token), _navigationStore, mensaje => ErrorConsulta = mensaje, ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Cargando tramos de atraso...");
    }
}
