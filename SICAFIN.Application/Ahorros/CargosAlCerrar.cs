using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Los cargos de una cuenta que se cierra (cierre de cuenta y liquidación de un DPF). Una cuenta cerrada deja de
/// aparecer en el cobro de cargos vencidos: lo que quedara vencido sin cobrar se perdería en silencio, así que el cierre
/// lo rechaza hasta que se cobre o se exonere (con su permiso y motivo); el resto termina con la cuenta.
/// </summary>
internal static class CargosAlCerrar
{
    /// <summary>Los cargos vigentes de la cuenta y, si alguno exige resolverse antes de cerrar, el rechazo.</summary>
    public static async Task<(IReadOnlyList<CargoCuentaAhorro> Vigentes, DomainError? Rechazo)> RevisarAsync(
        ICargoCuentaAhorroRepositorio cargos, CuentaAhorro cuenta, DateOnly hoy, CancellationToken ct)
    {
        var vigentes = await cargos.ListarActivosAsync(cuenta.Id, null, ct);
        var porCobrar = vigentes.Where(c => c.ExigeResolverseAlCerrar(hoy)).ToList();
        if (porCobrar.Count == 0)
            return (vigentes, null);

        var detalle = string.Join(", ", porCobrar.Select(c => FormattableString.Invariant($"{c.Nombre} (${c.MontoPendiente:N2})")));
        return (vigentes, DomainError.BusinessRule(
            $"La cuenta {cuenta.NumeroCuenta} tiene cargos por cobrar: {detalle}. " +
            "Cóbrelos o exonérelos antes de cerrarla."));
    }

    /// <summary>Da de baja los cargos vigentes de la cuenta que se acaba de cerrar (misma unidad de trabajo).</summary>
    public static void DarDeBaja(
        ICargoCuentaAhorroRepositorio cargos, IEnumerable<CargoCuentaAhorro> vigentes, DateOnly hoy, string usuarioId)
    {
        foreach (var cargo in vigentes)
        {
            cargo.DarDeBajaPorCierre(hoy);
            cargo.EstablecerModificadoPor(usuarioId);
            cargos.Actualizar(cargo);
        }
    }
}
