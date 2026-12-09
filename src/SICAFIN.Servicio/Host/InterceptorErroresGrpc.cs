using Grpc.Core;
using Grpc.Core.Interceptors;

namespace SICAFIN.Servicio.Host;

/// <summary>
/// Interceptor transversal de errores gRPC (Chain of Responsibility): captura excepciones no controladas
/// distintas de <see cref="RpcException"/> y <see cref="OperationCanceledException"/>, registra el fallo
/// de forma sanitizada y devuelve un <see cref="StatusCode.Internal"/> sin filtrar detalles internos.
/// </summary>
public sealed partial class InterceptorErroresGrpc : Interceptor
{
    private readonly ILogger<InterceptorErroresGrpc> _logger;

    /// <summary>Inicializa el interceptor de errores gRPC.</summary>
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

        try
        {
            return await continuation(request, context).ConfigureAwait(false);
        }
        catch (RpcException)
        {
            throw;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Solicitud cancelada por el cliente."));
        }
        catch (Exception ex)
        {
            LogErrorNoControlado(_logger, context.Method, ex.GetType().Name);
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

        try
        {
            await continuation(request, responseStream, context).ConfigureAwait(false);
        }
        catch (RpcException)
        {
            throw;
        }
        catch (OperationCanceledException) when (context.CancellationToken.IsCancellationRequested)
        {
            throw new RpcException(new Status(StatusCode.Cancelled, "Solicitud cancelada por el cliente."));
        }
        catch (Exception ex)
        {
            LogErrorNoControlado(_logger, context.Method, ex.GetType().Name);
            throw new RpcException(new Status(
                StatusCode.Internal,
                "E-SER-ERROR-INTERNO: Ocurrió un error interno al procesar la solicitud."));
        }
    }

    [LoggerMessage(
        EventId = 6001,
        Level = LogLevel.Error,
        Message = "Error interno no controlado en método gRPC {Metodo} ({TipoExcepcion}).")]
    private static partial void LogErrorNoControlado(ILogger logger, string metodo, string tipoExcepcion);
}
