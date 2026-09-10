using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AgregarGarantiaHandler
    : IManejadorComando<AgregarGarantia, Guid>
{
    private readonly ICreditoRepositorio _creditos;
    private readonly IUnitOfWork _unitOfWork;

    public AgregarGarantiaHandler(ICreditoRepositorio creditos, IUnitOfWork unitOfWork)
    {
        _creditos = creditos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(AgregarGarantia comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var credito = await _creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            credito.AgregarGarantia(comando.Descripcion, comando.ValorDeclarado);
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
