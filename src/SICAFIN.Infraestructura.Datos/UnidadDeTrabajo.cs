using System.Data;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos;

/// <summary>
/// Métricas nativas de persistencia publicadas mediante <see cref="Meter"/>
/// (<c>System.Diagnostics.Metrics</c>).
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
/// Traductor de respaldo de rechazos SQLite hasta que incorpore el catálogo
/// completo de códigos <c>E-…</c>. Nunca expone el texto crudo del motor al usuario.
/// </summary>
public sealed partial class TraductorErroresRespaldo : ITraductorErrores
{
    private readonly Action<string, int, string>? _registrarInterno;
    private readonly Action<string, int, string, Exception?>? _registrarConExcepcion;

    /// <summary>Crea el traductor de respaldo.</summary>
    /// <param name="registrarInterno">Sumidero opcional de diagnóstico interno (código estable, código SQLite, detalle).</param>
    /// <param name="registrarConExcepcion">Sumidero opcional que recibe además la excepción original.</param>
    public TraductorErroresRespaldo(
        Action<string, int, string>? registrarInterno = null,
        Action<string, int, string, Exception?>? registrarConExcepcion = null)
    {
        _registrarInterno = registrarInterno;
        _registrarConExcepcion = registrarConExcepcion;
    }

    /// <inheritdoc />
    public Error Traducir(Exception excepcion)
    {
        ArgumentNullException.ThrowIfNull(excepcion);

        var sql = BuscarSqliteException(excepcion);
        if (sql is not null)
        {
            return TraducirRechazoBaseInterno(sql.SqliteErrorCode, sql.Message, excepcion);
        }

        RegistrarDiagnostico("E-DAT-000", -1, excepcion.ToString(), excepcion);
        return Error.Tecnico("E-DAT-000", "No se pudo completar la operación en la base de datos.");
    }

    /// <inheritdoc />
    public Error TraducirRechazoBase(int codigoMotor, string mensajeMotor) =>
        TraducirRechazoBaseInterno(codigoMotor, mensajeMotor, excepcion: null);

    private Error TraducirRechazoBaseInterno(int codigoMotor, string mensajeMotor, Exception? excepcion)
    {
        var texto = mensajeMotor ?? string.Empty;
        var detalle = string.IsNullOrWhiteSpace(texto) ? $"SQLite Error {codigoMotor}" : texto;
        if (codigoMotor is 5 or 6)
        {
            RegistrarDiagnostico("E-DAT-OCUPADO", codigoMotor, detalle, excepcion);
            return Error.Tecnico("E-DAT-OCUPADO", "La base de datos está ocupada atendiendo otra operación; intente nuevamente.");
        }

        // Microsoft.Data.Sqlite envuelve los mensajes de RAISE(...) así: "SQLite Error 19: 'E-XXX-001: ...'."
        var coincidencia = CodigoDeRechazo().Match(texto);
        if (coincidencia.Success || codigoMotor == 19)
        {
            var codigo = coincidencia.Success ? coincidencia.Groups[1].Value : "E-DAT-000";
            RegistrarDiagnostico(codigo, codigoMotor, detalle, excepcion);
            return Error.Funcional(
                codigo,
                "La operación fue rechazada por las reglas de integridad de la base de datos.");
        }

        RegistrarDiagnostico("E-DAT-MOTOR", codigoMotor, detalle, excepcion);
        return Error.Tecnico(
            "E-DAT-MOTOR",
            "No se pudo completar la operación por un error técnico del motor de base de datos.");
    }

    private void RegistrarDiagnostico(string codigo, int codigoMotor, string detalle, Exception? excepcion)
    {
        _registrarInterno?.Invoke(codigo, codigoMotor, detalle);
        _registrarConExcepcion?.Invoke(codigo, codigoMotor, detalle, excepcion);
    }

    private static SqliteException? BuscarSqliteException(Exception excepcion)
    {
        for (var actual = excepcion; actual is not null; actual = actual.InnerException)
        {
            if (actual is SqliteException sql)
            {
                return sql;
            }
        }

        return null;
    }

    [GeneratedRegex(@"(?:^|:\s*')(E-[A-Z0-9-]+)", RegexOptions.CultureInvariant)]
    private static partial Regex CodigoDeRechazo();
}

