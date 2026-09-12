using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ConsultarClienteHandler(
    IClienteRepositorio clientes)
    : IManejadorConsulta<ConsultarCliente, Dtos.ClienteDto>
{
    public async Task<Resultado<Dtos.ClienteDto>> Handle(ConsultarCliente consulta, CancellationToken ct)
    {
        var cliente = await clientes.ObtenerPorIdAsync(consulta.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", consulta.ClienteId);

        return ClienteMapper.ADto(cliente);
    }
}
