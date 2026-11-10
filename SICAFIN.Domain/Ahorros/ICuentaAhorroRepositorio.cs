namespace SICAFIN.Domain.Ahorros;

public interface ICuentaAhorroRepositorio
{
    Task<CuentaAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaAhorro?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAhorro>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAhorro>> ListarActivasAsync(CancellationToken ct = default);

    /// <summary>Las cuentas en cualquiera de los estados, las más antiguas primero (bandeja de aprobación).</summary>
    Task<IReadOnlyList<CuentaAhorro>> ListarPorEstadosAsync(
        IReadOnlyCollection<EstadoCuentaAhorro> estados, CancellationToken ct = default);

    Task AgregarAsync(CuentaAhorro cuenta, CancellationToken ct = default);
    void Actualizar(CuentaAhorro cuenta);
}
