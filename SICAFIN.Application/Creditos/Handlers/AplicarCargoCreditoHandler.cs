using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AplicarCargoCreditoHandler
    : IManejadorComando<AplicarCargoCredito, int>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly ICargoRepositorio _cargos;
    private readonly IUnitOfWork _unitOfWork;

    public AplicarCargoCreditoHandler(
        ICreditoRepositorio creditos, ICargoRepositorio cargos, IUnitOfWork unitOfWork)
    {
        _creditos = creditos;
        _cargos = cargos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<int>> Handle(AplicarCargoCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var cargo = await _cargos.ObtenerPorIdAsync(comando.CargoId, ct);
        if (cargo is null)
            return DomainError.NotFound("Cargo", comando.CargoId);

        try
        {
            credito.AplicarCargo(comando.CargoId, comando.Nombre,
                comando.Tipo, comando.Momento, comando.Monto, comando.CuotaNumero);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Cargos.Count - 1;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
