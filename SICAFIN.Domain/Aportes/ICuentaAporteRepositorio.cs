namespace SICAFIN.Domain.Aportes;

public interface ICuentaAporteRepositorio
{
    Task<CuentaAporte?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaAporte?> ObtenerPorNumeroAsync(string numeroCuenta, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAporte>> ListarPorClienteAsync(Guid clienteId, CancellationToken ct = default);
    Task<IReadOnlyList<CuentaAporte>> ListarActivasAsync(CancellationToken ct = default);

    /// <summary>Si ya se acreditó algún excedente del ejercicio: el reparto de un ejercicio no se repite.</summary>
    Task<bool> ExisteDividendoDelEjercicioAsync(int ejercicio, CancellationToken ct = default);
    Task AgregarAsync(CuentaAporte cuenta, CancellationToken ct = default);
    void Actualizar(CuentaAporte cuenta);
}
