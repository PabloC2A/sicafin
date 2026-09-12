using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class ListarCuentasAhorroHandler(ICuentaAhorroRepositorio cuentas)
    : IManejadorConsulta<ListarCuentasAhorro, IReadOnlyList<Dtos.CuentaAhorroDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CuentaAhorroDto>>> Handle(
        ListarCuentasAhorro consulta, CancellationToken ct)
    {
        var items = await cuentas.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(AhorrosMapper.ADto).ToList().AsReadOnly();
    }
}
