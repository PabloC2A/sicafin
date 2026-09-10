namespace SICAFIN.Domain.Contabilidad;

public interface ICierreContableRepositorio
{
    Task<CierreContable?> UltimoCierreAsync(Guid sucursalId, CancellationToken ct = default);
    Task AgregarAsync(CierreContable cierre, CancellationToken ct = default);
    Task<IReadOnlyList<CierreContable>> ListarAsync(Guid sucursalId, CancellationToken ct = default);
}
