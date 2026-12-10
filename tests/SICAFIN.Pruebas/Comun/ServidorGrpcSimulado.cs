using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using Google.Protobuf;
using Grpc.Core;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Transporte HTTP/2 gRPC tipado en memoria para pruebas rápidas de cliente y ViewModels
/// sin reflexión ni codificación binaria manual.
/// </summary>
public sealed class ServidorGrpcSimulado : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, Func<HttpRequestMessage, byte[], CancellationToken, Task<HttpResponseMessage>>> _rutas =
        new(StringComparer.Ordinal);

    private readonly ConcurrentQueue<(string Ruta, byte[] Payload)> _llamadas = new();

    /// <summary>Registro cronológico de invocaciones recibidas por el servidor simulado.</summary>
    public IReadOnlyCollection<(string Ruta, byte[] Payload)> Llamadas => _llamadas;

    /// <summary>Registra un manejador tipado para una ruta RPC que termina en <paramref name="sufijoMetodo"/> (ej. <c>/CrearRol</c>).</summary>
    public ServidorGrpcSimulado Registrar<TSolicitud, TRespuesta>(
        string sufijoMetodo,
        Func<TSolicitud, TRespuesta> manejador)
        where TSolicitud : IMessage<TSolicitud>, new()
        where TRespuesta : IMessage<TRespuesta>
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sufijoMetodo);
        ArgumentNullException.ThrowIfNull(manejador);

        _rutas[sufijoMetodo] = (_, payload, _) =>
        {
            var solicitud = new TSolicitud();
            if (payload.Length > 0)
            {
                solicitud.MergeFrom(payload);
            }

            var respuesta = manejador(solicitud);
            return Task.FromResult(CrearRespuestaOk(respuesta));
        };
        return this;
    }

    /// <summary>Registra un estado de error gRPC para el método indicado.</summary>
    public ServidorGrpcSimulado RegistrarErrorGrpc(string sufijoMetodo, StatusCode codigo, string detalle = "")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sufijoMetodo);
        _rutas[sufijoMetodo] = (_, _, _) => Task.FromResult(CrearRespuestaError(codigo, detalle));
        return this;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var ruta = request.RequestUri?.AbsolutePath ?? string.Empty;
        var cuerpo = request.Content is null
            ? []
            : await request.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        var payload = cuerpo.Length >= 5 ? cuerpo[5..] : [];
        _llamadas.Enqueue((ruta, payload));

        foreach (var (sufijo, manejador) in _rutas)
        {
            if (ruta.EndsWith(sufijo, StringComparison.Ordinal))
            {
                return await manejador(request, payload, cancellationToken).ConfigureAwait(false);
            }
        }

        return CrearRespuestaError(StatusCode.Unimplemented, $"Método gRPC no configurado en prueba: {ruta}");
    }

    /// <summary>Empaqueta un mensaje Protobuf en un marco HTTP/2 gRPC válido con estado OK.</summary>
    public static HttpResponseMessage CrearRespuestaOk(IMessage mensaje)
    {
        var payload = mensaje.ToByteArray();
        var marco = new byte[5 + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(marco.AsSpan(1, 4), payload.Length);
        payload.CopyTo(marco, 5);

        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent(marco),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", "0");
        return respuesta;
    }

    /// <summary>Construye una respuesta HTTP/2 gRPC con código de estado de error.</summary>
    public static HttpResponseMessage CrearRespuestaError(StatusCode codigo, string detalle = "")
    {
        var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Version = HttpVersion.Version20,
            Content = new ByteArrayContent([]),
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("application/grpc");
        respuesta.TrailingHeaders.Add("grpc-status", ((int)codigo).ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (!string.IsNullOrEmpty(detalle))
        {
            respuesta.TrailingHeaders.Add("grpc-message", Uri.EscapeDataString(detalle));
        }

        return respuesta;
    }
}
