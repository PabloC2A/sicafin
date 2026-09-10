using SICAFIN.Application.Common;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros.Handlers;

internal sealed class ListarCuentasAhorroHandler
    : IManejadorConsulta<ListarCuentasAhorro, IReadOnlyList<Dtos.CuentaAhorroDto>>
{
    private readonly ICuentaAhorroRepositorio _cuentas;

    public ListarCuentasAhorroHandler(ICuentaAhorroRepositorio cuentas)
    {
        _cuentas = cuentas;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CuentaAhorroDto>>> Handle(
        ListarCuentasAhorro consulta, CancellationToken ct)
    {
        var items = await _cuentas.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(AhorrosMapper.ADto).ToList().AsReadOnly();
    }
}
