using SICAFIN.Domain.Common;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Reglas de una cuenta para ser destino de un mapeo de rol o actividad: existe, es posteable,
/// está activa y es de un tipo que el rol admite. Sin esto, el asiento futuro fallaría en caja.
/// </summary>
internal static class ValidacionCuentaMapeo
{
    public static async Task<DomainError?> ValidarAsync(
        ICuentaContableRepositorio cuentas,
        string codigo,
        IReadOnlySet<TipoCuenta> tiposPermitidos,
        CancellationToken ct)
    {
        var cuenta = await cuentas.ObtenerPorCodigoAsync(codigo, ct);
        if (cuenta is null)
            return DomainError.Invalid($"La cuenta '{codigo}' no existe.");

        if (!cuenta.Posteable)
            return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' es agrupadora; use una cuenta posteable.");

        if (!cuenta.Activa)
            return DomainError.BusinessRule($"La cuenta '{cuenta.Codigo}' no está activa.");

        if (!tiposPermitidos.Contains(cuenta.Tipo))
            return DomainError.BusinessRule(
                $"La cuenta '{cuenta.Codigo}' es de tipo {cuenta.Tipo}; este rol admite: {string.Join(", ", tiposPermitidos)}.");

        return null;
    }
}
