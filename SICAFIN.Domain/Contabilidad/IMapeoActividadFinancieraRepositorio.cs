namespace SICAFIN.Domain.Contabilidad;

public interface IMapeoActividadFinancieraRepositorio
{
    Task<MapeoActividadFinanciera?> ObtenerAsync(ActividadFinanciera actividad, CancellationToken ct = default);

    Task<MapeoActividadFinanciera?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<MapeoActividadFinanciera>> ListarAsync(CancellationToken ct = default);

    Task AgregarAsync(MapeoActividadFinanciera mapeo, CancellationToken ct = default);

    void Actualizar(MapeoActividadFinanciera mapeo);

    void Eliminar(MapeoActividadFinanciera mapeo);
}
