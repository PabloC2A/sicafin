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
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new TableroProcesos(), ct);
            if (!r.EsExitoso) { ErrorConsulta = "No se pudo actualizar el tablero de procesos."; _navigationStore.MostrarErrores(r.Errores); return; }
            var detalle = await _mediador.Send(new ListarProcesosProgramados(), ct);
            if (detalle.EsExitoso) { Procesos.Clear(); foreach (var p in detalle.Valor) Procesos.Add(p); }
            else { ErrorConsulta = "No se pudo actualizar la lista de procesos."; _navigationStore.MostrarErrores(detalle.Errores); }
        }, ex => { ErrorConsulta = "No se pudo actualizar el tablero de procesos."; _navigationStore.MostrarErrorInesperado(ex); }, mensaje: "Cargando tablero de procesos...");
    }

    [RelayCommand]
    private void EjecutarCierre()
    {
        _navigationStore.ShowConfirmation(
            "Ejecutar cierre de hoy",
            "Actualiza atrasos y cargos, clasifica la inactividad de las libretas y, si corresponde, procesa los intereses del mes.",
            "Ejecutar",
            new AsyncRelayCommand(async ct => await EjecutarCierreAsync(ct)));
    }

    private async Task EjecutarCierreAsync(CancellationToken ct)
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await _mediador.Send(new ProcesarCierreDiarioSistema(_sesion.UsuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            var resumen = r.Valor;
            var interes = resumen.InteresEjecutado
                ? $"Interés mensual: {resumen.CuentasConInteres} libretas."
                : "Interés mensual: no es día de cierre.";
            var actividad = $"Actividad de libretas: {resumen.CuentasInactivadas} inactivas, "
                + $"{resumen.CuentasDormidas} dormidas y {resumen.CuentasAbandonadas} abandonadas.";
            _navigationStore.MostrarExito(
                $"Mora calificada en {resumen.CalificadosMora} créditos. {actividad} {interes}", "Cierre completado");
            await CargarProcesosAsync(ct);
        }, _navigationStore.MostrarErrorInesperado, mensaje: "Ejecutando cierre diario...");
    }
}
