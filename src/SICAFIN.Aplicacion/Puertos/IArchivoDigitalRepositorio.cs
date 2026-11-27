using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Aplicacion.Puertos.TiposCompartidos;

/// <summary>
/// Puerto de persistencia inmutable para respaldos digitales (<c>cmp_archivo_digital</c>;
/// SCRUM-40, ADR-035).
/// </summary>
public interface IArchivoDigitalRepositorio
{
    /// <summary>Inserta un archivo digital respaldado dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ArchivoDigital archivo,
        CancellationToken ct = default);
}
