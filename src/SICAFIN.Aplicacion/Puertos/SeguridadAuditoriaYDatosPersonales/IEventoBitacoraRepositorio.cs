using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Puerto de lectura y sellado único de eventos en <c>aud_bitacora_auditoria</c> y verificación de
/// <c>v_aud_cadena_rota</c> (<c>SCRUM-61</c>, <c>ADR-035</c>).
/// </summary>
public interface IEventoBitacoraRepositorio
{
    /// <summary>Verifica dentro de la transacción activa que <c>v_aud_cadena_rota</c> esté vacía.</summary>
    Task<bool> CadenaEstaIntegra(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Lista en orden ascendente de <c>evento_id</c> los eventos de la fecha UTC indicada.</summary>
    Task<IReadOnlyList<EventoBitacora>> ListarPorFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Lista en orden ascendente de <c>evento_id</c> los eventos en el rango inclusivo indicado.</summary>
    Task<IReadOnlyList<EventoBitacora>> ListarPorRango(
        ITransaccionUnidadDeTrabajo transaccion,
        long eventoDesde,
        long eventoHasta,
        CancellationToken ct = default);

    /// <summary>Asigna de forma inmutable <paramref name="selloId"/> a los eventos sellados.</summary>
    Task AsignarSello(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid selloId,
        IReadOnlyList<EventoBitacora> eventos,
        CancellationToken ct = default);
}
