using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;

/// <summary>
/// Puerto de persistencia de formularios de licitud de fondos en <c>pla_formulario_licitud</c>
/// (<c>SCRUM-84</c>, <c>ADR-035</c>).
/// </summary>
public interface IFormularioLicitudRepositorio
{
    /// <summary>Inserta un formulario de licitud inmediatamente después de <c>tes_transaccion</c> dentro de la misma unidad de trabajo.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        FormularioLicitud formulario,
        CancellationToken ct = default);

    /// <summary>Consulta el formulario de licitud asociado a una transacción, si existe.</summary>
    Task<FormularioLicitud?> ObtenerPorTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        CancellationToken ct = default);

    /// <summary>Consulta un formulario de licitud por su identificador.</summary>
    Task<FormularioLicitud?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid licitudId,
        CancellationToken ct = default);
}
