using System.Collections;

namespace SICAFIN.Desktop.Controls;

/// <summary>Utilidades de colecciones no genéricas para los controles (estados vacíos).</summary>
internal static class Colecciones
{
    public static bool TieneElementos(IEnumerable? items)
    {
        if (items is null)
        {
            return false;
        }

        if (items is ICollection coleccion)
        {
            return coleccion.Count > 0;
        }

        var enumerador = items.GetEnumerator();
        try
        {
            return enumerador.MoveNext();
        }
        finally
        {
            (enumerador as IDisposable)?.Dispose();
        }
    }
}
