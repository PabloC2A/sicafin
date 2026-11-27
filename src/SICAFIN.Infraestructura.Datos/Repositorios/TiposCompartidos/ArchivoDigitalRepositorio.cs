using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para respaldos digitales inmutables
/// (<c>cmp_archivo_digital</c>; SCRUM-40, ADR-035).
/// </summary>
public sealed class ArchivoDigitalRepositorio : IArchivoDigitalRepositorio
{
    private const string SqlInsertarArchivo = """
        INSERT INTO cmp_archivo_digital (
            archivo_id, nombre, tipo_documental, clasificacion, huella, tamano_bytes,
            registrado_en, registrado_por, politica_retencion_id, conservar_hasta
        ) VALUES (
            @archivoId, @nombre, @tipoDocumental, @clasificacion, @huella, @tamanoBytes,
            @registradoEnUtc, @registradoPor, @politicaRetencionId, @conservarHasta
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ArchivoDigitalRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ArchivoDigital archivo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(archivo);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarArchivo,
                new
                {
                    archivoId = archivo.ArchivoId,
                    nombre = archivo.Nombre,
                    tipoDocumental = archivo.TipoDocumentalComoTexto(),
                    clasificacion = archivo.ClasificacionComoTexto(),
                    huella = archivo.Huella,
                    tamanoBytes = archivo.TamanoBytes,
                    registradoEnUtc = archivo.RegistradoEnUtc,
                    registradoPor = archivo.RegistradoPor,
                    politicaRetencionId = archivo.PoliticaRetencionId,
                    conservarHasta = archivo.ConservarHasta,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }
}
