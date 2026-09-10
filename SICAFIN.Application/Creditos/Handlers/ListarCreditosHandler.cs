using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ListarCreditosHandler
    : IManejadorConsulta<ListarCreditos, IReadOnlyList<Dtos.CreditoDto>>
{
    private readonly ICreditoRepositorio _creditos;

    public ListarCreditosHandler(ICreditoRepositorio creditos)
    {
        _creditos = creditos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CreditoDto>>> Handle(
        ListarCreditos consulta, CancellationToken ct)
    {
        var items = await _creditos.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(CreditosMapper.ADto).ToList().AsReadOnly();
    }
}
