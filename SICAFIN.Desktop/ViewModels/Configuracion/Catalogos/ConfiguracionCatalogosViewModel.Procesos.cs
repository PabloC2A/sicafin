using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Consultas;

namespace SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;

public sealed partial class ConfiguracionCatalogosViewModel
{
    [RelayCommand]
    private async Task CargarProcesosAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando tablero de procesos...";
            var r = await _mediador.Send(new TableroProcesos(), ct);
            if (!r.EsExitoso) { _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje))); return; }
            Procesos.Clear();
            var detalle = await _mediador.Send(new ListarProcesosProgramados(), ct);
            if (detalle.EsExitoso) { foreach (var p in detalle.Valor) Procesos.Add(p); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }
}
