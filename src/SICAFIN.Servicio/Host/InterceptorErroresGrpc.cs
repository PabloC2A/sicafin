using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using Grpc.Core;
using Grpc.Core.Interceptors;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Interceptor transversal de errores y observabilidad gRPC (Chain of Responsibility):
/// propaga <c>x-correlacion-id</c>, registra duración, origen, rechazos funcionales y resultado RED sanitizados,
/// y captura excepciones no controladas devolviendo <see cref="StatusCode.Internal"/> sin filtrar detalles internos.
/// </summary>
public sealed partial class InterceptorErroresGrpc : Interceptor
{
    /// <summary>Nombre del encabezado gRPC de correlación extremo a extremo.</summary>
    public const string EncabezadoCorrelacion = "x-correlacion-id";

    private static readonly ConcurrentDictionary<Type, ExtractorResultadoFuncional?> Extractores = new();

    private readonly ILogger<InterceptorErroresGrpc> _logger;

    /// <summary>Inicializa el interceptor de errores y observabilidad gRPC.</summary>
    public InterceptorErroresGrpc(ILogger<InterceptorErroresGrpc> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    /// <inheritdoc />
    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        var correlacionId = ResolverCorrelacionId(context);
        var origen = SanitizarTextoLog(context.Peer, "desconocido", 80);
        var inicio = Stopwatch.GetTimestamp();
        using var ambito = _logger.BeginScope(new Dictionary<string, object>(2, StringComparer.Ordinal)
        {
            ["CorrelacionId"] = correlacionId,
            ["Origen"] = origen,
        });

        try
        {
            var respuesta = await continuation(request, context).ConfigureAwait(false);
            var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
            if (IntentarExtraerRechazoFuncional(respuesta, out var codigoError, out var detalleError))
            {
                if (_logger.IsEnabled(LogLevel.Warning))
                {
                    LogRechazoFuncional(_logger, context.Method, correlacionId, origen, codigoError, detalleError, duracionMs);
                }
            }
            else if (_logger.IsEnabled(LogLevel.Information))
            {
                LogLlamadaCompletada(_logger, context.Method, correlacionId, origen, duracionMs);
            }

            return respuesta;
        }
        catch (RpcException ex)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                var detalle = SanitizarTextoLog(ex.Status.Detail, "sin detalle", 240);
                LogLlamadaRpcError(_logger, context.Method, correlacionId, origen, ex.StatusCode, detalle, duracionMs);
            }

