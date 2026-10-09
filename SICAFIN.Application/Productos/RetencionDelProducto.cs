using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Productos;

/// <summary>
/// Resuelve y valida el grupo de impuesto de la retención de un producto (equiv. withHoldTax + taxGroupId de
/// SavingsProductDataValidator): si no retiene no se guarda grupo; si retiene, el grupo debe existir y estar usable
/// (activo y con al menos un tramo). Sin grupo indicado se propone el de la retención en la fuente de renta, que es el
/// que se aplicaba a todas las cuentas antes de configurarlo por producto.
/// </summary>
internal static class RetencionDelProducto
{
    public static async Task<Resultado<Guid?>> ResolverAsync(
        IGrupoImpuestoRepositorio grupos,
        bool retieneImpuesto,
        Guid? grupoImpuestoId,
        CancellationToken ct)
    {
        if (!retieneImpuesto)
            return Resultado<Guid?>.Exitoso(null);

        GrupoImpuesto? grupo;
        if (grupoImpuestoId is { } id && id != Guid.Empty)
        {
            grupo = await grupos.ObtenerPorIdAsync(id, ct);
            if (grupo is null)
                return DomainError.NotFound("Grupo de impuesto", id);
        }
        else
        {
            grupo = await grupos.ObtenerPorNombreAsync(GrupoImpuesto.NombreRetencionRenta, ct);
            if (grupo is null)
                return DomainError.BusinessRule(
                    $"El producto retiene impuesto, no se indicó el grupo y no existe el grupo por defecto '{GrupoImpuesto.NombreRetencionRenta}'.");
        }

        try
        {
            grupo.ExigirUsable();
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }

        return Resultado<Guid?>.Exitoso(grupo.Id);
    }
}
