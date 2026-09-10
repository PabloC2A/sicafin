namespace SICAFIN.Domain.Catalogos;

public interface IProcesoProgramadoRepositorio
{
    Task<ProcesoProgramado?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<ProcesoProgramado?> ObtenerPorNombreAsync(string nombre, CancellationToken ct = default);
    Task<IReadOnlyList<ProcesoProgramado>> ListarAsync(bool soloActivos = false, CancellationToken ct = default);
    Task AgregarAsync(ProcesoProgramado proceso, CancellationToken ct = default);
    void Actualizar(ProcesoProgramado proceso);
}

public interface IEjecucionProcesoRepositorio
{
    Task<EjecucionProceso?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<EjecucionProceso>> ListarPorProcesoAsync(Guid procesoId, int tope = 50, CancellationToken ct = default);
    Task AgregarAsync(EjecucionProceso ejecucion, CancellationToken ct = default);
    void Actualizar(EjecucionProceso ejecucion);
}
