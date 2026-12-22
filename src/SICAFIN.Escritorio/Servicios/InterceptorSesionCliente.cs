using Grpc.Core;
using Grpc.Core.Interceptors;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>
/// Interceptor gRPC de cliente que adjunta el encabezado <c>sicafin-sesion</c> sin mutar los
/// metadatos del llamador y notifica de forma transversal cualquier rechazo por sesión vencida o
/// revocada.
///</summary>
internal sealed class InterceptorSesionCliente(
    Func<string?> obtenerToken,
    Action<string> notificarSesionExpirada,
    Action<string, long>? notificarDesconexion = null,
    Func<long>? obtenerRevision = null) : Interceptor
{
    public override TResponse BlockingUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        BlockingUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var revision = obtenerRevision?.Invoke() ?? 0;
        var contexto = ConEncabezadoSesion(context);
        var token = ObtenerToken(contexto.Options);
        try
        {
            return continuation(request, contexto);
        }
        catch (RpcException ex)
        {
            NotificarFallo(ex, token, revision);
            throw;
        }
    }

    public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
        TRequest request,
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
    {
        var revision = obtenerRevision?.Invoke() ?? 0;
        var contexto = ConEncabezadoSesion(context);
        var llamada = continuation(request, contexto);
        return new AsyncUnaryCall<TResponse>(
            ObservarRespuestaAsync(llamada.ResponseAsync, ObtenerToken(contexto.Options), revision),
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
        var revision = obtenerRevision?.Invoke() ?? 0;
        var contexto = ConEncabezadoSesion(context);
        var llamada = continuation(request, contexto);
        var token = ObtenerToken(contexto.Options);
        return new AsyncServerStreamingCall<TResponse>(
            new FlujoLecturaObservado<TResponse>(llamada.ResponseStream, ex => NotificarFallo(ex, token, revision)),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncClientStreamingCallContinuation<TRequest, TResponse> continuation)
    {
        var revision = obtenerRevision?.Invoke() ?? 0;
        var contexto = ConEncabezadoSesion(context);
        var llamada = continuation(contexto);
        return new AsyncClientStreamingCall<TRequest, TResponse>(
            llamada.RequestStream,
            ObservarRespuestaAsync(llamada.ResponseAsync, ObtenerToken(contexto.Options), revision),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
        ClientInterceptorContext<TRequest, TResponse> context,
        AsyncDuplexStreamingCallContinuation<TRequest, TResponse> continuation)
    {
        var revision = obtenerRevision?.Invoke() ?? 0;
        var contexto = ConEncabezadoSesion(context);
        var llamada = continuation(contexto);
        var token = ObtenerToken(contexto.Options);
        return new AsyncDuplexStreamingCall<TRequest, TResponse>(
            llamada.RequestStream,
            new FlujoLecturaObservado<TResponse>(llamada.ResponseStream, ex => NotificarFallo(ex, token, revision)),
            llamada.ResponseHeadersAsync,
            llamada.GetStatus,
            llamada.GetTrailers,
            llamada.Dispose);
    }

    private async Task<TResponse> ObservarRespuestaAsync<TResponse>(Task<TResponse> tareaRespuesta, string? token, long revision)
    {
        try
        {
            return await tareaRespuesta.ConfigureAwait(false);
        }
        catch (RpcException ex)
        {
            NotificarFallo(ex, token, revision);
            throw;
        }
    }

    private static string? ObtenerToken(CallOptions opciones) =>
        opciones.Headers?.GetValue(CanalServicio.EncabezadoSesion);

    private void NotificarFallo(RpcException ex, string? token, long revision)
    {
        NotificarSiSesionInvalida(ex);
        if (token is not null && CanalServicio.EsFalloDeConexion(ex))
        {
            notificarDesconexion?.Invoke(token, revision);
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
