using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class RechazarClienteHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<RechazarCliente, Guid>
{
    public async Task<Resultado<Guid>> Handle(RechazarCliente comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario que rechaza es obligatorio.");

        if (string.IsNullOrWhiteSpace(comando.Motivo))
            return DomainError.Invalid("El motivo del rechazo es obligatorio.");

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        try
        {
            cliente.Rechazar(comando.UsuarioId.Trim(), comando.Motivo.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cliente.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
