using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels;

internal static class CargaAdministracion
{
    public static async Task<bool> CargarAsync<T>(ObservableCollection<T> destino,
        Func<CancellationToken, Task<Resultado<IReadOnlyList<T>>>> consulta,
        NavigationStore navegacion, Action<string> errorLocal, CancellationToken ct)
    {
        try
        {
            var r = await consulta(ct);
            ct.ThrowIfCancellationRequested();
            if (!r.EsExitoso)
            {
                errorLocal("No se pudo actualizar esta consulta. Intente actualizar de nuevo.");
                navegacion.MostrarErrores(r.Errores);
                return false;
            }
            destino.Clear();
            foreach (var x in r.Valor) destino.Add(x);
            return true;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            ct.ThrowIfCancellationRequested();
            errorLocal("No se pudo actualizar esta consulta. Intente actualizar de nuevo.");
            navegacion.MostrarErrorInesperado(ex);
            return false;
        }
    }
}
