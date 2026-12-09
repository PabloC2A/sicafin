using Grpc.Core;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Doble ligero y reutilizable de <see cref="ServerCallContext"/> para pruebas directas de adaptadores gRPC.
/// </summary>
internal sealed class ContextoLlamadaGrpcFake(
    string metodo = "/sicafin.comun.v1.ServicioComun/Prueba",
    Metadata? encabezados = null,
    CancellationToken ct = default) : ServerCallContext
{
    private readonly Metadata _encabezados = encabezados ?? [];
    private readonly Metadata _trailers = [];
    private readonly Dictionary<object, object> _estado = [];

    protected override string MethodCore => metodo;
    protected override string HostCore => "localhost";
    protected override string PeerCore => "ipv4:127.0.0.1:5443";
    protected override DateTime DeadlineCore => DateTime.UtcNow.AddMinutes(5);
    protected override Metadata RequestHeadersCore => _encabezados;
    protected override CancellationToken CancellationTokenCore => ct;
    protected override Metadata ResponseTrailersCore => _trailers;
    protected override Status StatusCore { get; set; }
    protected override WriteOptions? WriteOptionsCore { get; set; }
    protected override AuthContext AuthContextCore => new(string.Empty, []);
    protected override IDictionary<object, object> UserStateCore => _estado;

    protected override ContextPropagationToken CreatePropagationTokenCore(ContextPropagationOptions? options) =>
        throw new NotSupportedException();

    protected override Task WriteResponseHeadersAsyncCore(Metadata responseHeaders) =>
        Task.CompletedTask;
}
