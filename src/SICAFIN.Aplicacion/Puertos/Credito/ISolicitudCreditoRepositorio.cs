using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>Datos del socio y su persona necesarios para validar una nueva solicitud de crédito.</summary>
public sealed record DatosSocioParaSolicitud(
    Guid SocioId,
    string EstadoSocio,
    DateOnly FechaIngreso,
    DateOnly FechaNacimiento,
    string Genero,
    Dinero IngresoMensual,
    bool EsDignatarioVigente);

/// <summary>Resumen de la cartera crediticia vigente de un socio.</summary>
public sealed record ResumenCarteraSocio(
    Dinero SaldoCapitalVigente,
    int CantidadCreditosVigentes);

/// <summary>
/// Puerto de lectura y escritura de solicitudes de crédito y su catálogo de requisitos
/// (<c>cre_solicitud_credito</c>, <c>cre_producto_credito</c>, <c>cre_requisito_documental</c>;
/// ).
/// </summary>
public interface ISolicitudCreditoRepositorio
{
    /// <summary>Obtiene una solicitud de crédito por su identificador dentro de la transacción activa.</summary>
    Task<SolicitudCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva solicitud de crédito en <c>cre_solicitud_credito</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SolicitudCredito solicitud,
        CancellationToken ct = default);

    /// <summary>Obtiene los datos del socio, persona y condición de dignatario vigente a la fecha operativa.</summary>
    Task<DatosSocioParaSolicitud?> ObtenerDatosSocioParaSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>Obtiene el saldo vigente total y la cantidad de créditos vigentes del socio.</summary>
    Task<ResumenCarteraSocio> ObtenerResumenCarteraVigenteSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default);

    /// <summary>Obtiene el identificador de la versión del manual de crédito vigente a la fecha operativa (legado PLA).</summary>
    Task<Guid?> ObtenerVersionManualCreditoVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        CancellationToken ct = default);

    /// <summary>
    /// Obtiene el identificador de la versión vigente de política institucional de crédito (<c>doc_version_politica</c>)
    /// a la fecha operativa, sin depender de <c>pla_version_manual</c> ni de <c>gob_resolucion_organo</c>.
    /// </summary>
    Task<Guid?> ObtenerVersionPoliticaCreditoVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        CancellationToken ct = default) => Task.FromResult<Guid?>(null);

    /// <summary>Obtiene el total de activos del último balance contable registrado.</summary>
    Task<Dinero?> ObtenerActivosUltimoBalance(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Obtiene la cantidad de garantes requeridos por el producto de crédito, o <c>null</c> si no existe.</summary>
    Task<int?> ObtenerGarantesRequeridosProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Lista todos los requisitos documentales configurados para el producto indicado.</summary>
    Task<IReadOnlyList<RequisitoDocumental>> ListarRequisitosDocumentalesProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default);

    /// <summary>Obtiene un requisito documental por identificador dentro de la transacción activa.</summary>
    Task<RequisitoDocumental?> ObtenerRequisitoDocumentalPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoDocumentalId,
        CancellationToken ct = default);

    /// <summary>Actualiza exclusivamente el estado de la solicitud en <c>cre_solicitud_credito</c>.</summary>
    Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        EstadoSolicitudCredito nuevoEstado,
        CancellationToken ct = default);

    /// <summary>Actualiza la resolución adoptada y el estado final de la solicitud en <c>cre_solicitud_credito</c>.</summary>
    Task ActualizarResolucionYEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        Guid resolucionId,
        EstadoSolicitudCredito nuevoEstado,
        CancellationToken ct = default);

    /// <summary>Actualiza la autorización institucional externa y el estado final de la solicitud sin requerir <c>gob_*</c>.</summary>
    Task ActualizarAutorizacionExternaYEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        Guid autorizacionId,
        EstadoSolicitudCredito nuevoEstado,
        CancellationToken ct = default);
}
