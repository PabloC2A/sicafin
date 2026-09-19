using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class TableroProcesosHandler(
    IProcesoProgramadoRepositorio procesos, IEjecucionProcesoRepositorio ejecuciones)
    : IManejadorConsulta<TableroProcesos, IReadOnlyList<FilaTableroProcesoDto>>
{
    public async Task<Resultado<IReadOnlyList<FilaTableroProcesoDto>>> Handle(
        TableroProcesos q, CancellationToken ct)
    {
        var lista = await procesos.ListarAsync(false, ct);
        var filas = new List<FilaTableroProcesoDto>(lista.Count);
        foreach (var p in lista)
        {
            ct.ThrowIfCancellationRequested();
            var ultimasEjecuciones = await ejecuciones.ListarPorProcesoAsync(p.Id, 1, ct);
            var ultima = ultimasEjecuciones.Count > 0 ? ultimasEjecuciones[0] : null;
            filas.Add(new FilaTableroProcesoDto(p.Id, p.Nombre, p.Activo,
                p.UltimaEjecucion, ultima?.Estado.ToString(), ultima?.Error));
        }
        return Resultado<IReadOnlyList<FilaTableroProcesoDto>>.Exitoso(filas.AsReadOnly());
    }
}
