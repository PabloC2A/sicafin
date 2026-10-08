using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common;

/// <summary>
/// Regla de ventanilla compartida: el efectivo físico pasa por un turno
/// abierto (y lo mueve); otros medios no tocan caja. El turno pertenece a
/// su operador (cajero asignado): nadie mueve el efectivo de otro cajero.
/// </summary>
internal static class Ventanilla
{
    public static async Task<Resultado<(MedioPago Medio, TurnoCaja? Turno)>> ResolverAsync(
        IMedioPagoRepositorio medios,
        ITurnoCajaRepositorio turnos,
        Guid medioPagoId,
        Guid? turnoId,
        string operador,
        CancellationToken ct,
        string? referencia = null,
        string? banco = null)
    {
        var medio = await medios.ObtenerPorIdAsync(medioPagoId, ct);
        if (medio is null)
            return DomainError.NotFound("Medio de pago", medioPagoId);
        if (!medio.Activo)
            return DomainError.BusinessRule("El medio de pago no está activo.");
        if (medio.EsEfectivo && (!string.IsNullOrWhiteSpace(referencia) || !string.IsNullOrWhiteSpace(banco)))
            return DomainError.Invalid("El pago en efectivo no lleva referencia ni banco.");

        TurnoCaja? turno = null;
        if (medio.EsEfectivo && !turnoId.HasValue)
            return DomainError.Invalid("El movimiento en efectivo exige el turno de caja abierto.");

        if (turnoId.HasValue)
        {
            turno = await turnos.ObtenerPorIdAsync(turnoId.Value, ct);
            if (turno is null)
                return DomainError.NotFound("Turno", turnoId.Value);
            if (!turno.EstaAbierto)
                return DomainError.BusinessRule("El turno de caja está cerrado.");
            if (!turno.PerteneceA(operador))
                return DomainError.Forbidden("El turno de caja pertenece a otro cajero.");
        }

        return (medio, turno);
    }
}
