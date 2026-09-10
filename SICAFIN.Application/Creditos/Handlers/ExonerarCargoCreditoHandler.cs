using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class ExonerarCargoCreditoHandler
    : IManejadorComando<ExonerarCargoCredito, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IUnitOfWork _unitOfWork;

    public ExonerarCargoCreditoHandler(ICreditoRepositorio creditos, IUnitOfWork unitOfWork)
    {
        _creditos = creditos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ExonerarCargoCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            credito.ExonerarCargo(comando.Indice);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _creditos.Actualizar(credito);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
