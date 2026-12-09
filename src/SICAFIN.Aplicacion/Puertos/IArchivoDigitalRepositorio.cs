using SICAFIN.Dominio.GestionDocumental;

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

    /// <summary>Obtiene los metadatos archivados de un respaldo digital por su identificador.</summary>
    Task<ArchivoDigital?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default);
}

/// <summary>
/// Puerto de almacenamiento binario inmutable de respaldos digitales vinculados a
/// <c>cmp_archivo_digital</c> (<c>SCRUM-40</c>).
/// </summary>
public interface IAlmacenArchivoDigital
{
    /// <summary>Guarda el contenido binario asociado al identificador del archivo.</summary>
    Task Guardar(Guid archivoId, ReadOnlyMemory<byte> contenido, CancellationToken ct = default);

    /// <summary>Lee el contenido binario almacenado, o <c>null</c> si no se encuentra disponible.</summary>
    Task<byte[]?> Leer(Guid archivoId, CancellationToken ct = default);

    /// <summary>Elimina un archivo aún no confirmado cuando revierte la transacción que lo creó.</summary>
    Task EliminarSiExiste(Guid archivoId, CancellationToken ct = default);
}
