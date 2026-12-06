using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Aplicacion.Puertos.Gobierno;

/// <summary>
/// Puerto de persistencia transaccional para oficiales de cumplimiento (<c>pla_oficial_cumplimiento</c>;
/// <c>SCRUM-106 / CU-D4.1</c> Flujo 3a, <c>ADR-035</c>).
/// </summary>
public interface IOficialCumplimientoRepositorio
{
    /// <summary>Obtiene el oficial de cumplimiento vigente (<c>fecha_separacion IS NULL</c>), si existe.</summary>
    Task<OficialCumplimiento?> ObtenerVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default);

    /// <summary>Obtiene un oficial de cumplimiento por su identificador.</summary>
    Task<OficialCumplimiento?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid oficialId,
        CancellationToken ct = default);

    /// <summary>Obtiene el oficial de cumplimiento vigente asociado a la persona indicada, si existe.</summary>
    Task<OficialCumplimiento?> ObtenerVigentePorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene la contraparte activa (<c>hasta IS NULL</c>) asociada a la persona indicada.</summary>
    Task<Guid?> ObtenerContraparteActivaPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Verifica si existe un archivo digital en <c>cmp_archivo_digital</c>.</summary>
    Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva designación en <c>pla_oficial_cumplimiento</c>.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        OficialCumplimiento oficial,
        CancellationToken ct = default);

    /// <summary>Actualiza la separación y constancias de salida de un oficial de cumplimiento.</summary>
    Task ActualizarSeparacion(
        ITransaccionUnidadDeTrabajo transaccion,
        OficialCumplimiento oficial,
        CancellationToken ct = default);
}
