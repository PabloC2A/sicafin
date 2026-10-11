using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Contabilidad;

/// <summary>
/// Agencia de un asiento que registra una persona. Fineract exige la oficina en cada asiento manual; aquí es opcional
/// porque la caja opera con una sola oficina, la matriz, y las pantallas existentes no la envían.
/// </summary>
internal static class AgenciaDelAsiento
{
    public static async Task<Resultado<Guid>> ResolverAsync(
        ISucursalRepositorio sucursales, Guid? indicada, CancellationToken ct)
    {
        if (indicada is { } id && id != Guid.Empty)
        {
            var sucursal = await sucursales.ObtenerPorIdAsync(id, ct);
            if (sucursal is null)
                return DomainError.NotFound("Agencia", id);

            return sucursal.Id;
        }

        var matrices = (await sucursales.ObtenerTodasAsync(ct)).Where(s => s.Activa && s.EsMatriz).ToList();
        if (matrices.Count != 1)
            return DomainError.BusinessRule("Indique la agencia del asiento: no hay una única matriz activa.");

        return matrices[0].Id;
    }
}
