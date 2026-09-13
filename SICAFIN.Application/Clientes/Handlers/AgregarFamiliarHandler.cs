using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AgregarFamiliarHandler(
    IClienteRepositorio clientes,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AgregarFamiliar, Guid>
{
    public async Task<Resultado<Guid>> Handle(AgregarFamiliar comando, CancellationToken ct)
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
            var familiar = cliente.AgregarFamiliar(comando.Nombres, parentesco, comando.Apellidos,
                comando.Telefono, comando.FechaNacimiento, genero, comando.EsDependiente,
                comando.Ocupacion, comando.Observacion);
            familiar.EstablecerCreadoPor(comando.UsuarioId.Trim());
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
