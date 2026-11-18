using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AplicarCargoCreditoHandler(
    ICreditoRepositorio creditos,
    ICargoRepositorio cargos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<AplicarCargoCredito, int>
{
    public async Task<Resultado<int>> Handle(AplicarCargoCredito comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var cargo = await cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);
        if (!cargo.Activo)
            return DomainError.BusinessRule("El cargo del catálogo está inactivo.");
        if (cargo.AplicaA != AplicaCargoA.Credito)
            return DomainError.BusinessRule("El cargo seleccionado no aplica para créditos.");

        try
        {
            credito.AplicarCargo(comando.CargoId, comando.Nombre,
                comando.Tipo, comando.Momento, comando.Monto, comando.CuotaNumero);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);
            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Cargos.Count - 1;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
