using SICAFIN.Dominio.Gobierno;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Puertos.Socios;

/// <summary>
/// Estado de cumplimiento PLA consultado para una persona antes de su admisión como socio
/// (<c>pla_consulta_lista</c>, <c>pla_contraparte</c>, <c>pla_debida_diligencia</c>; <c>SCRUM-41</c>).
/// </summary>
public sealed record EstadoCumplimientoPersona(
    bool TieneConsultasListas,
    bool TieneCoincidenciaListas,
    bool DiligenciaConforme);

/// <summary>
/// Contexto institucional y de vínculo común vigente consultado en <c>reg_institucion</c> y
/// <c>reg_vinculo_comun</c> (<c>SCRUM-41</c>).
/// </summary>
public sealed record ContextoVinculoAdmision(
    bool InstitucionConfigurada,
    TipoEntidadInstitucion? TipoEntidad,
    VinculoComun? Vinculo);

/// <summary>
/// Dignatario vigente consultado en <c>gob_dignatario</c> para certificar la verificación de vínculo.
/// </summary>
public sealed record ContextoDignatarioCertificador(
    Guid DignatarioId,
    bool EnFunciones);

/// <summary>
/// Resolución consultada en <c>gob_resolucion_organo</c> junto con su órgano y quórum de sesión.
/// </summary>
public sealed record ContextoResolucionAdmision(
    Guid ResolucionId,
    string TipoOrgano,
    bool SesionConQuorum);

/// <summary>
/// Contexto institucional y operativo consultado antes de ejecutar la baja de un socio
/// (<c>gob_dignatario</c>, <c>cre_garante_credito</c>, <c>cre_credito</c>, <c>reg_institucion</c>; <c>SCRUM-76</c>).
/// </summary>
public sealed record ContextoBajaSocio(
    bool EsDignatarioEnFunciones,
    int CreditosGarantizadosVigentes,
    ReglaSocioGarante ReglaSocioGarante);

/// <summary>
/// Puerto de persistencia transaccional del agregado <see cref="Socio"/> y consultas relacionadas
/// para <c>CU-D3.3 Admitir socio</c> y <c>CU-D3.5 Dar de baja socio</c> (<c>per_socio</c>,
/// <c>per_verificacion_vinculo</c>, <c>per_socio_estado_hist</c>; <c>SCRUM-41</c>, <c>SCRUM-76</c>, <c>ADR-035</c>).
/// </summary>
public interface ISocioRepositorio
{
    /// <summary>Obtiene un socio por su identificador con sus verificaciones e historial.</summary>
    Task<Socio?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Obtiene un socio por el identificador de su persona titular (<c>per_socio.persona_id</c>).</summary>
    Task<Socio?> ObtenerPorPersonaId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha de negocio abierta en <c>reg_fecha_operativa</c>, o <c>null</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>
    /// Calcula el siguiente correlativo libre dentro de <c>BEGIN IMMEDIATE</c> a partir de
    /// <c>COALESCE(MAX(rowid), 0) + 1</c> avanzando si el código <c>SOC-{n:D6}</c> ya existe.
    /// </summary>
    Task<long> CalcularSiguienteCorrelativo(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Indica si existe una política de retención documental en <c>aud_politica_retencion</c>.</summary>
    Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default);

    /// <summary>
    /// Consulta la configuración institucional y el vínculo común aplicable en <paramref name="fechaOperativa"/>
    /// (el solicitado explícitamente o el vínculo vigente a la fecha).
    /// </summary>
    Task<ContextoVinculoAdmision> ObtenerContextoVinculoAdmision(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        Guid? vinculoIdSolicitado,
        CancellationToken ct = default);

    /// <summary>
    /// Consulta si la persona cuenta con consulta de listas sin coincidencias vigentes y con una
    /// debida diligencia de contraparte en estado <c>CONFORME</c>.
    /// </summary>
    Task<EstadoCumplimientoPersona> ObtenerEstadoCumplimientoPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene el dignatario certificador solicitado o, si se omite, el dignatario vigente que
    /// corresponde en <c>gob_dignatario</c>.
    /// </summary>
    Task<ContextoDignatarioCertificador?> ObtenerDignatarioCertificador(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? dignatarioIdSolicitado,
        Guid actorUsuarioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Obtiene los datos del órgano y quórum de la resolución indicada en <c>gob_resolucion_organo</c>.</summary>
    Task<ContextoResolucionAdmision?> ObtenerResolucionAdmision(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Persiste el socio junto con su verificación de vínculo y su asiento histórico inicial.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Socio socio,
        CancellationToken ct = default);

    /// <summary>
    /// Consulta si el socio es dignatario en funciones, cuántos créditos vigentes garantiza y la
    /// regla institucional vigente de socio garante (<c>SCRUM-76</c>).
    /// </summary>
    Task<ContextoBajaSocio> ObtenerContextoBajaSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Cuenta el total de socios en estado <c>ACTIVO</c> (<c>MINIMO_SOCIOS</c>; <c>SCRUM-76</c>).</summary>
    Task<int> ContarSociosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Indica si existe un archivo digital archivado en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ArchivoDigitalExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>
    /// Actualiza <c>per_socio</c> con el estado de baja y agrega el registro inmutable en
    /// <c>per_socio_estado_hist</c> dentro de la misma unidad de trabajo (<c>SCRUM-76</c>).
    /// </summary>
    Task RegistrarBaja(
        ITransaccionUnidadDeTrabajo transaccion,
        Socio socio,
        HistorialEstadoSocio historialBaja,
        CancellationToken ct = default);
}
