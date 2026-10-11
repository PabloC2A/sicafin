using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Candado del cierre contable de una agencia (<c>checkForBranchClosures</c> de Fineract): ninguna fecha valor puede
/// caer en o antes de la fecha del último cierre. Lo comparten los asientos automáticos, los manuales y los reversos,
/// de modo que el candado no se pueda esquivar por la vía que no lo consulta.
/// </summary>
internal static class CandadoDeCierre
{
    /// <summary>El rechazo si <paramref name="fecha"/> está cerrada para la agencia; nulo si se puede asentar.</summary>
    public static async Task<DomainError?> VerificarAsync(
        ICierreContableRepositorio? cierres,
        Guid? sucursalId,
        DateOnly fecha,
        CancellationToken ct)
    {
        if (cierres is null || sucursalId is not { } sucursal || sucursal == Guid.Empty)
            return null;

        var ultimo = await cierres.UltimoCierreAsync(sucursal, ct);
        if (ultimo is null || !ultimo.Bloquea(fecha))
            return null;

        return DomainError.BusinessRule(
            $"La fecha valor {fecha:yyyy-MM-dd} está bloqueada por el cierre contable del {ultimo.FechaCierre:yyyy-MM-dd}.");
    }
}
