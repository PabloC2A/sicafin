using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DesactivarCargoHandler(
    ICargoRepositorio cargos,
    IProductoAhorroRepositorio productos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarCargo, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarCargo comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        // Fineract (ChargeCannotBeUpdatedException): un cargo asociado a productos no se desactiva, porque las
        // cuentas nuevas lo tomarían de un producto que ya no debería cobrarlo.
        if (await productos.ExisteConCargoAsync(cargo.Id, ct))
            return DomainError.BusinessRule(
                $"El cargo '{cargo.Nombre}' está asociado a productos de ahorro; quítelo de ellos antes de desactivarlo.");

        cargo.Desactivar();
        cargo.EstablecerModificadoPor(comando.UsuarioId.Trim());
        cargos.Actualizar(cargo);
        await unitOfWork.GuardarCambiosAsync(ct);
        return cargo.Id;
    }
}
