using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos;

/// <summary>
/// Bitácora de procesos nocturnos (Template Method): abre la ejecución,
/// deja que el caso la trabaje y la cierra con Ok o Fallo. Si el proceso
/// no está sembrado, no frena el lote (devuelve null).
/// </summary>
internal static class BitacoraProceso
{
    public sealed record Apertura(ProcesoProgramado Proceso, EjecucionProceso Ejecucion);

    public static async Task<Apertura?> IniciarAsync(
        IProcesoProgramadoRepositorio procesos,
        IEjecucionProcesoRepositorio ejecuciones,
        string nombreProceso,
        string usuarioId,
        string? parametros,
        CancellationToken ct)
    {
        var proceso = await procesos.ObtenerPorNombreAsync(nombreProceso, ct);
        if (proceso is null || !proceso.Activo)
            return null;

        var ejecucion = EjecucionProceso.Iniciar(proceso.Id, parametros);
        ejecucion.EstablecerCreadoPor(usuarioId);
        await ejecuciones.AgregarAsync(ejecucion, ct);
        return new Apertura(proceso, ejecucion);
    }

    public static void CerrarOk(Apertura apertura, string usuarioId)
    {
        apertura.Ejecucion.Finalizar(true);
        apertura.Ejecucion.EstablecerModificadoPor(usuarioId);
        apertura.Proceso.RegistrarCorrida(DateTime.UtcNow);
        apertura.Proceso.EstablecerModificadoPor(usuarioId);
    }

    public static void CerrarFallo(Apertura apertura, string usuarioId, string error)
    {
        apertura.Ejecucion.Finalizar(false, error);
        apertura.Ejecucion.EstablecerModificadoPor(usuarioId);
        apertura.Proceso.EstablecerModificadoPor(usuarioId);
    }
}
