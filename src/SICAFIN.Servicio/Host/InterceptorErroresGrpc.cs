using System.Diagnostics;
using Grpc.Core;
using Grpc.Core.Interceptors;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Interceptor transversal de errores y observabilidad gRPC (Chain of Responsibility):
/// propaga <c>x-correlacion-id</c>, registra duración y resultado RED sanitizados, y captura
/// excepciones no controladas devolviendo <see cref="StatusCode.Internal"/> sin filtrar detalles internos.
/// </summary>
public sealed partial class InterceptorErroresGrpc : Interceptor
{
    /// <summary>Nombre del encabezado gRPC de correlación extremo a extremo.</summary>
    public const string EncabezadoCorrelacion = "x-correlacion-id";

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
        var inicio = Stopwatch.GetTimestamp();
        using var ambito = _logger.BeginScope(new Dictionary<string, object>(1, StringComparer.Ordinal)
        {
            ["CorrelacionId"] = correlacionId,
        });

        try
        {
            var respuesta = await continuation(request, context).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogLlamadaCompletada(_logger, context.Method, correlacionId, duracionMs);
            }

            return respuesta;
        }
        catch (RpcException ex)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogLlamadaRpcError(_logger, context.Method, correlacionId, ex.StatusCode, duracionMs);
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
                LogErrorNoControlado(_logger, context.Method, correlacionId, ex.GetType().Name, duracionMs);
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
        var inicio = Stopwatch.GetTimestamp();
        using var ambito = _logger.BeginScope(new Dictionary<string, object>(1, StringComparer.Ordinal)
        {
            ["CorrelacionId"] = correlacionId,
        });

        try
        {
            await continuation(request, responseStream, context).ConfigureAwait(false);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogLlamadaCompletada(_logger, context.Method, correlacionId, duracionMs);
            }
        }
        catch (RpcException ex)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
            {
                var duracionMs = Stopwatch.GetElapsedTime(inicio).TotalMilliseconds;
                LogLlamadaRpcError(_logger, context.Method, correlacionId, ex.StatusCode, duracionMs);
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
                LogErrorNoControlado(_logger, context.Method, correlacionId, ex.GetType().Name, duracionMs);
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

    [LoggerMessage(
        EventId = 6000,
        Level = LogLevel.Information,
        Message = "RPC gRPC completado: {Metodo} [{CorrelacionId}] en {DuracionMs:F1} ms.")]
    private static partial void LogLlamadaCompletada(ILogger logger, string metodo, string correlacionId, double duracionMs);

    [LoggerMessage(
        EventId = 6002,
        Level = LogLevel.Warning,
        Message = "RPC gRPC rechazado: {Metodo} [{CorrelacionId}] estado {EstadoGrpc} en {DuracionMs:F1} ms.")]
    private static partial void LogLlamadaRpcError(ILogger logger, string metodo, string correlacionId, StatusCode estadoGrpc, double duracionMs);

    [LoggerMessage(
        EventId = 6001,
        Level = LogLevel.Error,
        Message = "Error interno no controlado en método gRPC {Metodo} [{CorrelacionId}] ({TipoExcepcion}) en {DuracionMs:F1} ms.")]
    private static partial void LogErrorNoControlado(ILogger logger, string metodo, string correlacionId, string tipoExcepcion, double duracionMs);
}
