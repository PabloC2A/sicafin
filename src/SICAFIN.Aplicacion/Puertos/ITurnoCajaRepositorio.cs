using SICAFIN.Dominio.CajaYTesoreria;

namespace SICAFIN.Aplicacion.Puertos.CajaYTesoreria;

/// <summary>Persiste un turno de caja en la unidad de trabajo del comando de apertura (SCRUM-45).</summary>
public interface ITurnoCajaRepositorio
{
    /// <summary>Consulta los turnos abiertos de la caja y del cajero en la misma transacción de apertura.</summary>
    Task<(bool CajaOcupada, bool CajeroOcupado)> ConsultarOcupacion(
        ITransaccionUnidadDeTrabajo transaccion, Guid cajaId, Guid cajeroId, CancellationToken ct = default);

    /// <summary>Inserta el turno y conserva los candados de unicidad de caja y cajero de SQLite.</summary>
    Task Insertar(ITransaccionUnidadDeTrabajo transaccion, TurnoCaja turno, CancellationToken ct = default);

    /// <summary>Obtiene un turno de caja por su identificador dentro de la transacción activa.</summary>
    Task<TurnoCaja?> ObtenerPorId(ITransaccionUnidadDeTrabajo transaccion, Guid turnoId, CancellationToken ct = default);

    /// <summary>Obtiene el turno actualmente abierto para el cajero indicado, o <c>null</c> si no existe (<c>R-01</c>).</summary>
    Task<TurnoCaja?> ObtenerTurnoAbiertoPorCajero(
        ITransaccionUnidadDeTrabajo transaccion, Guid cajeroId, CancellationToken ct = default);

    /// <summary>Obtiene el turno actualmente abierto para la caja indicada, o <c>null</c> si no existe (<c>CU-D2.3</c>).</summary>
    Task<TurnoCaja?> ObtenerTurnoAbiertoPorCaja(
        ITransaccionUnidadDeTrabajo transaccion, Guid cajaId, CancellationToken ct = default);

    /// <summary>Actualiza el estado del turno a <c>CERRADO</c> conservando la inmutabilidad del cierre (<c>E-TES-001</c>).</summary>
    Task Cerrar(ITransaccionUnidadDeTrabajo transaccion, TurnoCaja turno, CancellationToken ct = default);
}