/// <summary>
/// Unidad de trabajo sobre conexión nueva sin pool (<c>Pooling=False</c>) y
/// transacción inmediata <c>BEGIN IMMEDIATE … COMMIT</c>.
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
        var existente = await BuscarComandoProcesado(conexion, transaccion: null, comandoId, ct).ConfigureAwait(false);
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
        await using var conexion = _fabrica.Abrir();
        var existente = await BuscarComandoProcesado(conexion, transaccion: null, comandoId, ct).ConfigureAwait(false);
        if (existente is null)
        {
            return Resultado<ComandoProcesado?>.Exito(null);
        }

        var usuarioActual = await ObtenerUsuarioActual(conexion, transaccion: null, ct).ConfigureAwait(false);
        if (usuarioActual is not { } actor || !CoincideComando(existente, actor, operacionEsperada, entidadTablaEsperada: null))
        {
            MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", "E-COM-IDEMPOTENCIA-CONFLICTO"));
            return Error.Funcional(
                "E-COM-IDEMPOTENCIA-CONFLICTO",
                "El identificador del comando ya fue utilizado por otro usuario o para una operación distinta.");
        }

        MetricasPersistencia.ComandosIdempotentesRepetidos.Add(1);
        _registrarEvento?.Invoke("Idempotencia", existente.Operacion);
        return Resultado<ComandoProcesado?>.Exito(existente);
    }

    /// <summary>
    /// Abre una conexión nueva sin pool e inicia una transacción <c>BEGIN IMMEDIATE</c>.
    /// La espera del bloqueo SQLite (<c>busy_timeout</c> de 5 s) ocurre de forma síncrona dentro
    /// del proveedor sin cancelar a mitad de espera; su comportamiento bajo contención se evalúa
    /// bajo carga concurrente sostenida.
    /// </summary>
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
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<T>>> registroSecuencial,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccionRechazada);
        ArgumentNullException.ThrowIfNull(registroSecuencial);

        // Con escritor único en SQLite, primero se revierte y cierra la transacción rechazada
        // antes de abrir una segunda conexión/transacción para guardar la evidencia.
        // Ambos pasos y el delegado de evidencia usan CancellationToken.None para que una
        // cancelación del cliente tras el rechazo no aborte la reversión ni la persistencia obligatoria.
        _ = ct;
        try
        {
            await transaccionRechazada.Deshacer(CancellationToken.None).ConfigureAwait(false);
        }
        finally
        {
            await transaccionRechazada.DisposeAsync().ConfigureAwait(false);
        }

        await using var segunda = await Iniciar(CancellationToken.None).ConfigureAwait(false);
        return await registroSecuencial(segunda, CancellationToken.None).ConfigureAwait(false);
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

        public async Task<Resultado<ComandoProcesado?>> YaProcesado(
            Guid comandoId,
            string operacionEsperada,
            string? entidadTablaEsperada = null,
            CancellationToken ct = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(operacionEsperada);
            ObjectDisposedException.ThrowIf(_liberada, this);

            var existente = await BuscarComandoProcesado(_conexion, _transaccion, comandoId, ct).ConfigureAwait(false);
            if (existente is null)
            {
                return Resultado<ComandoProcesado?>.Exito(null);
            }

            var usuarioActual = await ObtenerUsuarioActual(_conexion, _transaccion, ct).ConfigureAwait(false);
            if (usuarioActual is not { } actor || !CoincideComando(existente, actor, operacionEsperada, entidadTablaEsperada))
            {
                MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", "E-COM-IDEMPOTENCIA-CONFLICTO"));
                _registrarEvento?.Invoke("Rechazo", "E-COM-IDEMPOTENCIA-CONFLICTO");
                return Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado por otro usuario o para una operación distinta.");
            }

            MetricasPersistencia.ComandosIdempotentesRepetidos.Add(1);
            _registrarEvento?.Invoke("Idempotencia", existente.Operacion);
            return Resultado<ComandoProcesado?>.Exito(existente);
        }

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

            var sesionIdCaptura = Guid.Empty;
            var actorCaptura = Guid.Empty;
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

                sesionIdCaptura = sesionId;
                var usuarioActual = await ObtenerUsuarioActual(_conexion, _transaccion, ct).ConfigureAwait(false);
                if (usuarioActual is not { } actor)
                {
                    await Deshacer(ct).ConfigureAwait(false);
                    var sesionDesconocida = Error.Funcional("E-SEG-SESION", "La sesión activa no corresponde a un usuario válido.");
                    MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", sesionDesconocida.Codigo));
                    return sesionDesconocida;
                }

                actorCaptura = actor;

                // Verificación atómica dentro de BEGIN IMMEDIATE ante reintentos concurrentes que superaron
                // la lectura previa: si ya existe en aud_comando_procesado, revierte las escrituras
                // duplicadas de esta transacción y devuelve el resultado original o rechaza si hay conflicto.
                var previo = await BuscarComandoProcesado(_conexion, _transaccion, comandoId, ct).ConfigureAwait(false);
                if (previo is not null)
                {
                    await Deshacer(ct).ConfigureAwait(false);
                    if (CoincideComando(previo, actor, operacion, entidadTabla))
                    {
                        MetricasPersistencia.ComandosIdempotentesRepetidos.Add(1);
                        _registrarEvento?.Invoke("Idempotencia", previo.Operacion);
                        return Resultado<T>.Exito(previo.Como<T>());
                    }

                    var conflicto = Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue utilizado por otro usuario o para una operación distinta.");
                    MetricasPersistencia.RechazosTraducidos.Add(1, new KeyValuePair<string, object?>("codigo", conflicto.Codigo));
                    _registrarEvento?.Invoke("Rechazo", conflicto.Codigo);
                    return conflicto;
                }

                const string sqlInsert = """
                    INSERT INTO aud_comando_procesado (
                        comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, procesado_en
                    ) VALUES (
                        @comandoId, @operacion, @entidadTabla, @registroId, @resultadoJson, @sesionId, @procesadoEn
                    );
                    """;

                var resultadoJson = JsonSerializer.Serialize(resultado, OpcionesJson);
                var procesadoEn = _reloj.GetUtcNow();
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
                        procesadoEn,
                    },
                    _transaccion,
                    cancellationToken: ct);

                await _conexion.ExecuteAsync(comando).ConfigureAwait(false);
                await RegistrarEventoOperacionTransversalAsync(
                    comandoId,
                    sesionId,
                    actor,
                    procesadoEn,
                    operacion,
                    entidadTabla,
                    registroId,
                    ct).ConfigureAwait(false);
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
                await RegistrarEventoRechazoTransversalAsync(
                    comandoId,
                    sesionIdCaptura,
                    actorCaptura,
                    _reloj.GetUtcNow(),
                    operacion,
                    entidadTabla,
                    registroId,
                    error,
                    ct).ConfigureAwait(false);
                return error;
            }
        }

        private async Task RegistrarEventoOperacionTransversalAsync(
            Guid comandoId,
            Guid sesionId,
            Guid usuarioId,
            DateTimeOffset procesadoEn,
            string operacion,
            string entidadTabla,
            string registroId,
            CancellationToken ct)
        {
            const string sqlInsertEvento = """
                INSERT INTO aud_evento_operacion (
                    evento_operacion_id, sesion_usuario_id, usuario_id, comando_id,
                    fecha_hora_utc, modulo, operacion, entidad, recurso_id, resultado,
                    asiento_id, comprobante_codigo, detalle_resumen
                )
                SELECT
                    @eventoId, @sesionId, @usuarioId, @comandoId,
                    @fechaHoraUtc, @modulo, @operacion, @entidad, @recursoId, @resultado,
                    @asientoId, @comprobanteCodigo, @detalleResumen
                WHERE NOT EXISTS (
                    SELECT 1 FROM aud_evento_operacion WHERE comando_id = @comandoId
                );
                """;

            var modulo = ResolverModuloDesdeEntidad(entidadTabla);
            var operacionAcotada = Acotar(operacion, 120);
            var entidadAcotada = Acotar(entidadTabla, 80);
            var recursoAcotado = Acotar(string.IsNullOrWhiteSpace(registroId) ? comandoId.ToString("D") : registroId, 80);
            var resultado = EsOperacionDeReversoOAnulacion(operacionAcotada) ? "REVERTIDO" : "EXITO";
            var (asientoId, comprobanteCodigo) = await ResolverReferenciasContablesAsync(
                entidadAcotada,
                recursoAcotado,
                ct).ConfigureAwait(false);

            try
            {
                await _conexion.ExecuteAsync(new CommandDefinition(
                    sqlInsertEvento,
                    new
                    {
                        eventoId = Guid.CreateVersion7(),
                        sesionId,
                        usuarioId,
                        comandoId,
                        fechaHoraUtc = procesadoEn,
                        modulo,
                        operacion = operacionAcotada,
                        entidad = entidadAcotada,
                        recursoId = recursoAcotado,
                        resultado,
                        asientoId,
                        comprobanteCodigo,
                        detalleResumen = $"Operación {operacionAcotada} ({resultado}) confirmada sobre {entidadAcotada}.",
                    },
                    _transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
            }
            catch (SqliteException ex) when (ex.SqliteErrorCode == 1
                && ex.Message.Contains("no such table: aud_evento_operacion", StringComparison.OrdinalIgnoreCase))
            {
                var versionEsquema = await _conexion.ExecuteScalarAsync<int>(
                    new CommandDefinition("PRAGMA user_version;", transaction: _transaccion, cancellationToken: ct))
                    .ConfigureAwait(false);
                if (versionEsquema >= 13)
                {
                    throw new InvalidOperationException(
                        $"Infraestructura de auditoría incompleta en esquema v{versionEsquema}: falta la tabla obligatoria 'aud_evento_operacion'.",
                        ex);
                }
            }
        }

        private async Task<(string? AsientoId, string? ComprobanteCodigo)> ResolverReferenciasContablesAsync(
            string entidadTabla,
            string recursoId,
            CancellationToken ct)
        {
            if (!Guid.TryParse(recursoId, out _))
            {
                return (null, null);
            }

            try
            {
                if (string.Equals(entidadTabla, "tes_transaccion", StringComparison.OrdinalIgnoreCase))
                {
                    var fila = await _conexion.QuerySingleOrDefaultAsync<(string? AsientoId, string? Comprobante)>(
                        new CommandDefinition(
                            "SELECT asiento_id AS AsientoId, comprobante AS Comprobante FROM tes_transaccion WHERE transaccion_id = @id LIMIT 1;",
                            new { id = recursoId },
                            _transaccion,
                            cancellationToken: ct)).ConfigureAwait(false);
                    return (fila.AsientoId, string.IsNullOrWhiteSpace(fila.Comprobante) ? null : Acotar(fila.Comprobante, 80));
                }

                if (string.Equals(entidadTabla, "con_asiento_contable", StringComparison.OrdinalIgnoreCase))
                {
                    var existe = await _conexion.ExecuteScalarAsync<string?>(
                        new CommandDefinition(
                            "SELECT asiento_id FROM con_asiento_contable WHERE asiento_id = @id LIMIT 1;",
                            new { id = recursoId },
                            _transaccion,
                            cancellationToken: ct)).ConfigureAwait(false);
                    return (existe, null);
                }
            }
            catch (SqliteException)
            {
                // Best-effort: nunca interrumpir la confirmación principal por enriquecimiento opcional.
            }

            return (null, null);
        }

        private async Task RegistrarEventoRechazoTransversalAsync(
            Guid comandoId,
            Guid sesionId,
            Guid usuarioId,
            DateTimeOffset procesadoEn,
            string operacion,
            string entidadTabla,
            string registroId,
            Error error,
            CancellationToken ct)
        {
            if (sesionId == Guid.Empty || usuarioId == Guid.Empty)
            {
                return;
            }

            try
            {
                await using var txRechazo = await _conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
                var modulo = ResolverModuloDesdeEntidad(entidadTabla);
                var operacionAcotada = Acotar(operacion, 120);
                var entidadAcotada = Acotar(entidadTabla, 80);
                var recursoAcotado = Acotar(string.IsNullOrWhiteSpace(registroId) ? comandoId.ToString("D") : registroId, 80);
                var motivo = Acotar($"{error.Codigo}: {error.Mensaje}", 500);

                await _conexion.ExecuteAsync(new CommandDefinition(
                    """
                    INSERT INTO aud_evento_operacion (
                        evento_operacion_id, sesion_usuario_id, usuario_id, comando_id,
                        fecha_hora_utc, modulo, operacion, entidad, recurso_id, resultado, motivo, detalle_resumen
                    )
                    SELECT
                        @eventoId, @sesionId, @usuarioId, @comandoId,
                        @fechaHoraUtc, @modulo, @operacion, @entidad, @recursoId, 'RECHAZADO', @motivo, @detalleResumen
                    WHERE NOT EXISTS (
                        SELECT 1 FROM aud_evento_operacion WHERE comando_id = @comandoId
                    );
                    """,
                    new
                    {
                        eventoId = Guid.CreateVersion7(),
                        sesionId,
                        usuarioId,
                        comandoId,
                        fechaHoraUtc = procesadoEn,
                        modulo,
                        operacion = operacionAcotada,
                        entidad = entidadAcotada,
                        recursoId = recursoAcotado,
                        motivo,
                        detalleResumen = Acotar($"Operación {operacionAcotada} rechazada ({error.Codigo}).", 2000),
                    },
                    txRechazo,
                    cancellationToken: ct)).ConfigureAwait(false);
                await txRechazo.CommitAsync(ct).ConfigureAwait(false);
            }
            catch (SqliteException)
            {
                // Best-effort: nunca enmascarar el error original traducido.
            }
        }

        private static bool EsOperacionDeReversoOAnulacion(string operacion) =>
            operacion.Contains("Revertir", StringComparison.OrdinalIgnoreCase)
            || operacion.Contains("Reverso", StringComparison.OrdinalIgnoreCase)
            || operacion.Contains("Anular", StringComparison.OrdinalIgnoreCase);

        private static string ResolverModuloDesdeEntidad(string entidadTabla)
        {
            if (string.IsNullOrWhiteSpace(entidadTabla))
            {
                return "OPERACION";
            }

            var prefijo = entidadTabla.Trim().Split('_', 2)[0].ToUpperInvariant();
            return prefijo switch
            {
                "CRE" => "CREDITO",
                "AHO" => "AHORRO",
                "CON" => "CONTABILIDAD",
                "CAJ" => "CAJA_OPERATIVA",
                "PER" => "PERSONAS_SOCIOS",
                "TES" => "TESORERIA",
                "APR" => "APORTACIONES",
                "FON" => "FONDOS",
                "COB" => "COBRANZA",
                "GAR" => "GARANTIAS",
                "AUD" => "CONTROL_ACCESO",
                "CFG" => "CONFIGURACION",
                "DOC" => "GESTION_DOCUMENTAL",
                "AUT" => "AUTORIZACIONES",
                "NOM" => "NOMINA",
                "PRE" => "PRESUPUESTO",
                "PLA" => "CUMPLIMIENTO",
                "CMP" => "PRODUCTOS",
                "GOB" => "GOBIERNO",
                "REP" => "REPORTES",
                _ => "OPERACION",
            };
        }

        private static string Acotar(string valor, int longitudMaxima)
        {
            var limpio = string.IsNullOrWhiteSpace(valor) ? "-" : valor.Trim();
            return limpio.Length <= longitudMaxima ? limpio : limpio[..longitudMaxima];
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

    private static Task<ComandoProcesado?> BuscarComandoProcesado(
        SqliteConnection conexion,
        SqliteTransaction? transaccion,
        Guid comandoId,
        CancellationToken ct)
    {
        const string sql = """
            SELECT c.comando_id AS ComandoId,
                   c.operacion AS Operacion,
                   c.entidad_tabla AS EntidadTabla,
                   c.registro_id AS RegistroId,
                   c.resultado_json AS ResultadoJson,
                   c.sesion_usuario_id AS SesionUsuarioId,
                   s.usuario_id AS UsuarioId,
                   c.procesado_en AS ProcesadoEnUtc
            FROM aud_comando_procesado c
            JOIN aud_sesion_usuario s ON s.sesion_usuario_id = c.sesion_usuario_id
            WHERE c.comando_id = @comandoId;
            """;

        return conexion.QueryFirstOrDefaultAsync<ComandoProcesado>(
            new CommandDefinition(sql, new { comandoId }, transaccion, cancellationToken: ct));
    }

    private static Task<Guid?> ObtenerUsuarioActual(
        SqliteConnection conexion,
        SqliteTransaction? transaccion,
        CancellationToken ct)
    {
        const string sql = """
            SELECT usuario_id
            FROM aud_sesion_usuario
            WHERE sesion_usuario_id = ctx_sesion()
            LIMIT 1;
            """;

        return conexion.QueryFirstOrDefaultAsync<Guid?>(
            new CommandDefinition(sql, transaction: transaccion, cancellationToken: ct));
    }

    private static bool CoincideComando(
        ComandoProcesado existente,
        Guid usuarioActual,
        string operacionEsperada,
        string? entidadTablaEsperada)
    {
        if (existente.UsuarioId != usuarioActual)
        {
            return false;
        }

        if (!string.Equals(existente.Operacion, operacionEsperada, StringComparison.Ordinal))
        {
            return false;
        }

        if (entidadTablaEsperada is not null &&
            !string.Equals(existente.EntidadTabla, entidadTablaEsperada, StringComparison.Ordinal))
        {
            return false;
        }

        return true;
    }
}
