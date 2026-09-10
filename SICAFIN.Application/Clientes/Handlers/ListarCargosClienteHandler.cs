using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ListarCargosClienteHandler
    : IManejadorConsulta<ListarCargosCliente, IReadOnlyList<Dtos.CargoClienteDto>>
{
    private readonly ICargoClienteRepositorio _cargos;

    public ListarCargosClienteHandler(ICargoClienteRepositorio cargos)
    {
        _cargos = cargos;
    }

    public async Task<Resultado<IReadOnlyList<Dtos.CargoClienteDto>>> Handle(
        ListarCargosCliente consulta, CancellationToken ct)
    {
        var items = await _cargos.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(ClienteMapper.ADto).ToList().AsReadOnly();
    }
}
