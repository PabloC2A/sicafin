using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Dominio.Regulacion;


namespace SICAFIN.Aplicacion.Puertos.ProcesosProgramados;

/// <summary>Registro de historial de grupo de la caja (<c>reg_historial_grupo</c>).</summary>
public sealed record HistorialGrupoEntrada(
    Guid InstitucionId,
    DateOnly FechaCorte,
    Guid GrupoId,
    long ActivosTotalesCentavos,
    string? SegmentoSfps,
    Guid? AsientoCierreId);

/// <summary>Evaluación de cumplimiento a persistir en <c>reg_evaluacion_cumplimiento</c>.</summary>
public sealed record EvaluacionCumplimientoEntrada(
    Guid EvaluacionId,
    Guid ReglaId,
    Guid? TransaccionId,
    DateOnly FechaCorte,
    long ValorMedido,
    long ValorLimite,
    string Resultado);

/// <summary>Regla vigente junto al código y valor vigente de su parámetro normativo.</summary>
public sealed record ReglaCumplimientoConParametro(
    ReglaCumplimiento Regla,
    string CodigoParametro,
    long ValorLimiteVigente);

/// <summary>Puerto de persistencia SQLite/Dapper para los procesos programados de <c>D15</c>.</summary>
public interface IProcesosProgramadosRepositorio
{
    /// <summary>Lista las cuentas de ahorro en estado <c>ACTIVA</c> para evaluación de inactividad (<c>SCRUM-143</c>).</summary>
    Task<IReadOnlyList<CuentaAhorro>> ListarCuentasActivasParaInactivacion(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Actualiza el estado de una cuenta de ahorro (<c>SCRUM-143</c>).</summary>
    Task ActualizarEstadoCuentaAhorro(
        ITransaccionUnidadDeTrabajo tx,
        Guid cuentaAhorroId,
        string estado,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de la institución configurada en <c>reg_institucion</c> (<c>SCRUM-115</c>).</summary>
    Task<Guid?> ObtenerInstitucionUnicaId(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Lista todos los grupos de caja configurados en <c>reg_grupo_caja</c> (<c>SCRUM-115</c>).</summary>
    Task<IReadOnlyList<GrupoCaja>> ListarGruposCaja(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Calcula los activos totales contables (cuentas 1%) al corte (<c>SCRUM-115</c>, <c>SCRUM-117</c>).</summary>
    Task<long> CalcularActivosTotalesAlCorte(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Registra o actualiza el corte en <c>reg_historial_grupo</c> (<c>SCRUM-115</c>).</summary>
    Task RegistrarHistorialGrupo(
        ITransaccionUnidadDeTrabajo tx,
        HistorialGrupoEntrada entrada,
        CancellationToken ct = default);

    /// <summary>Obtiene la primera señal de alerta PLA disponible para registrar la alerta de tope de activos (<c>SCRUM-115</c>).</summary>
    Task<Guid?> ObtenerSenalAlertaParaTopeActivos(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Lista las reglas de cumplimiento aplicables al grupo vigente y momento, junto al valor vigente de su parámetro (<c>SCRUM-117</c>).</summary>
    Task<IReadOnlyList<ReglaCumplimientoConParametro>> ListarReglasParaEvaluacion(
        ITransaccionUnidadDeTrabajo tx,
        Guid? grupoVigenteId,
        string? momento,
        DateOnly fechaCorte,
        CancellationToken ct = default);

    /// <summary>Inserta una evaluación inmutable en <c>reg_evaluacion_cumplimiento</c> (<c>SCRUM-117</c>).</summary>
    Task InsertarEvaluacionCumplimiento(
        ITransaccionUnidadDeTrabajo tx,
        EvaluacionCumplimientoEntrada entrada,
        CancellationToken ct = default);

    /// <summary>Obtiene un usuario activo con rol Representante Legal o Administrador para asignar alertas de cumplimiento (<c>SCRUM-117</c>).</summary>
    Task<Guid?> ObtenerResponsableCumplimientoActivo(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);
}
