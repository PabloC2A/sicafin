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
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando canastas y rangos de mora...";
            var rC = await _mediador.Send(new ListarCanastasMora(), ct);
            if (rC.EsExitoso) { CanastasMora.Clear(); foreach (var c in rC.Valor) CanastasMora.Add(c); }
            else { _navigationStore?.ShowError(string.Join(" ", rC.Errores.Select(e => e.Mensaje))); }
            var rR = await _mediador.Send(new ListarRangosMora(), ct);
            if (rR.EsExitoso) { RangosMora.Clear(); foreach (var r in rR.Valor) RangosMora.Add(r); }
            else { _navigationStore?.ShowError(string.Join(" ", rR.Errores.Select(e => e.Mensaje))); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }
}
