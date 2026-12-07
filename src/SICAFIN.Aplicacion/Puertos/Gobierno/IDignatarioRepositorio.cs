using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Gobierno;

/// <summary>Información básica de un socio activo para posesión de dignatario (<c>per_socio</c>).</summary>
public sealed record SocioEleccionInfo(
    Guid SocioId,
    Guid PersonaId,
    string NumeroSocio,
    string Estado,
    string Identificacion,
    string NombreCompleto);

/// <summary>Información básica de una persona para designación tercerizada de oficial de cumplimiento (<c>per_persona</c>).</summary>
public sealed record PersonaDesignacionInfo(
    Guid PersonaId,
    string Identificacion,
    string NombreCompleto);

/// <summary>Información de una resolución institucional de órgano y el quórum de su sesión.</summary>
public sealed record ResolucionEleccionInfo(
    Guid ResolucionId,
    Guid SesionId,
    Guid OrganoId,
    string Materia,
    bool Quorum,
    string ClaseSesion);

/// <summary>
/// Puerto de persistencia transaccional para dignatarios (<c>gob_dignatario</c>;
/// <c>SCRUM-106 / CU-D4.1</c>, <c>ADR-035</c>).
/// </summary>
public interface IDignatarioRepositorio
{
    /// <summary>Obtiene el socio y sus datos de persona por identificador.</summary>
    Task<SocioEleccionInfo?> ObtenerSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Obtiene una persona por identificador.</summary>
    Task<PersonaDesignacionInfo?> ObtenerPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene la resolución de órgano y el estado de quórum de su sesión.</summary>
    Task<ResolucionEleccionInfo?> ObtenerResolucionPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Obtiene el dignatario completo y su órgano institucional.</summary>
    Task<Dignatario?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid dignatarioId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe una posesión idéntica para órgano, socio, cargo y fecha.</summary>
    Task<bool> ExistePosesionDuplicada(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid organoId,
        Guid socioId,
        string cargo,
        DateOnly fechaPosesion,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo dignatario en <c>gob_dignatario</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Dignatario dignatario,
        CancellationToken ct = default);

    /// <summary>Actualiza la fecha y motivo de cese en <c>gob_dignatario</c>.</summary>
    Task ActualizarCese(
        ITransaccionUnidadDeTrabajo transaccion,
        Dignatario dignatario,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa <c>ABIERTA</c> actual (<c>reg_fecha_operativa</c>).</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Lista las fechas de feriados vigentes en <c>reg_feriado</c> dentro del rango solicitado.</summary>
    Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);
}
