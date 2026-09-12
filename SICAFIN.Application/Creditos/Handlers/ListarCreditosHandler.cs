using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ListarCreditosHandler(
    ICreditoRepositorio creditos)
    : IManejadorConsulta<ListarCreditos, IReadOnlyList<Dtos.CreditoDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CreditoDto>>> Handle(
        ListarCreditos consulta, CancellationToken ct)
    {
        var items = await creditos.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(CreditosMapper.ADto).ToList().AsReadOnly();
    }
}
