using SICAFIN.Application.Common;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ListarCuentasAporteHandler(ICuentaAporteRepositorio cuentas)
    : IManejadorConsulta<ListarCuentasAporte, IReadOnlyList<Dtos.CuentaAporteDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CuentaAporteDto>>> Handle(
        ListarCuentasAporte consulta, CancellationToken ct)
    {
        var items = await cuentas.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(AportesMapper.ADto).ToList().AsReadOnly();
    }
}
