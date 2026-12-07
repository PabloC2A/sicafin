using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para <see cref="Feriado"/> (<c>reg_feriado</c>; <c>SCRUM-63</c>,
/// <c>DEC-92</c>, <c>ADR-035</c>).
/// </summary>
public interface IFeriadoRepositorio
{
    /// <summary>Obtiene un feriado por identificador dentro de la transacción activa.</summary>
    Task<Feriado?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid feriadoId,
        CancellationToken ct = default);

    /// <summary>Lista feriados existentes para una fecha y ámbito dados.</summary>
    Task<IReadOnlyList<Feriado>> ListarPorFechaYAmbito(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fecha,
        AmbitoFeriado ambito,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la norma de respaldo en <c>reg_norma</c>.</summary>
    Task<bool> ExisteNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid normaId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa abierta o en cierre.</summary>
    Task<DateOnly?> ObtenerFechaOperativaVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa abierta o en cierre en solo lectura.</summary>
    Task<DateOnly?> ObtenerFechaOperativaLectura(CancellationToken ct = default);

    /// <summary>Inserta un feriado en <c>reg_feriado</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Feriado feriado,
        CancellationToken ct = default);

    /// <summary>Da de baja o cierra un feriado actualizando únicamente <c>vigente_hasta</c>.</summary>
    Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid feriadoId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);

    /// <summary>Lista feriados del calendario en solo lectura.</summary>
    Task<IReadOnlyList<Feriado>> ListarFeriados(
        int? anio = null,
        bool soloVigentes = true,
        CancellationToken ct = default);
}
