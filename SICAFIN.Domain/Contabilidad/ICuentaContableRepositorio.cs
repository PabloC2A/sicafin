namespace SICAFIN.Domain.Contabilidad;

public interface ICuentaContableRepositorio
{
    Task<CuentaContable?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    Task<CuentaContable?> ObtenerPorCodigoAsync(string codigo, CancellationToken ct = default);
    Task AgregarAsync(CuentaContable cuenta, CancellationToken ct = default);
    void Actualizar(CuentaContable cuenta);
    Task<IReadOnlyList<CuentaContable>> ListarAsync(bool soloActivas = true, CancellationToken ct = default);

    /// <summary>
    /// ¿La cuenta es destino de algún mapeo contable (rol de un producto de ahorro, de crédito o de aporte, o actividad
    /// financiera), la cuenta de ingreso propia de un cargo o una cuenta de un tramo de impuesto? Una cuenta asignada no
    /// se desactiva ni se elimina.
    /// </summary>
    Task<bool> EstaAsignadaAMapeoAsync(string codigo, CancellationToken ct = default);
}
