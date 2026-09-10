namespace SICAFIN.Domain.Contabilidad;

public interface IMapeoContableRepositorio
{
    Task<MapeoContable?> ObtenerAsync(string operacion, Guid productoId, CancellationToken ct = default);
    Task AgregarAsync(MapeoContable mapeo, CancellationToken ct = default);
    Task<IReadOnlyList<MapeoContable>> ListarAsync(CancellationToken ct = default);
}
