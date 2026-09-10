using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class ActualizarProvisionRangoHandler
    : IManejadorComando<ActualizarProvisionRango, Guid>
{
    private readonly IRangoMoraRepositorio _rangos;
    private readonly IUnitOfWork _unitOfWork;

    public ActualizarProvisionRangoHandler(IRangoMoraRepositorio rangos, IUnitOfWork unitOfWork)
    {
        _rangos = rangos;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(ActualizarProvisionRango comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var rango = await _rangos.ObtenerPorIdAsync(comando.RangoId, ct);
        if (rango is null)
            return DomainError.NotFound("Rango de mora", comando.RangoId);

        try
        {
            rango.ActualizarProvision(comando.ProvisionPorcentaje);
            rango.EstablecerModificadoPor(comando.UsuarioId.Trim());
            _rangos.Actualizar(rango);
            await _unitOfWork.GuardarCambiosAsync(ct);
            return rango.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.Invalid(ex.Message);
        }
    }
}
