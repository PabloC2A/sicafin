namespace SICAFIN.Domain.Contabilidad;

public interface IMapeoMedioPagoCuentaRepositorio
{
    Task<MapeoMedioPagoCuenta?> ObtenerPorMedioAsync(Guid medioPagoId, CancellationToken ct = default);
    Task AgregarAsync(MapeoMedioPagoCuenta mapeo, CancellationToken ct = default);
    Task<IReadOnlyList<MapeoMedioPagoCuenta>> ListarAsync(CancellationToken ct = default);
}
