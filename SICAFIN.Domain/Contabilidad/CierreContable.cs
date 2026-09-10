using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Candado contable por agencia y fecha valor (equiv. GLClosure de Fineract:
/// unique agencia+fecha). Impide contabilizar con fecha valor menor o igual
/// al último cierre de la agencia. La oficina única opera como 01 Matriz;
/// el modelo ya deja puerta multi-agencia.
/// </summary>
public sealed class CierreContable : AgregadoRaiz
{
    public Guid SucursalId { get; private set; }
    public DateOnly FechaCierre { get; private set; }
    public string? Comentario { get; private set; }
    public string CerradoPor { get; private set; } = null!;

    private CierreContable() { }

    public static CierreContable Crear(Guid sucursalId, DateOnly fechaCierre, string cerradoPor, string? comentario = null)
    {
        if (sucursalId == Guid.Empty)
            throw new DomainException("La agencia del cierre es obligatoria.");
        if (string.IsNullOrWhiteSpace(cerradoPor))
            throw new DomainException("El usuario que cierra es obligatorio.");

        return new CierreContable
        {
            SucursalId = sucursalId,
            FechaCierre = fechaCierre,
            CerradoPor = cerradoPor.Trim(),
            Comentario = string.IsNullOrWhiteSpace(comentario) ? null : comentario.Trim()
        };
    }

    public bool Bloquea(DateOnly fechaValor) => fechaValor <= FechaCierre;
}
