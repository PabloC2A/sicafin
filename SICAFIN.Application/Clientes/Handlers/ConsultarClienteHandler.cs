using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ConsultarClienteHandler(
    IClienteRepositorio clientes, IUsuarioActual usuario)
    : IManejadorConsulta<ConsultarCliente, Dtos.ClienteDto>
{
    public async Task<Resultado<Dtos.ClienteDto>> Handle(ConsultarCliente consulta, CancellationToken ct)
    {
        if (!usuario.Autenticado || !(usuario.Tiene(Permisos.ClientesConsultar) || usuario.Tiene(Permisos.ClientesEditar)))
            return DomainError.Forbidden("Su perfil no tiene permiso para consultar el expediente del socio.");

        var cliente = await clientes.ObtenerPorIdAsync(consulta.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", consulta.ClienteId);

        return ClienteMapper.ADto(cliente);
    }
}
