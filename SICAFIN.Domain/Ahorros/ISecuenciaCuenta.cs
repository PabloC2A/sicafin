namespace SICAFIN.Domain.Ahorros;

public interface ISecuenciaCuenta
{
    /// <summary>Siguiente secuencial por tipo de cuenta y sucursal (AHO/CRE/APO).</summary>
    Task<int> SiguienteAsync(string tipo, Guid sucursalId, CancellationToken ct = default);
}
