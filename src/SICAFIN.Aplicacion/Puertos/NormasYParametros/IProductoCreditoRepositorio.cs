using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.CreditoYCobranza;
using SICAFIN.Dominio.OriginacionDeCredito;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>
/// Puerto de persistencia para <see cref="ProductoCredito"/> (<c>cmp_producto_financiero</c>,
/// <c>cre_producto_credito</c>, <c>cre_perfil_sujeto_credito</c>, <c>cre_orden_imputacion</c> y
/// <c>cre_requisito_documental</c>; <c>CU-D12.2</c>, <c>SCRUM-64</c>, <c>ADR-035</c>).
/// </summary>
public interface IProductoCreditoRepositorio
{
    /// <summary>
    /// Valida que la resolución pertenezca a un órgano <c>DIRECTIVO</c> competente en sesión no
    /// informativa, con cuórum estructural acreditado (<c>SEPS-2025-0148</c> Arts. 30, 31 y 35) y
    /// materia <c>CREDITO</c>, <c>REGLAMENTO</c> o <c>TASAS</c>.
    /// </summary>
    Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha operativa abierta vigente en <c>reg_fecha_operativa</c>.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default);

    /// <summary>Verifica si ya existe un producto financiero registrado con el código indicado.</summary>
    Task<bool> ExisteCodigoProducto(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Obtiene un producto de crédito completo con sus perfiles, imputaciones, requisitos y evaluación.</summary>
    Task<ProductoCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Lista los productos de crédito registrados.</summary>
    Task<IReadOnlyList<ProductoCredito>> ListarCredito(
        ITransaccionUnidadDeTrabajo tx,
        bool soloActivos = false,
        CancellationToken ct = default);

    /// <summary>Inserta la cabecera <c>cmp_producto_financiero</c> (<c>EN_EVALUACION</c>) y <c>cre_producto_credito</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ProductoCredito producto,
        CancellationToken ct = default);

    /// <summary>Registra la evaluación previa de riesgo PLA/FT del producto.</summary>
    Task InsertarEvaluacionRiesgo(
        ITransaccionUnidadDeTrabajo tx,
        EvaluacionRiesgoProducto evaluacion,
        CancellationToken ct = default);

    /// <summary>Asigna <c>evaluacion_riesgo_id</c> en <c>cmp_producto_financiero</c> sin activar.</summary>
    Task AsignarEvaluacionRiesgo(
        ITransaccionUnidadDeTrabajo tx,
        Guid productoId,
        Guid evaluacionRiesgoId,
        CancellationToken ct = default);

    /// <summary>Actualiza estado, resolución vigente, evaluación y cierre opcional en <c>cmp_producto_financiero</c> y <c>cre_producto_credito</c>.</summary>
    Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo tx,
        ProductoCredito producto,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador del canal de pago por su código normalizado, o <c>null</c>.</summary>
    Task<Guid?> ObtenerCanalIdPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigoCanal,
        CancellationToken ct = default);

    /// <summary>Inserta un canal de pago nuevo en <c>cre_canal_pago</c>.</summary>
    Task InsertarCanal(
        ITransaccionUnidadDeTrabajo tx,
        CanalPago canal,
        CancellationToken ct = default);

    /// <summary>Obtiene los códigos de los canales indicados para proyectar DTOs.</summary>
    Task<IReadOnlyDictionary<Guid, string>> ObtenerCodigosCanales(
        ITransaccionUnidadDeTrabajo tx,
        IEnumerable<Guid> canalIds,
        CancellationToken ct = default);

    /// <summary>Inserta los perfiles de sujeto elegibles en <c>cre_perfil_sujeto_credito</c>.</summary>
    Task InsertarPerfilesSujeto(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<PerfilSujetoCredito> perfiles,
        CancellationToken ct = default);

    /// <summary>Inserta el orden de imputación por canal en <c>cre_orden_imputacion</c>.</summary>
    Task InsertarOrdenesImputacion(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<OrdenImputacion> ordenes,
        CancellationToken ct = default);

    /// <summary>Inserta los requisitos documentales del producto en <c>cre_requisito_documental</c>.</summary>
    Task InsertarRequisitosDocumentales(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyList<RequisitoDocumental> requisitos,
        CancellationToken ct = default);
}
