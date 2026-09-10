using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class RechazarCreditoHandler
    : IManejadorComando<RechazarCredito, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IUnitOfWork _unitOfWork;

    public RechazarCreditoHandler(ICreditoRepositorio creditos, IUnitOfWork unitOfWork)
    {
        _creditos = creditos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(RechazarCredito comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            credito.Rechazar(comando.Motivo, comando.UsuarioId.Trim());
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
