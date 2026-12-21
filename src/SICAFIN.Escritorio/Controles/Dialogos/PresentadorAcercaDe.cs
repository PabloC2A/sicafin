using System.Diagnostics;
using Avalonia.Controls;

namespace SICAFIN.Escritorio.Controles.Dialogos;

/// <summary>Presenta el diálogo compartido de información de SICAFIN.</summary>
internal static class PresentadorAcercaDe
{
    public static async Task MostrarAsync(Window propietario)
    {
        try
        {
            await new VentanaAcercaDe().ShowDialog(propietario).ConfigureAwait(true);
        }
        catch (InvalidOperationException error)
        {
            Trace.TraceError("No se pudo abrir «Acerca de SICAFIN»: {0}", error.GetType().Name);
        }
    }
}
