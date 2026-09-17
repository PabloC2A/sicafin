using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Application.Catalogos.Comandos;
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

    [RelayCommand]
    private void EjecutarCierre()
    {
        _navigationStore?.ShowConfirmation(
            "Ejecutar cierre de hoy",
            "Corre mora diaria y, si es día de cierre, el interés mensual.",
            "Ejecutar",
            new AsyncRelayCommand(async ct => await EjecutarCierreAsync(ct)));
    }

    private async Task EjecutarCierreAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            MensajeCarga = "Ejecutando cierre diario...";
            var r = await _mediador.Send(new ProcesarCierreDiarioSistema(_sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            var resumen = r.Valor;
            var interes = resumen.InteresEjecutado
                ? $"Interés mensual: {resumen.CuentasConInteres} libretas."
                : "Interés mensual: no es día de cierre.";
            _navigationStore?.ShowSuccess(
                $"Mora calificada en {resumen.CalificadosMora} créditos. {interes}", "Cierre completado");
            await CargarProcesosAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { _navigationStore?.ShowError(ex.Message); }
        finally { Ocupado = false; }
    }
}
