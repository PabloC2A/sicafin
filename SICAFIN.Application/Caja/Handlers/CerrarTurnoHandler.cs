using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class CerrarTurnoHandler(
    ITurnoCajaRepositorio turnos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<CerrarTurno, Guid>
{
    public async Task<Resultado<Guid>> Handle(CerrarTurno comando, CancellationToken ct)
    {
        var turno = await turnos.ObtenerPorIdAsync(comando.TurnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", comando.TurnoId);
        if (!turno.PerteneceA(comando.UsuarioId))
            return DomainError.Forbidden("El turno debe cerrarlo su operador asignado, después de contar su efectivo.");
        if (comando.SaldoSistemaRevisado is { } saldoRevisado && (!turno.EstaAbierto || turno.SaldoSistema != saldoRevisado))
            return DomainError.Conflict("El turno cambió después de revisar el arqueo. Actualice el turno y revise el conteo.");

        try
        {
            turno.Cerrar(comando.SaldoConteo, comando.UsuarioId.Trim(), fecha.Ahora.ToUniversalTime());
            turno.EstablecerModificadoPor(comando.UsuarioId.Trim());
            turnos.Actualizar(turno);
            await unitOfWork.GuardarCambiosAsync(ct);
            return turno.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
