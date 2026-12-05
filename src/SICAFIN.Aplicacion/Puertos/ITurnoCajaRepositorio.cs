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
}
