using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>
/// Puerto de persistencia para los asientos contables emitidos durante el cierre y apertura de ejercicio
/// (<c>con_asiento_contable</c>, <c>SCRUM-114</c>).
/// </summary>
public interface IAsientoCierreRepositorio
{
    /// <summary>Genera el siguiente número consecutivo de asiento contable.</summary>
    Task<string> GenerarSiguienteNumeroAsiento(
        ITransaccionUnidadDeTrabajo tx,
        DateOnly fecha,
        CancellationToken ct = default);

    /// <summary>Inserta la cabecera del asiento en estado <c>BORRADOR</c> y sus partidas en <c>con_asiento_detalle</c>.</summary>
    Task InsertarBorradorYDetalles(
        ITransaccionUnidadDeTrabajo tx,
        AsientoContable asiento,
        CancellationToken ct = default);

    /// <summary>Marca el asiento como <c>APROBADO</c> registrando el aprobador.</summary>
    Task Aprobar(
        ITransaccionUnidadDeTrabajo tx,
        Guid asientoId,
        Guid aprobadoPor,
        CancellationToken ct = default);
}
