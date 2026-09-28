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

        foreach (var _ in items)
        {
            return true;
        }

        return false;
    }
}
