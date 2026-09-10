namespace SICAFIN.Domain.Ahorros;

public interface ICuentaAhorroRepositorio
{
    Task<CuentaAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaAhorro?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAhorro>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAhorro>> ListarActivasAsync(CancellationToken ct = default);
    Task AgregarAsync(CuentaAhorro cuenta, CancellationToken ct = default);
    void Actualizar(CuentaAhorro cuenta);
}
