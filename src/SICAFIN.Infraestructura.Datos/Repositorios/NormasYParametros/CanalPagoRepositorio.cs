using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.NormasYParametros;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="CanalPago"/> (<c>cre_canal_pago</c>) y
/// <see cref="OrdenImputacion"/> (<c>cre_orden_imputacion</c>; <c>SCRUM-65</c>, <c>ADR-035</c>).
/// </summary>
public sealed class CanalPagoRepositorio : ICanalPagoRepositorio
{
    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio de canales de pago y órdenes de imputación.</summary>
    public CanalPagoRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<bool> EsResolucionDeOrganoDirectivoCompetente(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM gob_resolucion_organo r
                JOIN gob_sesion s ON s.sesion_id = r.sesion_id
                JOIN gob_organo o ON o.organo_id = s.organo_id
                WHERE r.resolucion_id = @resolucionId
                  AND o.tipo = 'DIRECTIVO'
                  AND s.clase <> 'INFORMATIVA'
                  AND s.quorum = 1
                  AND (
                      (o.es_unipersonal = 1 AND s.socios_habilitados = 1 AND s.presentes = 1)
                      OR (o.es_unipersonal = 0 AND s.presentes * 2 > s.socios_habilitados)
                  )
                  AND (
                      (r.votos_favor * 2 > s.presentes AND r.votos_favor > r.votos_contra)
                      OR (
                          o.es_unipersonal = 0
                          AND r.votos_favor > 0
                          AND r.votos_favor = r.votos_contra
                          AND (r.votos_favor + 1) * 2 > s.presentes
                          AND EXISTS (
                              SELECT 1
                              FROM aud_comando_procesado cp
                              WHERE cp.operacion = 'ADOPTAR_RESOLUCION'
                                AND cp.entidad_tabla = 'gob_resolucion_organo'
                                AND cp.registro_id = r.resolucion_id
                                AND CASE
                                      WHEN json_valid(cp.resultado_json) = 1
                                      THEN json_extract(cp.resultado_json, '$.votoDirimentePresidente')
                                      ELSE 0
                                    END = 1
                          )
                      )
                  )
                  AND r.materia IN ('CREDITO', 'REGLAMENTO')
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { resolucionId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteProductoCredito(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cre_producto_credito
                WHERE producto_id = @productoId
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { productoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<DateOnly?> ObtenerFechaOperativaAbierta(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT fecha_negocio
            FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA'
            ORDER BY fecha_negocio DESC
            LIMIT 1;
            """;

        var fechaTexto = await transaccion.Conexion.QuerySingleOrDefaultAsync<string>(new CommandDefinition(
            sql,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return DateOnly.TryParseExact(fechaTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            ? fecha
            : null;
    }

    /// <inheritdoc />
    public async Task<CanalPago?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        const string sql = """
            SELECT canal_id AS CanalId,
                   codigo AS Codigo
            FROM cre_canal_pago
            WHERE UPPER(TRIM(codigo)) = UPPER(TRIM(@codigo))
            LIMIT 1;
            """;

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaCanal>(new CommandDefinition(
            sql,
            new { codigo },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var canal = CanalPago.Crear(fila.CanalId, fila.Codigo);
        return canal.EsExito
            ? canal.Valor
            : throw new InvalidOperationException(
                $"El registro de cre_canal_pago '{fila.CanalId:D}' viola las invariantes de dominio.");
    }

    /// <inheritdoc />
    public Task InsertarCanal(
        ITransaccionUnidadDeTrabajo transaccion,
        CanalPago canal,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(canal);

        const string sql = """
            INSERT INTO cre_canal_pago (canal_id, codigo)
            VALUES (@CanalId, @Codigo);
            """;

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { canal.CanalId, canal.Codigo },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task GuardarOrdenImputacion(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<OrdenImputacion> ordenes,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(ordenes);

        const string sql = """
            INSERT INTO cre_orden_imputacion (producto_id, canal_id, componente, orden)
            VALUES (@ProductoId, @CanalId, @Componente, @Orden)
            ON CONFLICT (producto_id, canal_id, componente)
            DO UPDATE SET orden = excluded.orden
            WHERE cre_orden_imputacion.orden <> excluded.orden;
            """;

        foreach (var posicion in ordenes)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    posicion.ProductoId,
                    posicion.CanalId,
                    Componente = ComponenteATexto(posicion.Componente),
                    posicion.Orden,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CanalConOrdenImputacionRegistro>> ListarCanalesConOrden(
        Guid? productoId = null,
        CancellationToken ct = default)
    {
        const string sql = """
            SELECT c.canal_id AS CanalId,
                   c.codigo AS Codigo,
                   oi.producto_id AS ProductoId,
                   oi.componente AS Componente,
                   oi.orden AS Orden
            FROM cre_canal_pago c
            LEFT JOIN cre_orden_imputacion oi
              ON oi.canal_id = c.canal_id
             AND (@productoId IS NULL OR oi.producto_id = @productoId)
            WHERE @productoId IS NULL OR oi.producto_id IS NOT NULL
            ORDER BY c.codigo ASC, oi.producto_id ASC, oi.orden ASC, oi.componente ASC;
            """;

        var filas = await _consultas.Consultar<FilaCanalConOrden>(
            sql,
            new { productoId },
            ct).ConfigureAwait(false);

        var canales = new List<CanalConOrdenImputacionRegistro>();
        foreach (var grupo in filas.GroupBy(static f => (f.CanalId, f.Codigo)))
        {
            var ordenes = grupo
                .Where(static f => f.ProductoId is not null && f.Componente is not null && f.Orden is not null)
                .Select(f => new PosicionImputacionRegistro(
                    f.ProductoId!.Value,
                    grupo.Key.CanalId,
                    TextoAComponente(f.Componente!),
                    checked((int)f.Orden!.Value)))
                .ToArray();

            canales.Add(new CanalConOrdenImputacionRegistro(grupo.Key.CanalId, grupo.Key.Codigo, ordenes));
        }

        return canales;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteUsuarioActivo(Guid usuarioId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM aud_usuario
                WHERE usuario_id = @usuarioId
                  AND estado = 'ACTIVO'
            );
            """;

        return await _consultas.ConsultarEscalar<int>(sql, new { usuarioId }, ct).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteSocioActivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM per_socio
                WHERE socio_id = @socioId
                  AND estado = 'ACTIVO'
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { socioId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM cmp_archivo_digital
                WHERE archivo_id = @archivoId
            );
            """;

        return await transaccion.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { archivoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    private static string ComponenteATexto(ComponentePago componente) => componente switch
    {
        ComponentePago.Mora => "MORA",
        ComponentePago.Interes => "INTERES",
        ComponentePago.Capital => "CAPITAL",
        _ => throw new ArgumentOutOfRangeException(nameof(componente), componente, "Componente de pago no soportado."),
    };

    private static ComponentePago TextoAComponente(string componente) => componente switch
    {
        "MORA" => ComponentePago.Mora,
        "INTERES" => ComponentePago.Interes,
        "CAPITAL" => ComponentePago.Capital,
        _ => throw new InvalidOperationException($"Componente de imputación no reconocido en la base de datos: '{componente}'."),
    };

    private sealed class FilaCanal
    {
        public Guid CanalId { get; init; }
        public string Codigo { get; init; } = string.Empty;
    }

    private sealed class FilaCanalConOrden
    {
        public Guid CanalId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public Guid? ProductoId { get; init; }
        public string? Componente { get; init; }
        public long? Orden { get; init; }
    }
}
