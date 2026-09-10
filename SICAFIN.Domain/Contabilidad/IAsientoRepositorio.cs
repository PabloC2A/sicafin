namespace SICAFIN.Domain.Contabilidad;

public interface IAsientoRepositorio
{
    Task<AsientoContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<AsientoContable?> ObtenerPorNumeroAsync(int numero, CancellationToken ct = default);
    Task AgregarAsync(AsientoContable asiento, CancellationToken ct = default);
    void Actualizar(AsientoContable asiento);
    Task<int> SiguienteNumeroAsync(CancellationToken ct = default);
    Task<IReadOnlyList<AsientoContable>> ListarPublicadosAsync(
        DateOnly desde, DateOnly hasta, CancellationToken ct = default);
    Task<bool> TieneMovimientosAsync(string cuentaCodigo, CancellationToken ct = default);
}
