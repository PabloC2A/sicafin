using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;

namespace SICAFIN.Aplicacion.Puertos.NormasYParametros;

/// <summary>Posición de imputación persistida para un producto de crédito y un canal de pago.</summary>
/// <param name="ProductoId">Identificador del producto de crédito.</param>
/// <param name="CanalId">Identificador del canal de pago.</param>
/// <param name="Componente">Componente de crédito (<see cref="ComponentePago"/>).</param>
/// <param name="Orden">Posición no negativa dentro de la prelación.</param>
public sealed record PosicionImputacionRegistro(
    Guid ProductoId,
    Guid CanalId,
    ComponentePago Componente,
    int Orden);

/// <summary>Canal de pago con las posiciones de imputación vigentes configuradas por producto.</summary>
/// <param name="CanalId">Identificador persistente del canal de pago.</param>
/// <param name="Codigo">Código único del canal de pago.</param>
/// <param name="Ordenes">Posiciones de imputación vigentes ordenadas por producto y posición.</param>
public sealed record CanalConOrdenImputacionRegistro(
    Guid CanalId,
    string Codigo,
    IReadOnlyList<PosicionImputacionRegistro> Ordenes);

/// <summary>
/// Puerto de persistencia para <see cref="CanalPago"/> (<c>cre_canal_pago</c>) y
/// <see cref="OrdenImputacion"/> (<c>cre_orden_imputacion</c>; <c>SCRUM-65</c>, <c>ADR-035</c>).
/// </summary>
public interface ICanalPagoRepositorio
{
    /// <summary>
    /// Verifica que la resolución pertenezca a un <c>DIRECTIVO</c> competente en sesión no informativa,
    /// con cuórum acreditado, mayoría favorable o empate dirimido documentado y materia
    /// <c>CREDITO</c> o <c>REGLAMENTO</c>.
    /// </summary>
    Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe el producto de crédito en <c>cre_producto_credito</c>.</summary>
    Task<bool> ExisteProductoCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Obtiene la fecha de negocio abierta en <c>reg_fecha_operativa</c>, o <c>null</c> si no existe.</summary>
    Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Busca un canal de pago por código normalizado dentro de la transacción activa.</summary>
    Task<CanalPago?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo canal de pago en <c>cre_canal_pago</c>.</summary>
    Task InsertarCanal(
        ITransaccionUnidadDeTrabajo transaccion,
        CanalPago canal,
        CancellationToken ct = default);

    /// <summary>
    /// Inserta o actualiza las posiciones de imputación en <c>cre_orden_imputacion</c> sin eliminar filas
    /// (respeta el disparador <c>trg_cre_orden_imputacion__no_delete</c>).
    /// </summary>
    Task GuardarOrdenImputacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<OrdenImputacion> ordenes,
        CancellationToken ct = default);

    /// <summary>Lista en solo lectura los canales configurados con su orden de imputación vigente.</summary>
    Task<IReadOnlyList<CanalConOrdenImputacionRegistro>> ListarCanalesConOrden(
        Guid? productoId = null,
        CancellationToken ct = default);

    /// <summary>Verifica en solo lectura si el usuario existe y está en estado <c>ACTIVO</c>.</summary>
    Task<bool> ExisteUsuarioActivo(
        Guid usuarioId,
        CancellationToken ct = default);

    /// <summary>Verifica si el socio existe en <c>per_socio</c> en estado <c>ACTIVO</c>.</summary>
    Task<bool> ExisteSocioActivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe el respaldo documental en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);
}
