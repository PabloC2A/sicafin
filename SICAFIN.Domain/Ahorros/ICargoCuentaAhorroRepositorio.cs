using SICAFIN.Domain.Catalogos;

namespace SICAFIN.Domain.Ahorros;

public interface ICargoCuentaAhorroRepositorio
{
    Task<CargoCuentaAhorro?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>Todos los cargos de la cuenta (activos e inactivos), para mostrar su historia.</summary>
    Task<IReadOnlyList<CargoCuentaAhorro>> ListarPorCuentaAsync(Guid cuentaId, CancellationToken ct = default);

    /// <summary>Cargos activos de la cuenta, de un momento (p. ej. los de retiro) o de todos si no se indica.</summary>
    Task<IReadOnlyList<CargoCuentaAhorro>> ListarActivosAsync(
        Guid cuentaId, MomentoCargo? momento = null, CancellationToken ct = default);

    /// <summary>
    /// Cargos con algo pendiente cuyo vencimiento llegó, de cuentas activas (retrieveChargesWithDue de Fineract):
    /// activos, con monto pendiente y vencimiento menor o igual a la fecha.
    /// </summary>
    Task<IReadOnlyList<CargoCuentaAhorro>> ListarVencidosAsync(DateOnly hoy, CancellationToken ct = default);

    Task AgregarAsync(CargoCuentaAhorro cargo, CancellationToken ct = default);

    void Actualizar(CargoCuentaAhorro cargo);
}
