namespace SICAFIN.Domain.Contabilidad;

public interface ICuentaContableRepositorio
{
    Task<CuentaContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaContable?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task AgregarAsync(CuentaContable cuenta, CancellationToken ct = default);
    void Actualizar(CuentaContable cuenta);
    Task<IReadOnlyList<CuentaContable>> ListarAsync(bool soloActivas = true, CancellationToken ct = default);

    /// <summary>
    /// ¿La cuenta es destino de algún mapeo contable (rol de producto, actividad financiera u operación), la cuenta de
    /// ingreso propia de un cargo o una cuenta de un tramo de impuesto?
    /// Fineract no permite borrar una cuenta asignada a un producto (PRODUCT_MAPPING).
    /// </summary>
    Task<bool> EstaAsignadaAMapeoAsync(string codigo, CancellationToken ct = default);
}
