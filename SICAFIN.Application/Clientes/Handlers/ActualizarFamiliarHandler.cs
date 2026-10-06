using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class ActualizarFamiliarHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarFamiliar, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarFamiliar comando, CancellationToken ct)
    {
        var parentesco = Enum.Parse<Parentesco>(comando.Parentesco, true);
        Genero? genero = !string.IsNullOrWhiteSpace(comando.Genero)
            ? Enum.Parse<Genero>(comando.Genero, true)
            : null;

        var cliente = await clientes.ObtenerPorIdAsync(comando.ClienteId, ct);
        if (cliente is null)
            return DomainError.NotFound("Cliente", comando.ClienteId);

        try
        {
            var familiar = cliente.ActualizarFamiliar(comando.FamiliarId, comando.Nombres, parentesco, comando.Apellidos,
                comando.Telefono, comando.FechaNacimiento, genero, comando.EsDependiente,
                comando.Ocupacion);
            familiar.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cliente.EstablecerModificadoPor(comando.UsuarioId.Trim());
            clientes.Actualizar(cliente);
            await unitOfWork.GuardarCambiosAsync(ct);
            return familiar.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
