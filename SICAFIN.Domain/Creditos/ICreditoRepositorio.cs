namespace SICAFIN.Domain.Creditos;

public interface ICreditoRepositorio
{
    Task<Credito?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<Credito?> ObtenerPorNumeroAsync(string numeroCredito, CancellationToken ct = default);
    Task<IReadOnlyList<Credito>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default);
    Task<IReadOnlyList<Credito>> ListarActivosAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Credito>> ListarActivosPorOficialAsync(Guid oficialId, CancellationToken ct = default);
    Task AgregarAsync(Credito credito, CancellationToken ct = default);
    void Actualizar(Credito credito);
}
