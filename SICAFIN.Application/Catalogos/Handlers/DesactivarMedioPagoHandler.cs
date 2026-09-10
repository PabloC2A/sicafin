using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Application.Catalogos.Handlers;

internal sealed class DesactivarMedioPagoHandler
    : IManejadorComando<DesactivarMedioPago, Guid>
{
    private readonly IMedioPagoRepositorio _medios;
    private readonly IUnitOfWork _unitOfWork;

    public DesactivarMedioPagoHandler(IMedioPagoRepositorio medios, IUnitOfWork unitOfWork)
    {
        _medios = medios;
        _unitOfWork = unitOfWork;
    }

    public async Task<Resultado<Guid>> Handle(DesactivarMedioPago comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var medio = await _medios.ObtenerPorIdAsync(comando.MedioPagoId, ct);
        if (medio is null)
            return DomainError.NotFound("Medio de pago", comando.MedioPagoId);

        medio.Desactivar();
        medio.EstablecerModificadoPor(comando.UsuarioId.Trim());
        _medios.Actualizar(medio);
        await _unitOfWork.GuardarCambiosAsync(ct);
        return medio.Id;
    }
}
