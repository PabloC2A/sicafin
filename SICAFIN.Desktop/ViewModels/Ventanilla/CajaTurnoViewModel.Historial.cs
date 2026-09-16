using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Caja.Consultas;

namespace SICAFIN.Desktop.ViewModels.Ventanilla;

/// <summary>
/// Historial de turnos cerrados: consulta con filtro por caja activa.
/// </summary>
public sealed partial class CajaTurnoViewModel
{
    [RelayCommand]
    private async Task CargarHistorialAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            MensajeCarga = "Cargando historial de turnos...";
            var r = await _mediador.Send(new ListarTurnos(
                CajaSeleccionadaId == Guid.Empty ? null : CajaSeleccionadaId, false), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            HistorialTurnos.Clear();
            foreach (var t in r.Valor.OrderByDescending(t => t.AperturaEn))
                HistorialTurnos.Add(t);
            if (HistorialTurnos.Count == 0)
                Aviso = "No hay turnos registrados para esta terminal.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
