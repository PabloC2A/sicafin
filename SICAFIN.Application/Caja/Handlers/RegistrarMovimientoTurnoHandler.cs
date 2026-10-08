using SICAFIN.Application.Common;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Caja;

namespace SICAFIN.Application.Caja.Handlers;

internal sealed class RegistrarMovimientoTurnoHandler(
    ITurnoCajaRepositorio turnos,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha)
    : IManejadorComando<RegistrarMovimientoTurno, Guid>
{
    public async Task<Resultado<Guid>> Handle(RegistrarMovimientoTurno comando, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoMovimientoCaja>(comando.Tipo, true);

        var turno = await turnos.ObtenerPorIdAsync(comando.TurnoId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno", comando.TurnoId);
        if (!turno.PerteneceA(comando.UsuarioId))
            return DomainError.Forbidden("El turno de caja pertenece a otro cajero.");

        try
        {
            turno.RegistrarMovimiento(tipo, comando.Monto, comando.UsuarioId.Trim(), comando.Descripcion, fechaValor: fecha.Hoy);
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
