using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarCargoHandler(
    ICargoRepositorio cargos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        try
        {
            cargo.Actualizar(comando.Monto, comando.Descripcion);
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
