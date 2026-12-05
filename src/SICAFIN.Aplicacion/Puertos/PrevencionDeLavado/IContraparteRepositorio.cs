using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>Información mínima de la persona requerida para aplicar debida diligencia (<c>per_persona</c>).</summary>
public sealed record PersonaContraparteInfo(Guid PersonaId, bool? EsPep);

/// <summary>Versión vigente de una lista de control (<c>pla_lista_control</c>).</summary>
public sealed record ListaControlVigente(Guid ListaId, string Fuente, DateOnly FechaVersion);

/// <summary>Factor vigente de la matriz de riesgo (<c>pla_factor_riesgo</c>).</summary>
public sealed record FactorRiesgoVigente(
    Guid FactorId,
    string Dimension,
    string Descripcion,
    long PesoMillonesimas,
    int MetodologiaVersion);

/// <summary>Registro de formulario conozca a su contraparte (<c>pla_formulario_conozca</c>).</summary>
public sealed record FormularioConozcaRegistro(
    Guid FormularioId,
    Guid ContraparteId,
    string Tipo,
    string VersionFormato,
    string DatosJson,
    bool DeclaraConflictoInteres,
    DateTimeOffset FirmadoUtc,
    Guid? ArchivoId);

/// <summary>
/// Puerto de persistencia del agregado <see cref="Contraparte"/> y sus entidades de debida diligencia
/// (<c>pla_contraparte</c>, <c>pla_consulta_lista</c>, <c>pla_debida_diligencia</c>,
/// <c>pla_formulario_conozca</c>, <c>pla_declaracion_pep</c>, <c>pla_perfil_riesgo</c>,
/// <c>pla_perfil_riesgo_detalle</c>; <c>SCRUM-44</c>, <c>ADR-035</c>).
/// </summary>
public interface IContraparteRepositorio
{
    Task<PersonaContraparteInfo?> ObtenerPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    Task<Contraparte?> ObtenerPorPersonaYRol(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        string tipoRol,
        CancellationToken ct = default);

    Task<Contraparte?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid contraparteId,
        CancellationToken ct = default);

    Task InsertarContraparte(
        ITransaccionUnidadDeTrabajo transaccion,
        Contraparte contraparte,
        CancellationToken ct = default);

    Task ActualizarContraparte(
        ITransaccionUnidadDeTrabajo transaccion,
        Contraparte contraparte,
        CancellationToken ct = default);

    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default);

    Task<IReadOnlyList<ListaControlVigente>> ListarListasVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    Task InsertarConsultasListas(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ConsultaLista> consultas,
        CancellationToken ct = default);

    Task<DebidaDiligencia?> ObtenerDiligenciaPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid ddId,
        CancellationToken ct = default);

    Task InsertarDiligencia(
        ITransaccionUnidadDeTrabajo transaccion,
        DebidaDiligencia diligencia,
        CancellationToken ct = default);

    Task ActualizarDiligenciaEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        DebidaDiligencia diligencia,
        CancellationToken ct = default);

    Task InsertarFormularioConozca(
        ITransaccionUnidadDeTrabajo transaccion,
        FormularioConozcaRegistro formulario,
        CancellationToken ct = default);

    Task InsertarDeclaracionPep(
        ITransaccionUnidadDeTrabajo transaccion,
        DeclaracionPep declaracion,
        CancellationToken ct = default);

    Task<IReadOnlyList<FactorRiesgoVigente>> ListarFactoresPorMetodologia(
        ITransaccionUnidadDeTrabajo transaccion,
        int? metodologiaVersion,
        CancellationToken ct = default);

    Task InsertarPerfilRiesgo(
        ITransaccionUnidadDeTrabajo transaccion,
        PerfilRiesgo perfil,
        CancellationToken ct = default);
}
