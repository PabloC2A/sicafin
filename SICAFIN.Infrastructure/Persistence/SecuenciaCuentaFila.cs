namespace SICAFIN.Infrastructure.Persistence;

/// <summary>Fila de secuencia por (Tipo, SucursalId): AHO/CRE/APO por oficina.</summary>
public sealed class SecuenciaCuentaFila
{
    public string Tipo { get; set; } = null!;
    public Guid SucursalId { get; set; }
    public int Ultimo { get; set; }
}
