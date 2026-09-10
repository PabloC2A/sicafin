namespace SICAFIN.Domain.Aportes;

public interface ICuentaAporteRepositorio
{
    Task<CuentaAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaAporte?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAporte>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAporte>> ListarActivasAsync(CancellationToken ct = default);
    Task AgregarAsync(CuentaAporte cuenta, CancellationToken ct = default);
    void Actualizar(CuentaAporte cuenta);
}
