using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using Dapper;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Servicio.Sesion;

/// <summary>Parámetros de seguridad configurables de sesión (ADR-032, U-01 CA-6).</summary>
public sealed class OpcionesSeguridad
{
    /// <summary>Tiempo de inactividad deslizante en minutos (30 por defecto).</summary>
    [Range(1, 480)]
    public int MinutosInactividad { get; init; } = 30;

    /// <summary>Número máximo de intentos fallidos antes de bloquear (5 por defecto).</summary>
    [Range(1, 20)]
    public int MaxIntentosFallidos { get; init; } = 5;
}

/// <summary>Validador generado en compilación para <see cref="OpcionesSeguridad"/>.</summary>
[OptionsValidator]
public sealed partial class ValidadorOpcionesSeguridad : IValidateOptions<OpcionesSeguridad>;

/// <summary>Datos validados de una sesión humana activa.</summary>
public sealed record DatosSesionValidada(
    Guid SesionId,
    Guid UsuarioId,
    string NombreUsuario,
    IReadOnlyList<string> Roles);

/// <summary>Resultado de validar un token de sesión sin depender de <c>SICAFIN.Dominio</c>.</summary>
public sealed record ResultadoValidacionSesion(
    bool EsValida,
    DatosSesionValidada? Sesion,
    string? CodigoError,
    string? MensajeError)
{
    internal static ResultadoValidacionSesion Valida(DatosSesionValidada sesion) =>
        new(true, sesion, null, null);

    internal static ResultadoValidacionSesion Rechazada(string codigo, string mensaje) =>
        new(false, null, codigo, mensaje);
}

/// <summary>
/// Interceptor gRPC que valida el encabezado <c>sicafin-sesion</c> contra
/// <c>aud_sesion_usuario.huella_token</c>, rechaza la sesión técnica de <c>sistema</c> por red y
/// propaga la sesión validada en <see cref="SesionActual"/> (U-01 CA-6, ADR-032).
/// </summary>
public sealed partial class ValidadorSesion : Interceptor
{
    private const string CodigoSesionInvalida = "E-SEG-SESION";
    private const string CodigoSesionVencida = "E-SEG-SESION-VENCIDA";

    private readonly FabricaConexiones _fabrica;
    private readonly IOptions<OpcionesSeguridad> _opciones;
    private readonly ILogger<ValidadorSesion> _logger;
    private readonly TimeProvider _reloj;
    private readonly ConcurrentDictionary<Guid, DateTimeOffset> _ultimaActividad = new();
    private long _ultimaPodaTicks;

    /// <summary>Inicializa el validador de sesión gRPC.</summary>
    public ValidadorSesion(
        FabricaConexiones fabrica,
        IOptions<OpcionesSeguridad> opciones,
        ILogger<ValidadorSesion> logger,
        TimeProvider? reloj = null)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(opciones);
        ArgumentNullException.ThrowIfNull(logger);

