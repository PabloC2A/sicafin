using System.Data;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos;

/// <summary>
/// Métricas nativas de persistencia publicadas mediante <see cref="Meter"/>
/// (<c>System.Diagnostics.Metrics</c>; U-01 CA-14).
/// </summary>
public static class MetricasPersistencia
{
    /// <summary>Nombre oficial del medidor de persistencia de SICAFIN.</summary>
    public const string NombreMedidor = "SICAFIN.Persistencia";

    private static readonly Meter Medidor = new(NombreMedidor, "1.0.0");

    /// <summary>Duración de espera para adquirir <c>BEGIN IMMEDIATE</c> en milisegundos.</summary>
    public static readonly Histogram<double> EsperaBeginImmediateMs =
        Medidor.CreateHistogram<double>("sicafin.bd.begin_immediate.espera_ms", "ms", "Tiempo de espera para adquirir BEGIN IMMEDIATE.");

    /// <summary>Duración de ejecución de la unidad de trabajo hasta su confirmación o reversión.</summary>
    public static readonly Histogram<double> EjecucionBeginImmediateMs =
        Medidor.CreateHistogram<double>("sicafin.bd.begin_immediate.ejecucion_ms", "ms", "Duración de ejecución de la transacción BEGIN IMMEDIATE.");

    /// <summary>Cantidad de comandos repetidos resueltos mediante idempotencia sin reescritura.</summary>
    public static readonly Counter<long> ComandosIdempotentesRepetidos =
        Medidor.CreateCounter<long>("sicafin.comandos.idempotentes.repetidos", "comandos", "Comandos repetidos atendidos por idempotencia.");

    /// <summary>Cantidad de rechazos de base de datos traducidos por código.</summary>
    public static readonly Counter<long> RechazosTraducidos =
        Medidor.CreateCounter<long>("sicafin.bd.rechazos", "rechazos", "Rechazos de SQLite traducidos a Error.");
}

/// <summary>
/// Traductor de respaldo de rechazos SQLite hasta que <c>SCRUM-81</c> incorpore el catálogo
/// completo de códigos <c>E-…</c> (U-01 CA-4). Nunca expone el texto crudo del motor al usuario.
/// </summary>
public sealed partial class TraductorErroresRespaldo : ITraductorErrores
{
    private readonly Action<string, int, string>? _registrarInterno;

    /// <summary>Crea el traductor de respaldo.</summary>
    /// <param name="registrarInterno">Sumidero opcional de diagnóstico interno (código estable, código SQLite, detalle).</param>
    public TraductorErroresRespaldo(Action<string, int, string>? registrarInterno = null)
    {
        _registrarInterno = registrarInterno;
    }

    /// <inheritdoc />
    public Error Traducir(Exception excepcion)
    {
        ArgumentNullException.ThrowIfNull(excepcion);

        if (excepcion is SqliteException sql)
        {
            return TraducirRechazoBase(sql.SqliteErrorCode, sql.Message);
        }

        _registrarInterno?.Invoke("E-DAT-000", -1, excepcion.GetType().Name);
        return Error.Tecnico("E-DAT-000", "No se pudo completar la operación en la base de datos.");
    }

    /// <inheritdoc />
    public Error TraducirRechazoBase(int codigoMotor, string mensajeMotor)
    {
        var texto = mensajeMotor ?? string.Empty;
        var coincidencia = CodigoAlInicio().Match(texto);
        var codigo = coincidencia.Success ? coincidencia.Value : codigoMotor is 5 or 6 ? "E-DAT-OCUPADO" : "E-DAT-000";

        _registrarInterno?.Invoke(codigo, codigoMotor, texto);

        if (codigoMotor is 5 or 6)
        {
            return Error.Tecnico("E-DAT-OCUPADO", "La base de datos está ocupada atendiendo otra operación; intente nuevamente.");
        }

        return Error.Funcional(
            codigo,
            "La operación fue rechazada por las reglas de integridad de la base de datos.");
    }

    [GeneratedRegex(@"^E-[A-Z0-9-]+", RegexOptions.CultureInvariant)]
    private static partial Regex CodigoAlInicio();
}

