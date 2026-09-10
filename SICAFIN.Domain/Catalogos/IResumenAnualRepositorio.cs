namespace SICAFIN.Domain.Catalogos;

public interface IResumenAnualRepositorio
{
    Task<ResumenAnual?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ResumenAnual?> ObtenerAsync(int anio, string cuentaCodigo, string oficinaCodigo, CancellationToken ct = default);
    Task<IReadOnlyList<ResumenAnual>> ListarPorAnioAsync(int anio, CancellationToken ct = default);
    Task AgregarAsync(ResumenAnual resumen, CancellationToken ct = default);
}
