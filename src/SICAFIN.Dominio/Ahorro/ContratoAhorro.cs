namespace SICAFIN.Dominio.Ahorro;

/// <summary>Una contratación por cuenta. La clave compartida identifica el contrato de apertura.</summary>
public sealed record ContratoAhorro
{
    public ContratoAhorro(Guid cuentaId, Guid productoId, Guid versionProductoId, DateOnly fecha)
    {
        if (cuentaId == Guid.Empty || productoId == Guid.Empty || versionProductoId == Guid.Empty || fecha == default)
        {
            throw new ArgumentException("El contrato requiere cuenta, producto, versión y fecha.");
        }

        CuentaId = cuentaId;
        ProductoId = productoId;
        VersionProductoId = versionProductoId;
        Fecha = fecha;
    }

    public Guid CuentaId { get; }
    public Guid ProductoId { get; }
    public Guid VersionProductoId { get; }
    public DateOnly Fecha { get; }
}
