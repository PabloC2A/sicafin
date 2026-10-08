using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Carga de colecciones desde consultas MediatR en un solo lugar.
/// Mismo esqueleto que se repetía en 25+ pantallas: enviar, mostrar
/// errores si falla, limpiar y llenar. Cambiar aquí aplica a todas.
/// </summary>
public static class CargaColecciones
{
    public static async Task<bool> CargarAsync<T>(
        ObservableCollection<T> destino,
        Func<CancellationToken, Task<Resultado<IReadOnlyList<T>>>> consulta,
        NavigationStore navegacion,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(destino);
        ArgumentNullException.ThrowIfNull(consulta);
        ArgumentNullException.ThrowIfNull(navegacion);

        Resultado<IReadOnlyList<T>> r = await consulta(ct);
        ct.ThrowIfCancellationRequested();
        if (!r.EsExitoso)
        {
            navegacion.MostrarErrores(r.Errores);
            return false;
        }

        destino.Clear();
        foreach (T x in r.Valor)
        {
            destino.Add(x);
        }

        return true;
    }
}