            throw;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Solicitud cancelada por el cliente."));
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogErrorNoControlado(_logger, ex, context.Method, correlacionId, origen, ex.GetType().Name, duracionMs);
            }

            throw new RpcException(new Status(
                StatusCode.Internal,
                "E-SER-ERROR-INTERNO: Ocurrió un error interno al procesar la solicitud."));
        }
    }

    /// <inheritdoc />
    public override async Task ServerStreamingServerHandler<TRequest, TResponse>(
        TRequest request,
        IServerStreamWriter<TResponse> responseStream,
        ServerCallContext context,
        ServerStreamingServerMethod<TRequest, TResponse> continuation)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(continuation);

        var correlacionId = ResolverCorrelacionId(context);
        var origen = SanitizarTextoLog(context.Peer, "desconocido", 80);
        var inicio = Stopwatch.GetTimestamp();
        using var ambito = _logger.BeginScope(new Dictionary<string, object>(2, StringComparer.Ordinal)
        {
            ["CorrelacionId"] = correlacionId,
            ["Origen"] = origen,
        });

        try
        {
            await continuation(request, responseStream, context).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogLlamadaCompletada(_logger, context.Method, correlacionId, origen, duracionMs);
            }
        }
        catch (RpcException ex)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                var detalle = SanitizarTextoLog(ex.Status.Detail, "sin detalle", 240);
                LogLlamadaRpcError(_logger, context.Method, correlacionId, origen, ex.StatusCode, detalle, duracionMs);
            }

            throw;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Solicitud cancelada por el cliente."));
        }
        catch (Exception ex)
        {
            if (_logger.IsEnabled(LogLevel.Error))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogErrorNoControlado(_logger, ex, context.Method, correlacionId, origen, ex.GetType().Name, duracionMs);
            }

            throw new RpcException(new Status(
                StatusCode.Internal,
                "E-SER-ERROR-INTERNO: Ocurrió un error interno al procesar la solicitud."));
        }
    }

    private static string ResolverCorrelacionId(ServerCallContext context)
    {
        var recibido = context.RequestHeaders.GetValue(EncabezadoCorrelacion);
        var limpio = SanitizarCorrelacionId(recibido) ?? Guid.CreateVersion7().ToString("N");
        context.ResponseTrailers.Add(EncabezadoCorrelacion, limpio);
        return limpio;
    }

    private static string? SanitizarCorrelacionId(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return null;
        }

        var trimmed = valor.Trim();
        if (trimmed.Length > 64)
        {
            return null;
        }

        foreach (var ch in trimmed)
        {
            if (!(char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or '.'))
            {
                return null;
            }
        }

        return trimmed;
    }

    private static bool IntentarExtraerRechazoFuncional<TResponse>(
        TResponse respuesta,
        out string codigoError,
        out string detalleError)
    {
        codigoError = string.Empty;
        detalleError = string.Empty;
        if (respuesta is null)
        {
            return false;
        }

        var extractor = Extractores.GetOrAdd(respuesta.GetType(), static tipo =>
        {
            var propExito = tipo.GetProperty("Exito", BindingFlags.Public | BindingFlags.Instance);
            if (propExito?.PropertyType != typeof(bool))
            {
                return null;
            }

            var propError = tipo.GetProperty("Error", BindingFlags.Public | BindingFlags.Instance);
            var propCodigo = propError?.PropertyType.GetProperty("Codigo", BindingFlags.Public | BindingFlags.Instance);
            var propMensaje = propError?.PropertyType.GetProperty("Mensaje", BindingFlags.Public | BindingFlags.Instance);
            return new ExtractorResultadoFuncional(propExito, propError, propCodigo, propMensaje);
        });

        if (extractor is null || extractor.PropExito.GetValue(respuesta) is not false)
        {
            return false;
        }

        var error = extractor.PropError?.GetValue(respuesta);
        codigoError = SanitizarTextoLog(extractor.PropCodigo?.GetValue(error)?.ToString(), "E-NEGOCIO", 64);
        detalleError = SanitizarTextoLog(extractor.PropMensaje?.GetValue(error)?.ToString(), "Operación rechazada", 240);
        return true;
    }

    private static string SanitizarTextoLog(string? valor, string defecto, int longitudMaxima)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return defecto;
        }

        var limpio = valor.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return limpio.Length <= longitudMaxima ? limpio : limpio[..longitudMaxima];
    }

    private sealed record ExtractorResultadoFuncional(
        PropertyInfo PropExito,
        PropertyInfo? PropError,
        PropertyInfo? PropCodigo,
        PropertyInfo? PropMensaje);

    [LoggerMessage(
        EventId = 6000,
        Level = LogLevel.Information,
        Message = "RPC gRPC completado: {Metodo} [{CorrelacionId}] origen={Origen} en {DuracionMs:F1} ms.")]
    private static partial void LogLlamadaCompletada(ILogger logger, string metodo, string correlacionId, string origen, double duracionMs);

    [LoggerMessage(
        EventId = 6003,
        Level = LogLevel.Warning,
        Message = "RPC gRPC rechazo funcional: {Metodo} [{CorrelacionId}] origen={Origen} codigo={CodigoError} detalle={DetalleError} en {DuracionMs:F1} ms.")]
    private static partial void LogRechazoFuncional(ILogger logger, string metodo, string correlacionId, string origen, string codigoError, string detalleError, double duracionMs);

    [LoggerMessage(
        EventId = 6002,
        Level = LogLevel.Warning,
        Message = "RPC gRPC rechazado: {Metodo} [{CorrelacionId}] origen={Origen} estado={EstadoGrpc} detalle={Detalle} en {DuracionMs:F1} ms.")]
    private static partial void LogLlamadaRpcError(ILogger logger, string metodo, string correlacionId, string origen, StatusCode estadoGrpc, string detalle, double duracionMs);

    [LoggerMessage(
        EventId = 6001,
        Level = LogLevel.Error,
        Message = "Error interno no controlado en método gRPC {Metodo} [{CorrelacionId}] origen={Origen} ({TipoExcepcion}) en {DuracionMs:F1} ms.")]
    private static partial void LogErrorNoControlado(ILogger logger, Exception excepcion, string metodo, string correlacionId, string origen, string tipoExcepcion, double duracionMs);
}
