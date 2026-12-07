using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>Información mínima del tipo de transacción de tesorería para el control de efectivo.</summary>
public sealed record TipoTransaccionEfectivoInfo(Guid TipoId, string Codigo, bool AfectaEfectivo);

/// <summary>Información de una transacción registrada para vincular un formulario de licitud.</summary>
public sealed record TransaccionParaLicitudInfo(
    Guid TransaccionId,
    Guid? SocioId,
    Guid? PersonaId,
    DateOnly FechaContable,
    Dinero Valor,
    bool AfectaEfectivo,
    string Estado);

/// <summary>Acumulados en efectivo de una persona en la ventana móvil y en el mes calendario.</summary>
public sealed record AcumuladoEfectivoPersona(
    Dinero AcumuladoVentanaEfectivo,
    Dinero AcumuladoMesEfectivo);

/// <summary>
/// Puerto de consultas de soporte para <c>SD-C2 Control de lavado en efectivo</c> dentro de
/// transacciones <c>BEGIN IMMEDIATE</c> (<c>SCRUM-84</c>, <c>ADR-035</c>).
/// </summary>
public interface IControlLavadoRepositorio
{
    /// <summary>Obtiene la fecha operativa vigente en estado <c>ABIERTA</c> o <c>EN_CIERRE</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaVigente(ITransaccionUnidadDeTrabajo tx, CancellationToken ct = default);

    /// <summary>Consulta un tipo de transacción de <c>tes_tipo_transaccion</c> por identificador.</summary>
    Task<TipoTransaccionEfectivoInfo?> ObtenerTipoTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        CancellationToken ct = default);

    /// <summary>Consulta un tipo de transacción de <c>tes_tipo_transaccion</c> por código exacto.</summary>
    Task<TipoTransaccionEfectivoInfo?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Resuelve el identificador de persona asociado a un socio.</summary>
    Task<Guid?> ResolverPersonaPorSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Verifica si la persona indicada existe en <c>per_persona</c>.</summary>
    Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Verifica si la contraparte indicada existe en <c>pla_contraparte</c>.</summary>
    Task<bool> ExisteContraparte(
        ITransaccionUnidadDeTrabajo tx,
        Guid contraparteId,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de persona asociado a una contraparte.</summary>
    Task<Guid?> ObtenerPersonaPorContraparte(
        ITransaccionUnidadDeTrabajo tx,
        Guid contraparteId,
        CancellationToken ct = default);

    /// <summary>Consulta los datos de <c>tes_transaccion</c> necesarios para registrar su formulario de licitud.</summary>
    Task<TransaccionParaLicitudInfo?> ObtenerTransaccionParaLicitud(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        CancellationToken ct = default);

    /// <summary>Verifica si el archivo digital referenciado existe en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo tx,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>
    /// Suma las transacciones vigentes (<c>estado = 'V'</c>) cuyo tipo afecta efectivo
    /// (<c>afecta_efectivo = 1</c>) de la misma persona en la ventana móvil de
    /// <paramref name="diasAcumuladoUmbral"/> días y en el mes calendario de <paramref name="fechaOperativa"/>.
    /// </summary>
    Task<AcumuladoEfectivoPersona> ObtenerAcumuladosEfectivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        DateOnly fechaOperativa,
        int diasAcumuladoUmbral,
        CancellationToken ct = default);
}
