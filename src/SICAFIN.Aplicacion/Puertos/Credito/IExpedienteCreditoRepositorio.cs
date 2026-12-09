using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;

namespace SICAFIN.Aplicacion.Puertos.Credito;

/// <summary>
/// Puerto de persistencia para expedientes de crédito (<c>cre_expediente_credito</c>;
/// <c>SCRUM-68</c>, <c>ADR-035</c>).
/// </summary>
public interface IExpedienteCreditoRepositorio
{
    /// <summary>Obtiene el expediente asociado a una solicitud junto con sus documentos y requisitos.</summary>
    Task<ExpedienteCredito?> ObtenerPorSolicitudId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        IReadOnlyList<RequisitoDocumental> requisitosProducto,
        bool requiereGarante,
        CancellationToken ct = default);

    /// <summary>Inserta un expediente de crédito recién abierto en <c>cre_expediente_credito</c> (<c>SCRUM-67</c>).</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ExpedienteCredito expediente,
        CancellationToken ct = default);

    /// <summary>Actualiza el estado de completitud y la fecha de cierre del expediente en base de datos.</summary>
    Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        ExpedienteCredito expediente,
        CancellationToken ct = default);

    /// <summary>Verifica si existe la política de retención documental indicada en <c>aud_politica_retencion</c>.</summary>
    Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default);
}
