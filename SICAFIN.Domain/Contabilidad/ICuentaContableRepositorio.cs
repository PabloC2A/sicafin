namespace SICAFIN.Domain.Contabilidad;

public interface ICuentaContableRepositorio
{
    Task<CuentaContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaContable?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task AgregarAsync(CuentaContable cuenta, CancellationToken ct = default);
    void Actualizar(CuentaContable cuenta);
    Task<IReadOnlyList<CuentaContable>> ListarAsync(bool soloActivas = true, CancellationToken ct = default);
}
