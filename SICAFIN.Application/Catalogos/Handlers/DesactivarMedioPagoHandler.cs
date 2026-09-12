using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DesactivarMedioPagoHandler(IMedioPagoRepositorio medios, IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarMedioPago, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarMedioPago comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var medio = await medios.ObtenerPorIdAsync(comando.MedioPagoId, ct);
        if (medio is null)
            return DomainError.NotFound("Medio de pago", comando.MedioPagoId);

        medio.Desactivar();
        medio.EstablecerModificadoPor(comando.UsuarioId.Trim());
        medios.Actualizar(medio);
        await unitOfWork.GuardarCambiosAsync(ct);
        return medio.Id;
    }
}