        ManejadoresDeTipo.Registrar();
        _fabrica = fabrica;
        _opciones = opciones;
        _logger = logger;
        _reloj = reloj ?? TimeProvider.System;
    }

    /// <summary>Opciones vigentes de expiración e intentos.</summary>
    public OpcionesSeguridad Opciones => _opciones.Value;

    /// <summary>Cantidad de sesiones rastreadas en memoria (diagnóstico y pruebas).</summary>
    internal int CantidadSesionesRastreadas => _ultimaActividad.Count;

    /// <summary>Registra la actividad inicial o reciente de una sesión humana abierta (SCRUM-31 CA-3).</summary>
    public void RegistrarActividad(Guid sesionId)
    {
        if (sesionId == Guid.Empty || sesionId == SesionActual.SesionTecnicaSistemaId)
        {
            return;
        }

        var ahora = _reloj.GetUtcNow();
        _ultimaActividad.AddOrUpdate(sesionId, ahora, (_, previa) => ahora > previa ? ahora : previa);
        PodarVencidasSiCorresponde(ahora);
    }

    private void PodarVencidasSiCorresponde(DateTimeOffset ahora)
    {
        if (_ultimaActividad.IsEmpty)
        {
            return;
        }

        var vigencia = TimeSpan.FromMinutes(Opciones.MinutosInactividad);
        var ultimaPoda = Interlocked.Read(ref _ultimaPodaTicks);
        if (ultimaPoda != 0 && ahora.UtcTicks - ultimaPoda < vigencia.Ticks)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _ultimaPodaTicks, ahora.UtcTicks, ultimaPoda) != ultimaPoda)
        {
            return;
        }

        foreach (var entrada in _ultimaActividad)
        {
            if (ahora - entrada.Value > vigencia)
            {
                _ultimaActividad.TryRemove(entrada);
            }
        }
    }

    /// <inheritdoc />
    public override Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, () => continuation(request, context));
    }

    /// <inheritdoc />
    public override Task ServerStreamingServerHandler<TRequest, TResponse>(
        TRequest request,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        ServerStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, async () =>
        {
            await continuation(request, responseStream, context).ConfigureAwait(false);
            return true;
        });
    }

    /// <inheritdoc />
    public override Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        ServerCallContext context,
        ClientStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, () => continuation(requestStream, context));
    }

    /// <inheritdoc />
    public override Task DuplexStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        DuplexStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        return EjecutarConAmbito(context, async () =>
        {
            await continuation(requestStream, responseStream, context).ConfigureAwait(false);
            return true;
        });
    }

    private async Task<TResponse> EjecutarConAmbito<TResponse>(ServerCallContext context, Func<Task<TResponse>> accion)
    {
        IDisposable ambito;
        if (EsAnonimo(context))
        {
            ambito = SesionActual.SinSesion();
        }
        else
        {
            var sesion = await ExigirSesion(context).ConfigureAwait(false);
            // SesionActual.Establecer modifica AsyncLocal en este mismo método async para que fluya hacia accion().
            ambito = SesionActual.Establecer(sesion.UsuarioId, sesion.NombreUsuario, sesion.SesionId, sesion.Roles);
        }

        using (ambito)
        {
            return await accion().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Valida un token opaco <c>sicafin-sesion</c> contra la base de datos sin registrar nunca el
    /// token en claro ni exponer la sesión técnica de <c>sistema</c>.
    /// </summary>
    public async Task<ResultadoValidacionSesion> ValidarToken(string? token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return ResultadoValidacionSesion.Rechazada(CodigoSesionInvalida, "La sesión no es válida o no fue proporcionada.");
        }

        var limpio = token.Trim();
        if (Guid.TryParse(limpio, out var guidToken) &&
            (guidToken == SesionActual.SesionTecnicaSistemaId || guidToken == SesionActual.UsuarioSistemaId))
        {
            return ResultadoValidacionSesion.Rechazada(CodigoSesionInvalida, "La sesión técnica del sistema no puede utilizarse por red.");
        }

        var huella = SesionActual.CalcularHuellaToken(limpio);

        FilaSesion? fila;
        IReadOnlyList<string> roles;
        await using (var conexion = _fabrica.Abrir())
        {
            const string sqlSesion = """
                SELECT s.sesion_usuario_id AS SesionId,
                       s.usuario_id AS UsuarioId,
                       u.nombre_usuario AS NombreUsuario,
                       s.huella_token AS HuellaToken
                FROM aud_sesion_usuario s
                JOIN aud_usuario u ON u.usuario_id = s.usuario_id
                WHERE s.huella_token = @huella
                  AND s.resultado = 'EXITO'
                  AND s.fin IS NULL
                  AND u.estado = 'ACTIVO'
                  AND u.fecha_baja IS NULL
                  AND s.usuario_id <> @usuarioSistema
                  AND s.sesion_usuario_id <> @sesionSistema
                LIMIT 1;
                """;

            fila = await conexion.QueryFirstOrDefaultAsync<FilaSesion>(
                new CommandDefinition(
                    sqlSesion,
                    new
                    {
                        huella,
                        usuarioSistema = SesionActual.UsuarioSistemaId,
                        sesionSistema = SesionActual.SesionTecnicaSistemaId,
                    },
                    cancellationToken: ct)).ConfigureAwait(false);

            if (fila is null ||
                string.IsNullOrWhiteSpace(fila.HuellaToken) ||
                !HuellasCoinciden(huella, fila.HuellaToken))
            {
                return ResultadoValidacionSesion.Rechazada(CodigoSesionInvalida, "La sesión es inválida, expiró o fue cerrada.");
            }

            var ahora = _reloj.GetUtcNow();
            if (!_ultimaActividad.TryGetValue(fila.SesionId, out var ultimaActividad)
                || ahora - ultimaActividad > TimeSpan.FromMinutes(Opciones.MinutosInactividad))
            {
                _ultimaActividad.TryRemove(fila.SesionId, out _);
                await CerrarSesionPorVencimiento(fila.SesionId, fila.UsuarioId, fila.NombreUsuario, ahora).ConfigureAwait(false);
                return ResultadoValidacionSesion.Rechazada(
                    CodigoSesionVencida,
                    "La sesión expiró por inactividad o reinicio del servicio; inicie sesión nuevamente.");
            }

            _ultimaActividad.AddOrUpdate(fila.SesionId, ahora, (_, previa) => ahora > previa ? ahora : previa);

            const string sqlRoles = """
                SELECT DISTINCT r.nombre
                FROM aud_usuario_rol ur
                JOIN aud_rol r ON r.rol_id = ur.rol_id
                WHERE ur.usuario_id = @usuarioId
                  AND COALESCE(
                      (SELECT fecha_negocio FROM reg_fecha_operativa ORDER BY fecha_negocio DESC LIMIT 1),
                      ur.desde
                  ) BETWEEN ur.desde AND COALESCE(ur.hasta, '9999-12-31');
                """;

            roles = (await conexion.QueryAsync<string>(
                new CommandDefinition(sqlRoles, new { usuarioId = fila.UsuarioId }, cancellationToken: ct)).ConfigureAwait(false))
                .AsList();
        }

        return ResultadoValidacionSesion.Valida(new DatosSesionValidada(fila.SesionId, fila.UsuarioId, fila.NombreUsuario, roles));
    }

    private async Task CerrarSesionPorVencimiento(
        Guid sesionId,
        Guid usuarioId,
        string nombreUsuario,
        DateTimeOffset finUtc)
    {
        try
        {
            using var ambito = SesionActual.Establecer(usuarioId, nombreUsuario, sesionId, []);
            await using var conexion = _fabrica.Abrir();
            await using var tx = conexion.BeginTransaction(deferred: false);

            const string sqlCerrar = """
                UPDATE aud_sesion_usuario
                SET fin = @finUtc
                WHERE sesion_usuario_id = @sesionId
                  AND fin IS NULL;
                """;

            await conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlCerrar,
                    new { sesionId, finUtc = finUtc.ToUniversalTime() },
                    tx,
                    cancellationToken: CancellationToken.None)).ConfigureAwait(false);

            await tx.CommitAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (SqliteException ex)
        {
            LogCierreSesionVencidaFallido(_logger, sesionId, ex.SqliteErrorCode);
        }
    }

    private async Task<DatosSesionValidada> ExigirSesion(ServerCallContext context)
    {
        var token = context.RequestHeaders.GetValue(SesionActual.EncabezadoSesion);
        var resultado = await ValidarToken(token, context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsValida && resultado.Sesion is not null)
        {
            return resultado.Sesion;
        }

        var codigo = resultado.CodigoError ?? CodigoSesionInvalida;
        var mensaje = resultado.MensajeError ?? "La sesión no es válida.";
        LogSesionRechazada(_logger, context.Method, codigo);
        var metadatos = new Metadata { { "codigo-error", codigo } };
        throw new RpcException(new Status(StatusCode.Unauthenticated, $"{codigo}: {mensaje}"), metadatos);
    }

    private static bool EsAnonimo(ServerCallContext context)
    {
        var http = context.GetHttpContext();
        return http.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null;
    }

    private static bool HuellasCoinciden(string calculada, string almacenada)
    {
        var bytesCalculados = Encoding.ASCII.GetBytes(calculada);
        var bytesAlmacenados = Encoding.ASCII.GetBytes(almacenada);
        return bytesCalculados.Length == bytesAlmacenados.Length &&
               CryptographicOperations.FixedTimeEquals(bytesCalculados, bytesAlmacenados);
    }

    [LoggerMessage(EventId = 1001, Level = LogLevel.Warning, Message = "Llamada gRPC rechazada en {Metodo} con código {Codigo}.")]
    private static partial void LogSesionRechazada(ILogger logger, string metodo, string codigo);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Warning, Message = "No se pudo registrar el cierre de la sesión vencida {SesionId} (SQLite {CodigoMotor}).")]
    private static partial void LogCierreSesionVencidaFallido(ILogger logger, Guid sesionId, int codigoMotor);

    private sealed record FilaSesion(
        Guid SesionId,
        Guid UsuarioId,
        string NombreUsuario,
        string? HuellaToken);
}
