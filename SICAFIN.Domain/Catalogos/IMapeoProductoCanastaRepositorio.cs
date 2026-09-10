namespace SICAFIN.Domain.Catalogos;

public interface IMapeoProductoCanastaRepositorio
{
    Task<MapeoProductoCanasta?> ObtenerPorProductoAsync(Guid productoCreditoId, CancellationToken ct = default);
    Task AgregarAsync(MapeoProductoCanasta mapeo, CancellationToken ct = default);
    Task<IReadOnlyList<MapeoProductoCanasta>> ListarAsync(CancellationToken ct = default);
}
