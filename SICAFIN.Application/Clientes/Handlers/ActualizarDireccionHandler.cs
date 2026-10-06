using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ActualizarDireccionHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarDireccion, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarDireccion comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoDireccion>(comando.Tipo, true);

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        try
        {
            var direccion = cliente.ActualizarDireccion(comando.DireccionId, tipo, comando.Ciudad, comando.Provincia,
                comando.Calle, comando.Recinto, comando.Pais, comando.CodigoPostal, comando.Observacion);
            direccion.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);
            return direccion.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
