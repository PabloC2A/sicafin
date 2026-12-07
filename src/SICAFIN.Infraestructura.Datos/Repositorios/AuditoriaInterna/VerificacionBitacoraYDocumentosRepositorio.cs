using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;

/// <summary>
/// Repositorio de solo lectura con Dapper para verificación de integridad de bitácora, sellos y
/// documentos digitales (<c>SCRUM-118 / CU-D14.4</c>, <c>ADR-035</c>).
/// </summary>
public sealed class VerificacionBitacoraYDocumentosRepositorio : IVerificacionBitacoraYDocumentosRepositorio
{
    private const string SqlObtenerHashAnteriorBase = """
        SELECT hash_actual
        FROM aud_bitacora_auditoria
        WHERE evento_id < @primerEventoId
        ORDER BY evento_id DESC
        LIMIT 1;
        """;

    private const string SqlListarEventosCadena = """
        SELECT evento_id AS EventoId,
               fecha_hora_utc AS FechaHoraUtcTexto,
               tabla AS Tabla,
               registro_id AS RegistroId,
               accion AS Accion,
               valor_anterior AS ValorAnterior,
               valor_nuevo AS ValorNuevo,
               hash_anterior AS HashAnterior,
               hash_actual AS HashActual,
               sello_id AS SelloId
        FROM aud_bitacora_auditoria
        WHERE (@eventoDesde IS NULL OR evento_id >= @eventoDesde)
          AND (@eventoHasta IS NULL OR evento_id <= @eventoHasta)
        ORDER BY evento_id ASC;
        """;

    private const string SqlListarEventosCadenaRota = """
        SELECT evento_id
        FROM v_aud_cadena_rota
        ORDER BY evento_id ASC;
        """;

    private const string SqlListarSellos = """
        SELECT sello_id AS SelloId,
               fecha AS Fecha,
               evento_desde AS EventoDesde,
               evento_hasta AS EventoHasta,
               hash_raiz AS HashRaiz,
               archivo_id AS ArchivoId
        FROM aud_sello_bitacora
        WHERE (@eventoDesde IS NULL OR COALESCE(evento_hasta, evento_desde) >= @eventoDesde)
          AND (@eventoHasta IS NULL OR evento_desde <= @eventoHasta)
        ORDER BY evento_desde ASC, sello_id ASC;
        """;

    private const string ColumnasArchivo = """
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
        """;

    private const string SqlListarArchivosPorIds = $"""
        {ColumnasArchivo}
        WHERE archivo_id IN @ids
        ORDER BY registrado_en DESC, archivo_id ASC;
        """;

    private const string SqlListarMuestraArchivos = $"""
        {ColumnasArchivo}
        ORDER BY registrado_en DESC, archivo_id ASC
        LIMIT @limite;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public VerificacionBitacoraYDocumentosRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task<string?> ObtenerHashAnteriorBase(
        ITransaccionUnidadDeTrabajo transaccion,
        long primerEventoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return ConsultaSql.ConsultarUnoEnTransaccion<string>(
            transaccion,
            SqlObtenerHashAnteriorBase,
            new { primerEventoId },
            ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EventoBitacoraVerificable>> ListarEventosCadena(
        ITransaccionUnidadDeTrabajo transaccion,
        long? eventoDesde = null,
        long? eventoHasta = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaEventoVerificable>(
            transaccion,
            SqlListarEventosCadena,
            new { eventoDesde, eventoHasta },
            ct).ConfigureAwait(false);

        return filas.Select(static f => new EventoBitacoraVerificable(
            f.EventoId,
            f.FechaHoraUtcTexto,
            f.Tabla,
            f.RegistroId,
            f.Accion,
            f.ValorAnterior,
            f.ValorNuevo,
            f.HashAnterior,
            f.HashActual,
            f.SelloId)).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<long>> ListarEventosEnVistaCadenaRota(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<long>(
            transaccion,
            SqlListarEventosCadenaRota,
            parametros: null,
            ct).ConfigureAwait(false);

        return filas is long[] arreglo ? arreglo : filas.ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SelloBitacora>> ListarSellos(
        ITransaccionUnidadDeTrabajo transaccion,
        long? eventoDesde = null,
        long? eventoHasta = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaSello>(
            transaccion,
            SqlListarSellos,
            new { eventoDesde, eventoHasta },
            ct).ConfigureAwait(false);

        return filas.Select(static f => SelloBitacora.Reconstruir(
            f.SelloId,
            f.Fecha,
            f.EventoDesde,
            f.EventoHasta,
            f.HashRaiz,
            f.ArchivoId)).ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ArchivoDigital>> ListarArchivosPorIds(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<Guid> archivoIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(archivoIds);

        if (archivoIds.Count == 0)
        {
            return [];
        }

        var ids = archivoIds.Select(static id => id.ToString("D")).ToArray();
        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaArchivoDigital>(
            transaccion,
            SqlListarArchivosPorIds,
            new { ids },
            ct).ConfigureAwait(false);

        return MapearArchivos(filas);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ArchivoDigital>> ListarMuestraArchivos(
        ITransaccionUnidadDeTrabajo transaccion,
        int limite,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        if (limite <= 0)
        {
            return [];
        }

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaArchivoDigital>(
            transaccion,
            SqlListarMuestraArchivos,
            new { limite },
            ct).ConfigureAwait(false);

        return MapearArchivos(filas);
    }

    private static ArchivoDigital[] MapearArchivos(IReadOnlyList<FilaArchivoDigital> filas)
    {
        var resultado = new ArchivoDigital[filas.Count];
        for (var i = 0; i < filas.Count; i++)
        {
            var f = filas[i];
            var tipo = ArchivoDigital.ParsearTipoDocumental(f.TipoDocumental);
            if (tipo.EsFallo)
            {
                throw new InvalidOperationException($"Tipo documental no reconocido en cmp_archivo_digital: {f.TipoDocumental}");
            }

            var clasificacion = ArchivoDigital.ParsearClasificacion(f.Clasificacion);
            if (clasificacion.EsFallo)
            {
                throw new InvalidOperationException($"Clasificación no reconocida en cmp_archivo_digital: {f.Clasificacion}");
            }

            resultado[i] = ArchivoDigital.Reconstruir(
                f.ArchivoId,
                f.Nombre,
                tipo.Valor,
                clasificacion.Valor,
                f.Huella,
                f.TamanoBytes,
                f.RegistradoEnUtc,
                f.RegistradoPor,
                f.PoliticaRetencionId,
                f.ConservarHasta);
        }

        return resultado;
    }

    private sealed record FilaEventoVerificable(
        long EventoId,
        string FechaHoraUtcTexto,
        string Tabla,
        string RegistroId,
        string Accion,
        string? ValorAnterior,
        string? ValorNuevo,
        string? HashAnterior,
        string HashActual,
        Guid? SelloId);

    private sealed record FilaSello(
        Guid SelloId,
        DateOnly Fecha,
        long EventoDesde,
        long? EventoHasta,
        string HashRaiz,
        Guid? ArchivoId);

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
