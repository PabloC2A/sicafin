using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Inicio;

namespace SICAFIN.Desktop.ViewModels.Inicio;

public sealed partial class InicioViewModel
{
    private async Task CargarAsync(CancellationToken ct)
    {
        var revision = ++_revisionConsulta;
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        ct = ligada.Token;
        if (DesdeInvalida || HastaInvalida)
        {
            ErrorConsulta = "Corrija las fechas antes de actualizar.";
            return;
        }
        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            await CargarResumenFinancieroAsync(revision, ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            var turnos = await EnviarAsync(new ObtenerTurnoDelOperador(), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (turnos.EsExitoso) TurnoActivo = turnos.Valor;
            else ErrorConsulta = "No se pudo actualizar el turno de caja. Los datos mostrados pueden corresponder a la consulta anterior.";
            await CargarProyeccionCajaAsync(turnos.EsExitoso ? turnos.Valor : null, revision, turnos.EsExitoso, ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;

            var mora = await EnviarAsync(new ListarCarteraVencida(), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (mora.EsExitoso) _filasMora = mora.Valor;
            else ErrorConsulta = "No se pudo actualizar la mora. Los datos mostrados pueden corresponder a la consulta anterior.";
            CreditosEnMora = _filasMora.Count;

            // El backend limita cada página a 100. Publicar solo cuando el padrón
            // completo esté disponible evita mostrar totales parciales como definitivos.
            var socios = await EnviarAsync(new ListarClientes(TamanoPagina: 100), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (socios.EsExitoso)
            {
                var acumulados = new List<ClienteDto>(socios.Valor.Items);
                var completo = true;
                for (var pagina = 2; pagina <= socios.Valor.TotalPaginas; pagina++)
                {
                    var siguiente = await EnviarAsync(new ListarClientes(Pagina: pagina, TamanoPagina: 100), ct);
                    if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
                    if (!siguiente.EsExitoso)
                    {
                        completo = false;
                        break;
                    }
                    acumulados.AddRange(siguiente.Valor.Items);
                }
                if (completo) _todosSocios = acumulados;
                else ErrorConsulta = "No se pudo actualizar el padrón completo de socios. Intente actualizar de nuevo.";
            }
            else ErrorConsulta = "No se pudo actualizar el padrón de socios. Intente actualizar de nuevo.";

            (SegmentosSocios, TotalSociosTablero, BarrasMora, MaxMora, TotalMoraTablero) =
                TableroInicioCalculado.CalcularComposicion(_todosSocios, _filasMora);
            var movimientos = await EnviarAsync(new ListarMovimientosCaja(_hoy.AddDays(-364), _hoy), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (movimientos.EsExitoso) _movimientosCaja = movimientos.Valor;
            else ErrorConsulta = "No se pudo actualizar el flujo de caja. Intente actualizar de nuevo.";
            TieneFlujo = movimientos.EsExitoso;
            AplicarPeriodo();
        }, ex => { if (revision != _revisionConsulta || ct.IsCancellationRequested) return; ErrorConsulta = "No se pudo actualizar todo el tablero. Intente de nuevo; los datos anteriores pueden seguir visibles."; _navigationStore.MostrarErrorInesperado(ex); }, sigueVigente: () => revision == _revisionConsulta && !ct.IsCancellationRequested);
    }

    private async Task CargarResumenFinancieroAsync(int revision, CancellationToken ct)
    {
        try
        {
            var resumen = await EnviarAsync(new ObtenerResumenInicio(), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (resumen is { EsExitoso: true }) Complementarios.Publicar(resumen.Valor);
            else Complementarios.NoDisponible(resumen?.Errores.Any(e => e.Codigo == "FORBIDDEN") == true
                ? "Se requiere permiso para ver reportes financieros."
                : "No se pudo actualizar el resumen financiero. Intente actualizar de nuevo.");
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested && revision == _revisionConsulta)
                Complementarios.NoDisponible("No se pudo actualizar el resumen financiero. Intente actualizar de nuevo.");
        }
    }

    private async Task CargarProyeccionCajaAsync(TurnoCajaDto? actual, int revision, bool turnoDisponible, CancellationToken ct)
    {
        if (actual is null || !actual.EstaAbierto)
        {
            Complementarios.ProyeccionNoDisponible(turnoDisponible
                ? "Abra un turno y actualice Inicio. La estimación usa únicamente el historial de esa caja."
                : "No se pudo consultar el saldo actual de caja. Intente actualizar de nuevo.");
            return;
        }
        try
        {
            var historial = await EnviarAsync(new ListarTurnos(actual.CajaId), ct);
            if (ct.IsCancellationRequested || revision != _revisionConsulta) return;
            if (historial is { EsExitoso: true })
                Complementarios.PublicarProyeccion(ProyeccionCajaCalculada.Calcular(actual, historial.Valor, _hoy), actual.SaldoSistema);
            else Complementarios.ProyeccionNoDisponible("No se pudo consultar el historial de esta caja. Intente actualizar de nuevo.", actual.SaldoSistema);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            if (!ct.IsCancellationRequested && revision == _revisionConsulta)
                Complementarios.ProyeccionNoDisponible("No se pudo actualizar la proyección de caja. Intente actualizar de nuevo.", actual.SaldoSistema);
        }
    }



}
