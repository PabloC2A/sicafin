using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ConsultarClienteHandler
    : IManejadorConsulta<ConsultarCliente, Dtos.ClienteDto>
{
    private readonly IClienteRepositorio _clientes;

    public ConsultarClienteHandler(IClienteRepositorio clientes)
    {
        _clientes = clientes;
    }

    public async Task<Resultado<Dtos.ClienteDto>> Handle(ConsultarCliente consulta, CancellationToken ct)
    {
        var cliente = await _clientes.ObtenerPorIdAsync(consulta.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", consulta.ClienteId);

        return ClienteMapper.ADto(cliente);
    }
}
