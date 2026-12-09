using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ParametroNormativo"/>
/// (<c>reg_parametro_normativo</c>) y <see cref="ValidacionJerarquica"/>
/// (<c>reg_validacion_jerarquica</c>; <c>SCRUM-63</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ParametroNormativoRepositorio : IParametroNormativoRepositorio
{
    private const string SqlObtenerPorCodigo = """
        SELECT parametro_id AS ParametroId,
               articulo_id AS ArticuloId,
               codigo AS Codigo,
               valor AS Valor,
               unidad AS Unidad,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta,
               registrado_en AS RegistradoEn
        FROM reg_parametro_normativo
        WHERE UPPER(TRIM(codigo)) = UPPER(TRIM(@codigo))
        ORDER BY vigente_desde ASC, registrado_en ASC;
        """;

    private const string SqlObtenerPorId = """
        SELECT p.parametro_id AS ParametroId,
               p.articulo_id AS ArticuloId,
               p.codigo AS Codigo,
               p.valor AS Valor,
               p.unidad AS Unidad,
               p.vigente_desde AS VigenteDesde,
               p.vigente_hasta AS VigenteHasta,
               p.registrado_en AS RegistradoEn,
               n.norma_id AS NormaId,
               n.nivel_jerarquico AS NivelJerarquico,
               n.numero AS NumeroNorma
        FROM reg_parametro_normativo p
        JOIN reg_articulo_norma a ON a.articulo_id = p.articulo_id
        JOIN reg_norma n ON n.norma_id = a.norma_id
        WHERE p.parametro_id = @parametroId
        LIMIT 1;
        """;

    private const string SqlObtenerSuperiorParaCodigo = """
        SELECT p.parametro_id AS ParametroId,
               p.articulo_id AS ArticuloId,
               p.codigo AS Codigo,
               p.valor AS Valor,
               p.unidad AS Unidad,
               p.vigente_desde AS VigenteDesde,
               p.vigente_hasta AS VigenteHasta,
               p.registrado_en AS RegistradoEn,
               n.norma_id AS NormaId,
               n.nivel_jerarquico AS NivelJerarquico,
               n.numero AS NumeroNorma
        FROM reg_parametro_normativo p
        JOIN reg_articulo_norma a ON a.articulo_id = p.articulo_id
        JOIN reg_norma n ON n.norma_id = a.norma_id
        WHERE UPPER(TRIM(p.codigo)) = UPPER(TRIM(@codigo))
          AND n.nivel_jerarquico < @nivelJerarquicoInferior
          AND a.estado_vigencia <> 'DEROGADO'
        ORDER BY CASE WHEN p.vigente_hasta IS NULL THEN 0 ELSE 1 END ASC,
                 n.nivel_jerarquico ASC,
                 p.vigente_desde DESC
        LIMIT 1;
        """;

    private const string SqlObtenerArticuloConNorma = """
        SELECT a.articulo_id AS ArticuloId,
               a.norma_id AS NormaId,
               a.numero AS NumeroArticulo,
               a.estado_vigencia AS EstadoVigencia,
               a.fecha_derogacion AS FechaDerogacion,
               n.vigente_desde AS NormaVigenteDesde,
               n.vigente_hasta AS NormaVigenteHasta,
               n.nivel_jerarquico AS NivelJerarquico,
               n.tipo_norma AS TipoNorma,
               n.numero AS NumeroNorma
        FROM reg_articulo_norma a
        JOIN reg_norma n ON n.norma_id = a.norma_id
        WHERE a.articulo_id = @articuloId
        LIMIT 1;
        """;

    private const string SqlCerrarVigencia = """
        UPDATE reg_parametro_normativo
        SET vigente_hasta = @vigenteHasta
        WHERE parametro_id = @parametroId;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_parametro_normativo (
            parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta, registrado_en
        ) VALUES (
            @parametroId, @articuloId, @codigo, @valor, @unidad, @vigenteDesde, @vigenteHasta, @registradoEn
        );
        """;

    private const string SqlInsertarValidacion = """
        INSERT INTO reg_validacion_jerarquica (
            validacion_id, parametro_inferior_id, parametro_superior_id, sentido, resultado, fecha
        ) VALUES (
            @validacionId, @parametroInferiorId, @parametroSuperiorId, @sentido, @resultado, @fecha
        );
        """;

    private const string SqlListarParametros = """
        SELECT p.parametro_id AS ParametroId,
               p.articulo_id AS ArticuloId,
               p.codigo AS Codigo,
               p.valor AS Valor,
               p.unidad AS Unidad,
               p.vigente_desde AS VigenteDesde,
               p.vigente_hasta AS VigenteHasta,
               p.registrado_en AS RegistradoEn
        FROM reg_parametro_normativo p
        WHERE (@codigo IS NULL OR UPPER(TRIM(p.codigo)) = UPPER(TRIM(@codigo)))
          AND (
              @soloVigentes = 0
              OR (
                  p.vigente_desde <= COALESCE(@fechaConsulta, (SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') ORDER BY fecha_negocio DESC LIMIT 1))
                  AND (p.vigente_hasta IS NULL OR p.vigente_hasta >= COALESCE(@fechaConsulta, (SELECT fecha_negocio FROM reg_fecha_operativa WHERE estado IN ('ABIERTA', 'EN_CIERRE') ORDER BY fecha_negocio DESC LIMIT 1)))
              )
          )
        ORDER BY p.codigo ASC, p.vigente_desde DESC;
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public ParametroNormativoRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ParametroNormativo>> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var filas = await transaccion.Conexion.QueryAsync<FilaParametro>(new CommandDefinition(
            SqlObtenerPorCodigo,
            new { codigo },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(MaterializarParametro)];
    }

    /// <inheritdoc />
    public async Task<ParametroConNormaRegistro?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid parametroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaParametroConNorma>(new CommandDefinition(
            SqlObtenerPorId,
            new { parametroId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MaterializarConNorma(fila);
    }

    /// <inheritdoc />
    public async Task<ParametroConNormaRegistro?> ObtenerParametroSuperiorParaCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        int nivelJerarquicoInferior,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaParametroConNorma>(new CommandDefinition(
            SqlObtenerSuperiorParaCodigo,
            new { codigo, nivelJerarquicoInferior },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : MaterializarConNorma(fila);
    }

    /// <inheritdoc />
    public async Task<ArticuloNormaRegistro?> ObtenerArticuloConNorma(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid articuloId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaArticulo>(new CommandDefinition(
            SqlObtenerArticuloConNorma,
            new { articuloId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var estado = ParametroNormativo.ParsearEstadoArticulo(fila.EstadoVigencia);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado de vigencia de artículo no reconocido: '{fila.EstadoVigencia}'.");
        }

        return new ArticuloNormaRegistro(
            fila.ArticuloId,
            fila.NormaId,
            fila.NumeroArticulo,
            estado.Valor,
            fila.FechaDerogacion,
            fila.NormaVigenteDesde,
            fila.NormaVigenteHasta,
            checked((int)fila.NivelJerarquico),
            fila.TipoNorma,
            fila.NumeroNorma);
    }

    /// <inheritdoc />
    public Task CerrarVigencia(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid parametroId,
        DateOnly vigenteHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlCerrarVigencia,
            new { parametroId, vigenteHasta },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        ParametroNormativo parametro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(parametro);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                parametroId = parametro.ParametroId,
                articuloId = parametro.ArticuloId,
                codigo = parametro.Codigo,
                valor = parametro.Valor,
                unidad = parametro.Unidad,
                vigenteDesde = parametro.VigenteDesde,
                vigenteHasta = parametro.VigenteHasta,
                registradoEn = parametro.RegistradoEn,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarValidacionJerarquica(
        ITransaccionUnidadDeTrabajo transaccion,
        ValidacionJerarquica validacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(validacion);

        return transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarValidacion,
            new
            {
                validacionId = validacion.ValidacionId,
                parametroInferiorId = validacion.ParametroInferiorId,
                parametroSuperiorId = validacion.ParametroSuperiorId,
                sentido = ValidacionJerarquica.SentidoATexto(validacion.Sentido),
                resultado = ValidacionJerarquica.ResultadoATexto(validacion.ResultadoEvaluacion),
                fecha = validacion.Fecha,
            },
            transaccion.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task RegistrarValidacionContradictoriaEnBitacora(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid validacionId,
        string valorNuevoJson,
        string motivo,
        DateTimeOffset fechaUtc,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(valorNuevoJson);
        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        const string sqlUltimoHash = """
            SELECT hash_actual
            FROM aud_bitacora_auditoria
            ORDER BY evento_id DESC
            LIMIT 1;
            """;

        const string sqlPolitica = """
            SELECT politica_retencion_id
            FROM aud_politica_retencion
            ORDER BY politica_retencion_id ASC
            LIMIT 1;
            """;

        const string sqlInsertarBitacora = """
            INSERT INTO aud_bitacora_auditoria (
                sesion_usuario_id,
                politica_retencion_id,
                fecha_hora_utc,
                tabla,
                registro_id,
                accion,
                valor_anterior,
                valor_nuevo,
                motivo,
                hash_anterior,
                hash_actual
            ) VALUES (
                ctx_sesion(),
                @politicaRetencionId,
                @fechaHoraUtc,
                'reg_validacion_jerarquica',
                @registroId,
                'INSERT',
                NULL,
                @valorNuevo,
                @motivo,
                @hashAnterior,
                @hashActual
            );
            """;

        var hashAnterior = await transaccion.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            sqlUltimoHash,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var politicaRetencionId = await transaccion.Conexion.QuerySingleAsync<string>(new CommandDefinition(
            sqlPolitica,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var fechaHoraUtc = fechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var registroId = validacionId.ToString("D", CultureInfo.InvariantCulture);
        var cadena = string.Concat(
            hashAnterior ?? string.Empty,
            "|",
            fechaHoraUtc,
            "|reg_validacion_jerarquica|",
            registroId,
            "|INSERT||",
            valorNuevoJson);
        var hashActual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(cadena)));

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlInsertarBitacora,
            new
            {
                politicaRetencionId,
                fechaHoraUtc,
                registroId,
                valorNuevo = valorNuevoJson,
                motivo = motivo.Length <= 2000 ? motivo : motivo[..2000],
                hashAnterior,
                hashActual,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ParametroNormativo>> ListarParametros(
        string? codigo = null,
        bool soloVigentes = true,
        DateOnly? fechaConsulta = null,
        CancellationToken ct = default)
    {
        var filas = await _consultas.Consultar<FilaParametro>(
            SqlListarParametros,
            new
            {
                codigo = string.IsNullOrWhiteSpace(codigo) ? null : codigo.Trim(),
                soloVigentes = soloVigentes ? 1 : 0,
                fechaConsulta,
            },
            ct).ConfigureAwait(false);

        return [.. filas.Select(MaterializarParametro)];
    }

    private static ParametroNormativo MaterializarParametro(FilaParametro fila) =>
        ParametroNormativo.Rehidratar(
            fila.ParametroId,
            fila.ArticuloId,
            fila.Codigo,
            fila.Valor,
            fila.Unidad,
            fila.VigenteDesde,
            fila.VigenteHasta,
            fila.RegistradoEn);

    private static ParametroConNormaRegistro MaterializarConNorma(FilaParametroConNorma fila) =>
        new(
            ParametroNormativo.Rehidratar(
                fila.ParametroId,
                fila.ArticuloId,
                fila.Codigo,
                fila.Valor,
                fila.Unidad,
                fila.VigenteDesde,
                fila.VigenteHasta,
                fila.RegistradoEn),
            fila.NormaId,
            checked((int)fila.NivelJerarquico),
            fila.NumeroNorma);

    private sealed class FilaParametro
    {
        public Guid ParametroId { get; init; }
        public Guid ArticuloId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public long Valor { get; init; }
        public string Unidad { get; init; } = string.Empty;
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public DateTimeOffset RegistradoEn { get; init; }
    }

    private sealed class FilaParametroConNorma
    {
        public Guid ParametroId { get; init; }
        public Guid ArticuloId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public long Valor { get; init; }
        public string Unidad { get; init; } = string.Empty;
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
        public DateTimeOffset RegistradoEn { get; init; }
        public Guid NormaId { get; init; }
        public long NivelJerarquico { get; init; }
        public string NumeroNorma { get; init; } = string.Empty;
    }

    private sealed class FilaArticulo
    {
        public Guid ArticuloId { get; init; }
        public Guid NormaId { get; init; }
        public string NumeroArticulo { get; init; } = string.Empty;
        public string EstadoVigencia { get; init; } = string.Empty;
        public DateOnly? FechaDerogacion { get; init; }
        public DateOnly NormaVigenteDesde { get; init; }
        public DateOnly? NormaVigenteHasta { get; init; }
        public long NivelJerarquico { get; init; }
        public string TipoNorma { get; init; } = string.Empty;
        public string NumeroNorma { get; init; } = string.Empty;
    }
}
