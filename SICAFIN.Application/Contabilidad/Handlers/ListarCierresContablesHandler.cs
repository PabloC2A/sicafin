using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad.Handlers;

internal sealed class ListarCierresContablesHandler(ICierreContableRepositorio cierres)
    : IManejadorConsulta<ListarCierresContables, IReadOnlyList<CierreContableDto>>
{
    public async Task<Resultado<IReadOnlyList<CierreContableDto>>> Handle(
        ListarCierresContables consulta, CancellationToken ct)
    {
        var lista = await cierres.ListarAsync(consulta.SucursalId, ct);
        IReadOnlyList<CierreContableDto> dtos = lista
            .OrderByDescending(c => c.FechaCierre)
            .Select(c => new CierreContableDto(c.Id, c.SucursalId, c.FechaCierre, c.CerradoPor, c.Comentario))
            .ToList()
            .AsReadOnly();
        return Resultado<IReadOnlyList<CierreContableDto>>.Exitoso(dtos);
    }
}
