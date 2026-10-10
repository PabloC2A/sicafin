using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Ahorros;

/// <summary>
/// Resuelve el tramo de retención de una cuenta a una fecha (equiv. TaxUtils.splitTax de Fineract): la cuenta decide si
/// retiene y con qué grupo, y el tramo vigente a esa fecha fija el porcentaje. Si la cuenta dice que retiene pero su
/// grupo ya no existe, está inactivo o no tiene tarifa vigente a la fecha, se rechaza la operación en lugar de omitir
/// el impuesto en silencio (pagar el interés bruto sería un error fiscal que nadie vería). Guarda en caché los grupos
/// de la corrida: un lote consulta cada grupo una vez.
/// </summary>
internal sealed class RetencionPorCuenta(IGrupoImpuestoRepositorio grupos)
{
    private readonly Dictionary<Guid, GrupoImpuesto?> _grupos = [];

    public async Task<Resultado<TramoImpuesto?>> TramoAsync(CuentaAhorro cuenta, DateOnly fecha, CancellationToken ct)
    {
        if (!cuenta.RetieneImpuesto)
            return Resultado<TramoImpuesto?>.Exitoso(null);

        if (cuenta.GrupoImpuestoId is not { } grupoId)
            return DomainError.BusinessRule(
                $"La cuenta {cuenta.NumeroCuenta} retiene impuesto pero no tiene grupo de impuesto.");

        if (!_grupos.TryGetValue(grupoId, out var grupo))
        {
            grupo = await grupos.ObtenerPorIdAsync(grupoId, ct);
            _grupos[grupoId] = grupo;
        }

        if (grupo is null)
            return DomainError.BusinessRule(
                $"La cuenta {cuenta.NumeroCuenta} retiene impuesto pero su grupo de impuesto ya no existe.");

        if (!grupo.Activo)
            return DomainError.BusinessRule(
                $"La cuenta {cuenta.NumeroCuenta} retiene impuesto pero su grupo '{grupo.Nombre}' está inactivo.");

        var tramo = grupo.TramoEn(fecha);
        if (tramo is null)
            return DomainError.BusinessRule(
                $"La cuenta {cuenta.NumeroCuenta} retiene impuesto pero el grupo '{grupo.Nombre}' no tiene tarifa vigente " +
                $"el {fecha:yyyy-MM-dd}. Agregue la tarifa o exonere la cuenta.");

        return Resultado<TramoImpuesto?>.Exitoso(tramo);
    }
}
