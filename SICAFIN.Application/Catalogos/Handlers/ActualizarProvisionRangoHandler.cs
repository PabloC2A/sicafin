using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarProvisionRangoHandler(
    IRangoMoraRepositorio rangos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<ActualizarProvisionRango, Guid>
{
    public async Task<Resultado<Guid>> Handle(ActualizarProvisionRango comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var rango = await rangos.ObtenerPorIdAsync(comando.RangoId, ct);
        if (rango is null)
            return DomainError.NotFound("Rango de mora", comando.RangoId);

        try
        {
            rango.ActualizarProvision(comando.ProvisionPorcentaje);
            rango.EstablecerModificadoPor(comando.UsuarioId.Trim());
            rangos.Actualizar(rango);
            await unitOfWork.GuardarCambiosAsync(ct);
            return rango.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
