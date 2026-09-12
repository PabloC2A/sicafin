using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class DesactivarCajaHandler(
    ICajaRepositorio cajas,
    ITurnoCajaRepositorio turnos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<DesactivarCaja, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesactivarCaja comando, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(comando.UsuarioId))
            return DomainError.Invalid("El usuario es obligatorio.");

        var caja = await cajas.ObtenerPorIdAsync(comando.CajaId, ct);
        if (caja is null)
            return DomainError.NotFound("Caja", comando.CajaId);

        // No se desactiva una ventanilla con turno abierto.
        var abierto = await turnos.ObtenerAbiertoPorCajaAsync(caja.Id, ct);
        if (abierto is not null)
            return DomainError.BusinessRule("La caja tiene un turno abierto; ciérrelo antes de desactivarla.");

        caja.Desactivar(comando.Motivo);
        caja.EstablecerModificadoPor(comando.UsuarioId.Trim());
        cajas.Actualizar(caja);
        await unitOfWork.GuardarCambiosAsync(ct);
        return caja.Id;
    }
}
