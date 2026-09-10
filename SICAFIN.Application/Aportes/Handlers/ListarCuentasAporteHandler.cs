using SICAFIN.Application.Common;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Aportes.Handlers;

internal sealed class ListarCuentasAporteHandler
    : IManejadorConsulta<ListarCuentasAporte, IReadOnlyList<Dtos.CuentaAporteDto>>
{
    private readonly ICuentaAporteRepositorio _cuentas;

    public ListarCuentasAporteHandler(ICuentaAporteRepositorio cuentas)
    {
        _cuentas = cuentas;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CuentaAporteDto>>> Handle(
        ListarCuentasAporte consulta, CancellationToken ct)
    {
        var items = await _cuentas.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(AportesMapper.ADto).ToList().AsReadOnly();
    }
}
