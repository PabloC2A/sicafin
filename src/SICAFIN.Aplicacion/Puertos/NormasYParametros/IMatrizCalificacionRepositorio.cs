using SICAFIN.Dominio.CalificacionYProvisiones;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Puerto de persistencia para <see cref="MatrizCalificacion"/> (<c>cre_matriz_calificacion</c>; <c>SCRUM-96</c>).</summary>
public interface IMatrizCalificacionRepositorio
{
    Task<MatrizCalificacion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid matrizCalificacionId,
        CancellationToken ct = default);

    Task<MatrizCalificacion?> ObtenerAbierta(
        ITransaccionUnidadDeTrabajo tx,
        TipoActivoCalificacion tipoActivo,
        Guid? segmentoId,
        string categoria,
        CancellationToken ct = default);

    Task<IReadOnlyList<MatrizCalificacion>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        TipoActivoCalificacion? tipoActivo,
        Guid? segmentoId,
        bool soloVigentes,
        DateOnly fechaReferencia,
        CancellationToken ct = default);

    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        MatrizCalificacion matriz,
        CancellationToken ct = default);

    Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo tx,
        Guid matrizCalificacionId,
        DateOnly vigenteHasta,
        CancellationToken ct = default);

    Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default);

    Task<bool> ExisteArticuloVigente(
        ITransaccionUnidadDeTrabajo tx,
        Guid articuloId,
        CancellationToken ct = default);

    Task<bool> ExisteSegmentoCredito(
        ITransaccionUnidadDeTrabajo tx,
        Guid segmentoId,
        CancellationToken ct = default);

    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);
}
