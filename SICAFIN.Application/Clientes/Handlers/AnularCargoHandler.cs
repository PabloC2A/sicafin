using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Clientes.Handlers;

internal sealed class AnularCargoHandler(
    ICargoClienteRepositorio cargos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AnularCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(AnularCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoClienteId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo del cliente", comando.CargoClienteId);

        try
        {
            cargo.Anular(comando.Motivo);
            cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
            cargos.Actualizar(cargo);
            await unitOfWork.GuardarCambiosAsync(ct);
            return cargo.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
