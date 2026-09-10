using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class TableroProcesosHandler
    : IManejadorConsulta<TableroProcesos, IReadOnlyList<FilaTableroProcesoDto>>
{
    private readonly IProcesoProgramadoRepositorio _procesos;
    private readonly IEjecucionProcesoRepositorio _ejecuciones;

    public TableroProcesosHandler(
        IProcesoProgramadoRepositorio procesos, IEjecucionProcesoRepositorio ejecuciones)
    {
        _procesos = procesos;
        _ejecuciones = ejecuciones;
    }

    public async Task<Resultado<IReadOnlyList<FilaTableroProcesoDto>>> Handle(
        TableroProcesos q, CancellationToken ct)
    {
        var procesos = await _procesos.ListarAsync(false, ct);
        var filas = new List<FilaTableroProcesoDto>(procesos.Count);
        foreach (var p in procesos)
        {
            ct.ThrowIfCancellationRequested();
            var ultima = (await _ejecuciones.ListarPorProcesoAsync(p.Id, 1, ct)).FirstOrDefault();
            filas.Add(new FilaTableroProcesoDto(p.Id, p.Nombre, p.Activo,
                p.UltimaEjecucion, ultima?.Estado.ToString(), ultima?.Error));
        }
        return Resultado<IReadOnlyList<FilaTableroProcesoDto>>.Exitoso(filas.AsReadOnly());
    }
}
