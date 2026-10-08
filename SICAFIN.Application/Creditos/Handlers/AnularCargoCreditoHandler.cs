using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class AnularCargoCreditoHandler(
    ICreditoRepositorio creditos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<AnularCargoCredito, Guid>
{
    public async Task<Resultado<Guid>> Handle(AnularCargoCredito comando, CancellationToken ct)
    {
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        try
        {
            credito.AnularCargo(comando.Indice, comando.Motivo ?? string.Empty, fecha.Hoy);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);
            await unitOfWork.GuardarCambiosAsync(ct);
            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