/// <summary>
/// Unidad de trabajo sobre conexión nueva sin pool (<c>Pooling=False</c>, <c>ADR-039</c>) y
/// transacción inmediata <c>BEGIN IMMEDIATE … COMMIT</c> (U-01 CA-4, CA-5, ADR-035).
/// </summary>
public sealed class UnidadDeTrabajo : IUnidadDeTrabajo
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    private readonly FabricaConexiones _fabrica;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;
    private readonly Action<string, string>? _registrarEvento;

    /// <summary>Inicializa la unidad de trabajo.</summary>
    public UnidadDeTrabajo(
        FabricaConexiones fabrica,
        ITraductorErrores traductorErrores,
        TimeProvider reloj,
        Action<string, string>? registrarEvento = null)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        ManejadoresDeTipo.Registrar();
        _fabrica = fabrica;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
        _registrarEvento = registrarEvento;
    }

    /// <inheritdoc />
    public async Task<ComandoProcesado?> YaProcesado(Guid comandoId, CancellationToken ct = default)
    {
        await using var conexion = _fabrica.Abrir();
        const string sql = """
            SELECT comando_id AS ComandoId,
                   operacion AS Operacion,
                   entidad_tabla AS EntidadTabla,
                   registro_id AS RegistroId,
                   resultado_json AS ResultadoJson,
                   sesion_usuario_id AS SesionUsuarioId,
                   procesado_en AS ProcesadoEnUtc
            FROM aud_comando_procesado
            WHERE comando_id = @comandoId;
            """;

        var comando = new CommandDefinition(sql, new { comandoId }, cancellationToken: ct);
        var existente = await conexion.QueryFirstOrDefaultAsync<ComandoProcesado>(comando).ConfigureAwait(false);
        if (existente is not null)
        {
            MetricasPersistencia.ComandosIdempotentesRepetidos.Add(1);
            _registrarEvento?.Invoke("Idempotencia", existente.Operacion);
        }

        return existente;
    }

    /// <inheritdoc />
    public async Task<Resultado<ComandoProcesado?>> YaProcesado(Guid comandoId, string operacionEsperada, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operacionEsperada);
        var existente = await YaProcesado(comandoId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Resultado<ComandoProcesado?>.Exito(null);
        }

        if (!string.Equals(existente.Operacion, operacionEsperada, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado para una operación distinta.");
        }

        return Resultado<ComandoProcesado?>.Exito(existente);
    }

    /// <inheritdoc />
    public async Task<ITransaccionUnidadDeTrabajo> Iniciar(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var conexion = _fabrica.Abrir();
        try
        {
            var inicioEspera = Stopwatch.GetTimestamp();
            var transaccion = conexion.BeginTransaction(deferred: false);
            MetricasPersistencia.EsperaBeginImmediateMs.Record(Stopwatch.GetElapsedTime(inicioEspera).TotalMilliseconds);
            return new TransaccionSqlite(conexion, transaccion, _traductorErrores, _reloj, _registrarEvento);
        }
        catch
        {
            await conexion.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task<Resultado<T>> EjecutarSecuencialTrasRechazo<T>(
        ITransaccionUnidadDeTrabajo transaccionRechazada,
        Func<ITransaccionUnidadDeTrabajo, Task<Resultado<T>>> registroSecuencial,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccionRechazada);
        ArgumentNullException.ThrowIfNull(registroSecuencial);

        // Con escritor único en SQLite, primero se revierte y cierra la transacción rechazada
        // antes de abrir una segunda conexión/transacción para guardar la evidencia (CA-4).
        await transaccionRechazada.Deshacer(ct).ConfigureAwait(false);
        await transaccionRechazada.DisposeAsync().ConfigureAwait(false);

        await using var segunda = await Iniciar(ct).ConfigureAwait(false);
        return await registroSecuencial(segunda).ConfigureAwait(false);
    }

    private sealed class TransaccionSqlite : ITransaccionUnidadDeTrabajo
    {
        private readonly SqliteConnection _conexion;
        private readonly SqliteTransaction _transaccion;
        private readonly ITraductorErrores _traductorErrores;
        private readonly TimeProvider _reloj;
        private readonly Action<string, string>? _registrarEvento;
        private readonly long _inicioEjecucion;
        private bool _finalizada;
        private bool _liberada;

        public TransaccionSqlite(
            SqliteConnection conexion,
            SqliteTransaction transaccion,
            ITraductorErrores traductorErrores,
            TimeProvider reloj,
            Action<string, string>? registrarEvento)
        {
            _conexion = conexion;
            _transaccion = transaccion;
            _traductorErrores = traductorErrores;
            _reloj = reloj;
            _registrarEvento = registrarEvento;
            _inicioEjecucion = Stopwatch.GetTimestamp();
        }

        public IDbConnection Conexion => _conexion;

        public IDbTransaction Transaccion => _transaccion;

        public async Task<Resultado<T>> Confirmar<T>(
            Guid comandoId,
            string operacion,
            string entidadTabla,
            string registroId,
            T resultado,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operacion);
            ArgumentException.ThrowIfNullOrWhiteSpace(entidadTabla);
            ArgumentException.ThrowIfNullOrWhiteSpace(registroId);
            ObjectDisposedException.ThrowIf(_liberada, this);

            try
            {
                var sesionTexto = await _conexion.ExecuteScalarAsync<string?>(
                    new CommandDefinition("SELECT ctx_sesion();", transaction: _transaccion, cancellationToken: ct)).ConfigureAwait(false);

                if (!Guid.TryParseExact(sesionTexto, "D", out var sesionId))
                {
                    await Deshacer(ct).ConfigureAwait(false);
                    var sinSesion = Error.Funcional("E-SEG-SESION", "No existe una sesión activa para confirmar la operación.");
                    MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", sinSesion.Codigo));
                    return sinSesion;
                }

                const string sqlInsert = """
                    INSERT INTO aud_comando_procesado (
                        comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, procesado_en
                    ) VALUES (
                        @comandoId, @operacion, @entidadTabla, @registroId, @resultadoJson, @sesionId, @procesadoEn
                    );
                    """;

                var resultadoJson = JsonSerializer.Serialize(resultado, OpcionesJson);
                var comando = new CommandDefinition(
                    sqlInsert,
                    new
                    {
                        comandoId,
                        operacion,
                        entidadTabla,
                        registroId,
                        resultadoJson,
                        sesionId,
                        procesadoEn = _reloj.GetUtcNow(),
                    },
                    _transaccion,
                    cancellationToken: ct);

                await _conexion.ExecuteAsync(comando).ConfigureAwait(false);
                await _transaccion.CommitAsync(ct).ConfigureAwait(false);
                MarcarFinalizada();
                return Resultado<T>.Exito(resultado);
            }
            catch (SqliteException ex)
            {
                await DeshacerSeguro().ConfigureAwait(false);
                var error = _traductorErrores.Traducir(ex);
                MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", error.Codigo));
                _registrarEvento?.Invoke("Rechazo", error.Codigo);
                return error;
            }
        }

        public async Task<Resultado> Confirmar(CancellationToken ct = default)
        {
            ObjectDisposedException.ThrowIf(_liberada, this);

            try
            {
                await _transaccion.CommitAsync(ct).ConfigureAwait(false);
                MarcarFinalizada();
                return Resultado.Exito();
            }
            catch (SqliteException ex)
            {
                await DeshacerSeguro().ConfigureAwait(false);
                var error = _traductorErrores.Traducir(ex);
                MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", error.Codigo));
                _registrarEvento?.Invoke("Rechazo", error.Codigo);
                return error;
            }
        }

        public async Task Deshacer(CancellationToken ct = default)
        {
            if (_finalizada || _liberada)
            {
                return;
            }

            await _transaccion.RollbackAsync(ct).ConfigureAwait(false);
            MarcarFinalizada();
        }

        public async ValueTask DisposeAsync()
        {
            if (_liberada)
            {
                return;
            }

            try
            {
                await DeshacerSeguro().ConfigureAwait(false);
            }
            finally
            {
                await _transaccion.DisposeAsync().ConfigureAwait(false);
                await _conexion.DisposeAsync().ConfigureAwait(false);
                _liberada = true;
            }
        }

        private async Task DeshacerSeguro()
        {
            if (_finalizada)
            {
                return;
            }

            try
            {
                await _transaccion.RollbackAsync().ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // La transacción ya fue completada o revertida por el motor.
            }
            finally
            {
                MarcarFinalizada();
            }
        }

        private void MarcarFinalizada()
        {
            if (!_finalizada)
            {
                _finalizada = true;
                MetricasPersistencia.EjecucionBeginImmediateMs.Record(
                    Stopwatch.GetElapsedTime(_inicioEjecucion).TotalMilliseconds);
            }
        }
    }
}
