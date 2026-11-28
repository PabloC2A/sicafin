using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Puerto de persistencia de <see cref="SuplenciaRol"/> sobre <c>aud_suplencia_rol</c> y consulta
/// del calendario de feriados vigente en <c>reg_feriado</c> (SCRUM-32, ADR-035).
/// </summary>
public interface ISuplenciaRolRepositorio
{
    /// <summary>Obtiene una suplencia de rol por identificador dentro de la transacción activa.</summary>
    Task<SuplenciaRol?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid suplenciaRolId,
        CancellationToken ct = default);

    /// <summary>Lista las suplencias registradas para un usuario suplente y rol suplido.</summary>
    Task<IReadOnlyList<SuplenciaRol>> ListarPorSuplenteYRolSuplido(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioSuplenteId,
        Guid rolSuplidoId,
        CancellationToken ct = default);

    /// <summary>
    /// Consulta los feriados nacionales y locales vigentes en <c>reg_feriado</c> para el rango
    /// [<paramref name="desde"/>, <paramref name="hasta"/>].
    /// </summary>
    Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la resolución opcional del órgano de control en <c>gob_resolucion_organo</c>.</summary>
    Task<bool> ExisteResolucionOrganoControl(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva suplencia temporal en estado <c>VIGENTE</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SuplenciaRol suplencia,
        CancellationToken ct = default);

    /// <summary>
    /// Persiste el cierre (<c>FINALIZADA</c> o <c>REVOCADA</c>) en <c>aud_suplencia_rol</c>; la
    /// base ejecuta atómicamente el vencimiento de <c>aud_usuario_rol</c>.
    /// </summary>
    Task ActualizarCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        SuplenciaRol suplencia,
        CancellationToken ct = default);
}
