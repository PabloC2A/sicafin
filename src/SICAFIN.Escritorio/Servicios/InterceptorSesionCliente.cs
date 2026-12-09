using Grpc.Core;
using Grpc.Core.Interceptors;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Interceptor gRPC de cliente que adjunta el encabezado <c>sicafin-sesion</c> sin mutar los
/// metadatos del llamador y notifica de forma transversal cualquier rechazo por sesión vencida o
/// revocada.
/// </summary>
internal sealed class InterceptorSesionCliente(
    Func<string?> obtenerToken,
    Action<string> notificarSesionExpirada) : Interceptor
{
    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        BlockingUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        try
        {
            return continuation(request, ConEncabezadoSesion(context));
        }
        catch (RpcException ex)
        {
            NotificarSiSesionInvalida(ex);
            throw;
        }
    }

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var llamada = continuation(request, ConEncabezadoSesion(context));
        return new AsyncUnaryCall<TResponse>(
            ObservarRespuestaAsync(llamada.ResponseAsync),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncServerStreamingCallContinuation<TRequest, TResponse> continuation)
    {
        var llamada = continuation(request, ConEncabezadoSesion(context));
        return new AsyncServerStreamingCall<TResponse>(
            new FlujoLecturaObservado<TResponse>(llamada.ResponseStream, NotificarSiSesionInvalida),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncClientStreamingCallContinuation<TRequest, TResponse> continuation)
    {
        var llamada = continuation(ConEncabezadoSesion(context));
        return new AsyncClientStreamingCall<TRequest, TResponse>(
            llamada.RequestStream,
            ObservarRespuestaAsync(llamada.ResponseAsync),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncDuplexStreamingCallContinuation<TRequest, TResponse> continuation)
    {
        var llamada = continuation(ConEncabezadoSesion(context));
        return new AsyncDuplexStreamingCall<TRequest, TResponse>(
            llamada.RequestStream,
            new FlujoLecturaObservado<TResponse>(llamada.ResponseStream, NotificarSiSesionInvalida),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    private async Task<TResponse> ObservarRespuestaAsync<TResponse>(Task<TResponse> tareaRespuesta)
    {
        try
        {
            return await tareaRespuesta.ConfigureAwait(false);
        }
        catch (RpcException ex)
        {
            NotificarSiSesionInvalida(ex);
            throw;
        }
    }

    private void NotificarSiSesionInvalida(RpcException ex)
    {
        var codigo = ex.Trailers.GetValue("codigo-error");
        if (string.Equals(codigo, "E-SEG-SESION", StringComparison.Ordinal)
            || string.Equals(codigo, "E-SEG-SESION-VENCIDA", StringComparison.Ordinal))
        {
            notificarSesionExpirada(codigo!);
        }
        else if (ex.StatusCode == StatusCode.Unauthenticated)
        {
            notificarSesionExpirada("E-SEG-SESION");
        }
    }

    private ClientInterceptorContext<TRequest, TResponse> ConEncabezadoSesion<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context)
        where TRequest : class
        where TResponse : class
    {
        var token = obtenerToken();
        if (string.IsNullOrWhiteSpace(token))
        {
            return context;
        }

        var encabezados = new Metadata();
        if (context.Options.Headers is { } existentes)
        {
            foreach (var entrada in existentes)
            {
                encabezados.Add(entrada);
            }
        }

        if (!encabezados.Any(e => string.Equals(e.Key, CanalServicio.EncabezadoSesion, StringComparison.OrdinalIgnoreCase)))
        {
            encabezados.Add(CanalServicio.EncabezadoSesion, token);
        }

        return new ClientInterceptorContext<TRequest, TResponse>(
            context.Method,
            context.Host,
            context.Options.WithHeaders(encabezados));
    }

    private sealed class FlujoLecturaObservado<TResponse>(
        IAsyncStreamReader<TResponse> interno,
        Action<RpcException> alFallarRpc) : IAsyncStreamReader<TResponse>
    {
        public TResponse Current => interno.Current;

        public async Task<bool> MoveNext(CancellationToken cancellationToken)
        {
            try
            {
                return await interno.MoveNext(cancellationToken).ConfigureAwait(false);
            }
            catch (RpcException ex)
            {
                alFallarRpc(ex);
                throw;
            }
        }
    }
}
