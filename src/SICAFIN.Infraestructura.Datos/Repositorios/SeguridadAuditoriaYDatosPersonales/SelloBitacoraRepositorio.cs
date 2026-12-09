using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="SelloBitacora"/> (<c>aud_sello_bitacora</c>;
/// <c>SCRUM-61</c>, <c>ADR-035</c>).
/// </summary>
public sealed class SelloBitacoraRepositorio : ISelloBitacoraRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO aud_sello_bitacora (
            sello_id, fecha, evento_desde, evento_hasta, hash_raiz, archivo_id
        ) VALUES (
            @selloId, @fecha, @eventoDesde, @eventoHasta, @hashRaiz, @archivoId
        );
        """;

    private const string SqlAdjuntarArchivo = """
        UPDATE aud_sello_bitacora
        SET archivo_id = @archivoId
        WHERE sello_id = @selloId;
        """;

    private const string SqlObtenerPorId = """
        SELECT sello_id AS SelloId,
               fecha AS Fecha,
               evento_desde AS EventoDesde,
               evento_hasta AS EventoHasta,
               hash_raiz AS HashRaiz,
               archivo_id AS ArchivoId
        FROM aud_sello_bitacora
        WHERE sello_id = @selloId
        LIMIT 1;
        """;

    private const string SqlUsuarioPuedeConsultar = """
        SELECT EXISTS (
            SELECT 1
            FROM aud_usuario_rol ur
            JOIN aud_rol r ON r.rol_id = ur.rol_id
            LEFT JOIN aud_rol_permiso rp ON rp.rol_id = ur.rol_id AND rp.permiso = @permiso
            WHERE ur.usuario_id = @usuarioId
              AND COALESCE(
                  (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                  ur.desde
              ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31')
              AND (r.nombre = 'AUDITOR' OR rp.permiso IS NOT NULL)
        );
        """;

    private const string SqlListarResumenes = """
        SELECT s.sello_id AS SelloId,
               s.fecha AS Fecha,
               s.evento_desde AS EventoDesde,
               s.evento_hasta AS EventoHasta,
               s.hash_raiz AS HashRaiz,
               s.archivo_id AS ComprobanteArchivoId,
               a.nombre AS ComprobanteNombre,
               a.huella AS ComprobanteHuellaSha256,
               a.tamano_bytes AS ComprobanteTamanoBytes,
               a.registrado_en AS EmitidoEnUtc
        FROM aud_sello_bitacora s
        LEFT JOIN cmp_archivo_digital a ON a.archivo_id = s.archivo_id
        WHERE (@fecha IS NULL OR s.fecha = @fecha)
        ORDER BY s.fecha DESC, s.evento_desde DESC
        LIMIT 500;
        """;

    private readonly ConsultaSql? _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SelloBitacoraRepositorio(ConsultaSql? consultas = null)
    {
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SelloBitacora sello,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(sello);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    selloId = sello.SelloId,
                    fecha = sello.Fecha,
                    eventoDesde = sello.EventoDesde,
                    eventoHasta = sello.EventoHasta,
                    hashRaiz = sello.HashRaiz,
                    archivoId = sello.ArchivoId,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task AdjuntarArchivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid selloId,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlAdjuntarArchivo,
                new { selloId, archivoId },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<SelloBitacora?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid selloId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSello>(
            transaccion,
            SqlObtenerPorId,
            new { selloId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : SelloBitacora.Reconstruir(
                fila.SelloId,
                fila.Fecha,
                fila.EventoDesde,
                fila.EventoHasta,
                fila.HashRaiz,
                fila.ArchivoId);
    }

    /// <inheritdoc />
    public async Task<bool> UsuarioPuedeConsultar(
        Guid usuarioId,
        string permisoSellarBitacora,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permisoSellarBitacora);
        if (_consultas is null)
        {
            throw new InvalidOperationException("Se requiere ConsultaSql para verificar permisos de consulta.");
        }

        var autorizado = await _consultas.ConsultarEscalar<long>(
            SqlUsuarioPuedeConsultar,
            new { usuarioId, permiso = permisoSellarBitacora },
            ct).ConfigureAwait(false);

        return autorizado == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SelloBitacoraResumen>> ListarResumenes(
        DateOnly? fecha = null,
        CancellationToken ct = default)
    {
        if (_consultas is null)
        {
            throw new InvalidOperationException("Se requiere ConsultaSql para consultar sellos registrados.");
        }

        return await _consultas.Consultar<SelloBitacoraResumen>(
            SqlListarResumenes,
            new { fecha },
            ct).ConfigureAwait(false);
    }

    private sealed record FilaSello(
        Guid SelloId,
        DateOnly Fecha,
        long EventoDesde,
        long? EventoHasta,
        string HashRaiz,
        Guid? ArchivoId);
}
