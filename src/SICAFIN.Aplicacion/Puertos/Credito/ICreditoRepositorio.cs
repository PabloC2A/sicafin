namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>
/// Puerto de persistencia del agregado de crédito concedido (<c>cre_credito</c>,
/// <c>cre_cuota_credito</c>, <c>cre_titulo_credito</c> y <c>cre_garante_credito</c>;
/// <c>SCRUM-72 / CU-D5.5</c>, <c>ADR-035</c>).
/// </summary>
public interface ICreditoRepositorio
{
    /// <summary>Indica si la solicitud ya generó un crédito concedido o vigente.</summary>
    Task<bool> ExisteCreditoParaSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);

    /// <summary>Indica si el número de operación ya está registrado en <c>cre_credito</c>.</summary>
    Task<bool> ExisteNumeroOperacion(
        ITransaccionUnidadDeTrabajo transaccion,
        string numeroOperacion,
        CancellationToken ct = default);

    /// <summary>Indica si la parroquia de destino existe en <c>reg_parroquia</c>.</summary>
    Task<bool> ExisteParroquia(
        ITransaccionUnidadDeTrabajo transaccion,
        string parroquiaId,
        CancellationToken ct = default);

    /// <summary>Indica si todos los socios garantes existen y se encuentran en estado <c>ACTIVO</c>.</summary>
    Task<bool> ExistenSociosActivos(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyCollection<Guid> socioIds,
        CancellationToken ct = default);

    /// <summary>Indica si el archivo digital referenciado existe en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>Obtiene un crédito por su identificador junto con cuotas, título y garantes.</summary>
    Task<SICAFIN.Dominio.Credito.Credito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid creditoId,
        CancellationToken ct = default);

    /// <summary>Obtiene el crédito concedido para la solicitud indicada, o <c>null</c> si aún no existe.</summary>
    Task<SICAFIN.Dominio.Credito.Credito?> ObtenerPorSolicitudId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default);

    /// <summary>Obtiene un crédito por su número de operación exacto, o <c>null</c> si no existe (<c>SCRUM-74</c>).</summary>
    Task<SICAFIN.Dominio.Credito.Credito?> ObtenerPorNumeroOperacion(
        ITransaccionUnidadDeTrabajo transaccion,
        string numeroOperacion,
        CancellationToken ct = default);

    /// <summary>Inserta el crédito concedido, su tabla de cuotas, su título en custodia y sus garantes.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SICAFIN.Dominio.Credito.Credito credito,
        CancellationToken ct = default);

    /// <summary>Actualiza estado, fecha de desembolso, tasa máxima aplicada y saldo de capital tras desembolsar (<c>SCRUM-73</c>).</summary>
    Task ActualizarEstadoDesembolso(
        ITransaccionUnidadDeTrabajo transaccion,
        SICAFIN.Dominio.Credito.Credito credito,
        CancellationToken ct = default);

    /// <summary>Actualiza el estado del crédito a <c>CANCELADO</c> tras su anulación sin desembolso (<c>SCRUM-73 CA-3</c>).</summary>
    Task ActualizarEstadoAnulado(
        ITransaccionUnidadDeTrabajo transaccion,
        SICAFIN.Dominio.Credito.Credito credito,
        CancellationToken ct = default);
}
