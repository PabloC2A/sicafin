namespace SICAFIN.Domain.Contabilidad;

public interface ICierreContableRepositorio
{
    Task<CierreContable?> UltimoCierreAsync(Guid sucursalId, CancellationToken ct = default);
    Task<CierreContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task AgregarAsync(CierreContable cierre, CancellationToken ct = default);
    void Eliminar(CierreContable cierre);
    Task<IReadOnlyList<CierreContable>> ListarAsync(Guid sucursalId, CancellationToken ct = default);
}
