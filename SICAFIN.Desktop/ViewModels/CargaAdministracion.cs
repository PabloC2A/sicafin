using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Domain.Common;
using SICAFIN.Desktop.Presentation.Pagination;

namespace SICAFIN.Desktop.ViewModels;

internal static class CargaAdministracion
{
    public static async Task<bool> CargarAsync<T>(ObservableCollection<T> destino,
        Func<CancellationToken, Task<Resultado<IReadOnlyList<T>>>> consulta,
        NavigationStore navegacion, Action<string> errorLocal, CancellationToken ct, Func<bool>? sigueVigente = null, IPaginable? paginador = null)
    {
        try
        {
            var r = await consulta(ct);
            ct.ThrowIfCancellationRequested();
            if (sigueVigente?.Invoke() == false) return false;
            if (!r.EsExitoso)
            {
                errorLocal("No se pudo actualizar esta consulta. Intente actualizar de nuevo.");
                navegacion.MostrarErrores(r.Errores);
                return false;
            }
            var pagina = paginador?.CurrentPage;
            destino.Clear();
            foreach (var x in r.Valor) destino.Add(x);
            if (pagina.HasValue && paginador is not null)
                paginador.GoToPageCommand.Execute(Math.Min(pagina.Value, paginador.TotalPages));
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            ct.ThrowIfCancellationRequested();
            if (sigueVigente?.Invoke() == false) return false;
            errorLocal("No se pudo actualizar esta consulta. Intente actualizar de nuevo.");
            navegacion.MostrarErrorInesperado(ex);
            return false;
        }
    }
}
