using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ListarCargosClienteHandler(
    ICargoClienteRepositorio cargos)
    : IManejadorConsulta<ListarCargosCliente, IReadOnlyList<Dtos.CargoClienteDto>>
{
    public async Task<Resultado<IReadOnlyList<Dtos.CargoClienteDto>>> Handle(
        ListarCargosCliente consulta, CancellationToken ct)
    {
        var items = await cargos.ListarPorClienteAsync(consulta.ClienteId, ct);
        return items.Select(ClienteMapper.ADto).ToList().AsReadOnly();
    }
}
