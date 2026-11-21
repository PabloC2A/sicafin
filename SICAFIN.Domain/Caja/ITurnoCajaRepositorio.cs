namespace SICAFIN.Domain.Caja;

public interface ITurnoCajaRepositorio
{
    Task<TurnoCaja?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);
    /// <summary>Turno abierto de la caja, si hay (invariante: máximo uno).</summary>
    Task<TurnoCaja?> ObtenerAbiertoPorCajaAsync(Guid cajaId, CancellationToken ct = default);
    Task<bool> TieneTurnoAbiertoAsync(string operador, CancellationToken ct = default);
    Task<IReadOnlyList<TurnoCaja>> ListarAsync(Guid? cajaId = null, bool? soloAbiertos = null, CancellationToken ct = default);
    /// <summary>Movimientos de todos los turnos en el rango (día operativo).</summary>
    Task<IReadOnlyList<MovimientoCaja>> ListarMovimientosAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default);
    Task AgregarAsync(TurnoCaja turno, CancellationToken ct = default);
    void Actualizar(TurnoCaja turno);
}
