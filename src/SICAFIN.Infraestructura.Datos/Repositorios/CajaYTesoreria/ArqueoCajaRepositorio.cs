using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaYTesoreria;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.CajaYTesoreria;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ArqueoCaja"/> y su detalle por denominación
/// (<c>tes_arqueo_caja</c>, <c>tes_arqueo_detalle</c>; <c>SCRUM-48</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ArqueoCajaRepositorio : IArqueoCajaRepositorio
{
    private const string SqlInsertarArqueo = """
        INSERT INTO tes_arqueo_caja (
            arqueo_id, caja_id, turno_id, tipo, fecha_hora,
            total_sistema, total_fisico, diferencia, resultado,
            realizado_por, testigo_id, archivo_id, asiento_id, justificacion
        ) VALUES (
            @arqueoId, @cajaId, @turnoId, @tipo, @fechaHora,
            @totalSistema, @totalFisico, @diferencia, @resultado,
            @realizadoPor, @testigoId, @archivoId, @asientoId, @justificacion
        );
        """;

    private const string SqlInsertarDetalle = """
        INSERT INTO tes_arqueo_detalle (arqueo_id, denominacion, cantidad)
        VALUES (@arqueoId, @denominacion, @cantidad);
        """;

    private const string SqlObtenerPorId = """
        SELECT arqueo_id AS ArqueoId,
               caja_id AS CajaId,
               turno_id AS TurnoId,
               tipo AS Tipo,
               fecha_hora AS FechaHora,
               total_sistema AS TotalSistema,
               total_fisico AS TotalFisico,
               diferencia AS Diferencia,
               resultado AS Resultado,
               realizado_por AS RealizadoPor,
               testigo_id AS TestigoId,
               archivo_id AS ArchivoId,
               asiento_id AS AsientoId,
               justificacion AS Justificacion
        FROM tes_arqueo_caja
        WHERE arqueo_id = @arqueoId
        LIMIT 1;
        """;

    private const string SqlListarDetalles = """
        SELECT denominacion AS Denominacion,
               cantidad AS Cantidad
        FROM tes_arqueo_detalle
        WHERE arqueo_id = @arqueoId
        ORDER BY denominacion DESC;
        """;

    private const string SqlPoliticaRetencionExiste = """
        SELECT 1
        FROM aud_politica_retencion
        WHERE politica_retencion_id = @politicaRetencionId
        LIMIT 1;
        """;

    private const string SqlUltimoHashBitacora = """
        SELECT hash_actual
        FROM aud_bitacora_auditoria
        ORDER BY evento_id DESC
        LIMIT 1;
        """;

    private const string SqlPoliticaBitacora = """
        SELECT politica_retencion_id
        FROM aud_politica_retencion
        WHERE tipo_registro = 'BITACORA' AND soporte = 'DIGITAL'
        ORDER BY politica_retencion_id ASC
        LIMIT 1;
        """;

    private const string SqlPoliticaAlternativa = """
        SELECT politica_retencion_id
        FROM aud_politica_retencion
        ORDER BY politica_retencion_id ASC
        LIMIT 1;
        """;

    private const string SqlInsertarBitacora = """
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
            'tes_arqueo_caja',
            @registroId,
            'INSERT',
            NULL,
            @valorNuevo,
            @motivo,
            @hashAnterior,
            @hashActual
        );
        """;

    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public ArqueoCajaRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task Insertar(ITransaccionUnidadDeTrabajo transaccion, ArqueoCaja arqueo, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(arqueo);

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarArqueo,
            new
            {
                arqueoId = arqueo.ArqueoId,
                cajaId = arqueo.CajaId,
                turnoId = arqueo.TurnoId,
                tipo = arqueo.TipoComoTexto(),
                fechaHora = arqueo.FechaHoraUtc,
                totalSistema = arqueo.TotalSistema,
                totalFisico = arqueo.TotalFisico,
                diferencia = arqueo.Diferencia,
                resultado = arqueo.ResultadoComoTexto(),
                realizadoPor = arqueo.RealizadoPor,
                testigoId = arqueo.TestigoId,
                archivoId = arqueo.ArchivoId,
                asientoId = arqueo.AsientoId,
                justificacion = arqueo.Justificacion,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        foreach (var detalle in arqueo.Detalles)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarDetalle,
                new
                {
                    arqueoId = arqueo.ArqueoId,
                    denominacion = detalle.Denominacion,
                    cantidad = (long)detalle.Cantidad,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    public async Task<ArqueoCaja?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid arqueoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaArqueo>(
            transaccion,
            SqlObtenerPorId,
            new { arqueoId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipo = ArqueoCaja.ParsearTipo(fila.Tipo);
        var resultado = ArqueoCaja.ParsearResultado(fila.Resultado);
        if (tipo.EsFallo || resultado.EsFallo)
        {
            throw new InvalidOperationException("Registro en tes_arqueo_caja contiene enumeraciones no válidas.");
        }

        var detalles = await ConsultaSql.ConsultarEnTransaccion<FilaDetalle>(
            transaccion,
            SqlListarDetalles,
            new { arqueoId },
            ct).ConfigureAwait(false);

        return ArqueoCaja.Reconstruir(
            fila.ArqueoId,
            fila.CajaId,
            fila.TurnoId,
            tipo.Valor,
            fila.FechaHora,
            fila.TotalSistema,
            fila.TotalFisico,
            fila.Diferencia,
            resultado.Valor,
            EstadoArqueo.Cerrado,
            fila.RealizadoPor,
            fila.TestigoId,
            fila.ArchivoId,
            fila.AsientoId,
            fila.Justificacion,
            detalles.Select(d => new DetalleArqueo(d.Denominacion, checked((int)d.Cantidad))));
    }

    /// <inheritdoc />
    public async Task<bool> PoliticaRetencionExiste(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaRetencionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<int?>(
            transaccion,
            SqlPoliticaRetencionExiste,
            new { politicaRetencionId },
            ct).ConfigureAwait(false);

        return existe.HasValue;
    }

    /// <inheritdoc />
    public async Task RegistrarExcepcionSinTestigoEnBitacora(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid arqueoId,
        Guid usuarioId,
        DateOnly fechaOperativa,
        DateTimeOffset fechaHoraUtc,
        string justificacion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentException.ThrowIfNullOrWhiteSpace(justificacion);

        var hashAnterior = await transaccion.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            SqlUltimoHashBitacora,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        var politicaRetencionId = await transaccion.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
            SqlPoliticaBitacora,
            transaction: transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false)
            ?? await transaccion.Conexion.QuerySingleAsync<string>(new CommandDefinition(
                SqlPoliticaAlternativa,
                transaction: transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var fechaUtcTexto = fechaHoraUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
        var registroId = arqueoId.ToString("D", CultureInfo.InvariantCulture);
        var motivoLimpio = justificacion.Trim();
        if (motivoLimpio.Length > ArqueoCaja.LongitudMaximaJustificacion)
        {
            motivoLimpio = motivoLimpio[..ArqueoCaja.LongitudMaximaJustificacion];
        }

        var valorNuevoJson = JsonSerializer.Serialize(new
        {
            excepcion = "R-05_SIN_TESTIGO_ARQUEO",
            arqueo_id = registroId,
            usuario_id = usuarioId.ToString("D", CultureInfo.InvariantCulture),
            fecha_operativa = fechaOperativa.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            fecha_hora_utc = fechaUtcTexto,
            justificacion = motivoLimpio,
        });

        var cadena = string.Concat(
            hashAnterior ?? string.Empty,
            "|",
            fechaUtcTexto,
            "|tes_arqueo_caja|",
            registroId,
            "|INSERT||",
            valorNuevoJson);
        var hashActual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(cadena)));

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertarBitacora,
            new
            {
                politicaRetencionId,
                fechaHoraUtc = fechaUtcTexto,
                registroId,
                valorNuevo = valorNuevoJson,
                motivo = motivoLimpio,
                hashAnterior,
                hashActual,
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task VincularAsiento(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid arqueoId,
        Guid asientoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        const string sql = """
            UPDATE tes_arqueo_caja
            SET asiento_id = @asientoId
            WHERE arqueo_id = @arqueoId;
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new { arqueoId, asientoId },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed record FilaArqueo(
        Guid ArqueoId,
        Guid CajaId,
        Guid? TurnoId,
        string Tipo,
        DateTimeOffset FechaHora,
        Dinero TotalSistema,
        Dinero TotalFisico,
        Dinero Diferencia,
        string Resultado,
        Guid RealizadoPor,
        Guid? TestigoId,
        Guid? ArchivoId,
        Guid? AsientoId,
        string? Justificacion);

    private sealed record FilaDetalle(Dinero Denominacion, long Cantidad);
}
