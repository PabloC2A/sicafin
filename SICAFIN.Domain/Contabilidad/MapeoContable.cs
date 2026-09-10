using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Traduce una operación financiera a cuentas contables, como CTACONTABLE
/// del legacy (CODIGO_ID → CONTABI_ID/CRUCECTA) y como ProductToGLAccountMapping
/// de Fineract. ProductoId vacío = mapeo global de la operación.
/// </summary>
public sealed class MapeoContable : EntidadBase
{
    public static readonly Guid Global = Guid.Empty;

    public Guid ProductoId { get; private set; }
    public string Operacion { get; private set; } = null!;
    public string CuentaDebeCodigo { get; private set; } = null!;
    public string CuentaHaberCodigo { get; private set; } = null!;
    public string? Descripcion { get; private set; }

    private MapeoContable() { }

    public static MapeoContable Crear(
        Guid productoId,
        string operacion,
        string cuentaDebeCodigo,
        string cuentaHaberCodigo,
        string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(operacion))
            throw new DomainException("El código de operación es obligatorio.");

        if (!CuentaContable.EsCodigoValido(cuentaDebeCodigo))
            throw new DomainException($"La cuenta debe '{cuentaDebeCodigo}' no es válida.");

        if (!CuentaContable.EsCodigoValido(cuentaHaberCodigo))
            throw new DomainException($"La cuenta haber '{cuentaHaberCodigo}' no es válida.");

        if (CuentaContable.Normalizar(cuentaDebeCodigo) == CuentaContable.Normalizar(cuentaHaberCodigo))
            throw new DomainException("La cuenta debe y haber no pueden ser la misma.");

        return new MapeoContable
        {
            ProductoId = productoId,
            Operacion = operacion.Trim().ToUpperInvariant(),
            CuentaDebeCodigo = CuentaContable.Normalizar(cuentaDebeCodigo),
            CuentaHaberCodigo = CuentaContable.Normalizar(cuentaHaberCodigo),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim()
        };
    }
}
