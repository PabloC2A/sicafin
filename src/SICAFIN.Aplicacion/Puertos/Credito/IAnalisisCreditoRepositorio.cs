using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>
/// Datos vigentes de vinculación de un socio con dignatarios o empleados de la caja
/// (<c>SCRUM-69 / CU-D5.3 CA-2</c>).
/// </summary>
public sealed record DatosVinculacionSocio(
    Guid SocioId,
    Guid PersonaId,
    IReadOnlySet<Guid> PersonasDignatariosOEmpleadosVigentes,
    IReadOnlyList<VinculoPersonaEvaluacion> RelacionesVigentes);

/// <summary>
/// Puerto de persistencia y consulta para análisis de capacidad de pago, consulta manual de buró
/// y verificación de vinculación (<c>cre_analisis_credito</c>, <c>cre_consulta_buro</c>,
/// <c>per_consentimiento_datos</c>, <c>per_persona_relacion</c>; <c>SCRUM-69</c>, <c>ADR-035</c>).
/// </summary>
public interface IAnalisisCreditoRepositorio
{
    /// <summary>Obtiene el análisis de capacidad de pago asociado a una solicitud, o <c>null</c> si no existe.</summary>
    Task<AnalisisCredito?> ObtenerPorSolicitudId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo análisis de capacidad de pago en <c>cre_analisis_credito</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        AnalisisCredito analisis,
        CancellationToken ct = default);

    /// <summary>Inserta una consulta manual de buró respaldada por consentimiento en <c>cre_consulta_buro</c>.</summary>
    Task InsertarConsultaBuro(
        ITransaccionUnidadDeTrabajo transaccion,
        ConsultaBuroManual consultaBuro,
        CancellationToken ct = default);

    /// <summary>Obtiene la consulta manual de buró asociada al análisis, o <c>null</c> si no se registró.</summary>
    Task<ConsultaBuroManual?> ObtenerConsultaBuroPorAnalisisId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid analisisId,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene los datos vigentes necesarios para evaluar con <see cref="Persona.EsVinculadaA(Guid, IReadOnlySet{Guid}, IReadOnlyCollection{VinculoPersonaEvaluacion})"/>
    /// si el socio está vinculado a dignatarios o empleados vigentes a la fecha operativa.
    /// </summary>
    Task<DatosVinculacionSocio?> ObtenerDatosVinculacionSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>
    /// Resuelve un consentimiento de datos vigente (<c>otorgado = 1</c> y no revocado posteriormente)
    /// de la persona indicada para respaldar el registro manual de buró (<c>CA-3</c>).
    /// </summary>
    Task<Guid?> ObtenerConsentimientoBuroVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        Guid? consentimientoIdSolicitado,
        CancellationToken ct = default);
}
