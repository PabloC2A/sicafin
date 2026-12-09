using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.GestionDocumental;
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

    private const string SqlObtenerPorId = """
        SELECT archivo_id AS ArchivoId,
               nombre AS Nombre,
               tipo_documental AS TipoDocumental,
               clasificacion AS Clasificacion,
               huella AS Huella,
               tamano_bytes AS TamanoBytes,
               registrado_en AS RegistradoEnUtc,
               registrado_por AS RegistradoPor,
               politica_retencion_id AS PoliticaRetencionId,
               conservar_hasta AS ConservarHasta
        FROM cmp_archivo_digital
        WHERE archivo_id = @archivoId
        LIMIT 1;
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

    /// <inheritdoc />
    public async Task<ArchivoDigital?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaArchivoDigital>(
            transaccion,
            SqlObtenerPorId,
            new { archivoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipo = ArchivoDigital.ParsearTipoDocumental(fila.TipoDocumental);
        if (tipo.EsFallo)
        {
            throw new InvalidOperationException($"Tipo documental no reconocido en cmp_archivo_digital: {fila.TipoDocumental}");
        }

        var clasificacion = ArchivoDigital.ParsearClasificacion(fila.Clasificacion);
        if (clasificacion.EsFallo)
        {
            throw new InvalidOperationException($"Clasificación no reconocida en cmp_archivo_digital: {fila.Clasificacion}");
        }

        return ArchivoDigital.Reconstruir(
            fila.ArchivoId,
            fila.Nombre,
            tipo.Valor,
            clasificacion.Valor,
            fila.Huella,
            fila.TamanoBytes,
            fila.RegistradoEnUtc,
            fila.RegistradoPor,
            fila.PoliticaRetencionId,
            fila.ConservarHasta);
    }

    private sealed record FilaArchivoDigital(
        Guid ArchivoId,
        string Nombre,
        string TipoDocumental,
        string Clasificacion,
        string Huella,
        long TamanoBytes,
        DateTimeOffset RegistradoEnUtc,
        Guid RegistradoPor,
        Guid PoliticaRetencionId,
        DateOnly? ConservarHasta);
}

/// <summary>
/// Almacén local inmutable de archivos digitales identificados por su <see cref="ArchivoDigital.ArchivoId"/>
/// (<c>SCRUM-40</c>).
/// </summary>
public sealed class AlmacenArchivoDigitalLocal : IAlmacenArchivoDigital
{
    private readonly string _directorioRaiz;

    /// <summary>Inicializa el almacén local sobre el directorio configurado.</summary>
    public AlmacenArchivoDigitalLocal(string directorioRaiz)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directorioRaiz);
        _directorioRaiz = Path.GetFullPath(directorioRaiz);
    }

    /// <inheritdoc />
    public async Task Guardar(Guid archivoId, ReadOnlyMemory<byte> contenido, CancellationToken ct = default)
    {
        var rutaFinal = ObtenerRutaArchivo(archivoId);
        Directory.CreateDirectory(_directorioRaiz);

        var rutaTemporal = Path.Combine(_directorioRaiz, $"{archivoId:D}.{Guid.NewGuid():N}.tmp");
        try
        {
            await using (var flujo = new FileStream(
                rutaTemporal,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true))
            {
                await flujo.WriteAsync(contenido, ct).ConfigureAwait(false);
                await flujo.FlushAsync(ct).ConfigureAwait(false);
            }

            File.Move(rutaTemporal, rutaFinal, overwrite: false);
        }
        catch
        {
            if (File.Exists(rutaTemporal))
            {
                File.Delete(rutaTemporal);
            }

            throw;
        }
    }

    /// <inheritdoc />
    public async Task<byte[]?> Leer(Guid archivoId, CancellationToken ct = default)
    {
        var rutaFinal = ObtenerRutaArchivo(archivoId);
        if (!File.Exists(rutaFinal))
        {
            return null;
        }

        return await File.ReadAllBytesAsync(rutaFinal, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public Task EliminarSiExiste(Guid archivoId, CancellationToken ct = default)
    {
        if (archivoId == Guid.Empty)
        {
            return Task.CompletedTask;
        }

        var rutaFinal = ObtenerRutaArchivo(archivoId);
        if (File.Exists(rutaFinal))
        {
            File.Delete(rutaFinal);
        }

        return Task.CompletedTask;
    }

    private string ObtenerRutaArchivo(Guid archivoId)
    {
        if (archivoId == Guid.Empty)
        {
            throw new ArgumentException("El identificador del archivo digital no puede ser vacío.", nameof(archivoId));
        }

        return Path.Combine(_directorioRaiz, $"{archivoId:D}.bin");
    }
}
