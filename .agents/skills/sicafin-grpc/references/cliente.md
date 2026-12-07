# Cliente (Grpc.Net.Client 2.85.0)

## Canal y cliente

```csharp
var canal = GrpcChannel.ForAddress("https://servidor:5443", new GrpcChannelOptions
{
    MaxReceiveMessageSize = 32 * 1024 * 1024,
    MaxSendMessageSize    = 32 * 1024 * 1024,
    HttpHandler           = new SocketsHttpHandler { EnableMultipleHttp2Connections = true },
    DisposeHttpClient     = true,
});
var cliente = new Mi.MiClient(canal);
```

Reutilizar el canal: abrir uno por llamada cuesta socket, TCP, TLS y HTTP/2 cada vez. Un canal usa una conexión HTTP/2 con ~100 flujos simultáneos; al llegar al tope las llamadas se encolan, y `EnableMultipleHttp2Connections` abre más. Preferir siempre `await cliente.XAsync(...)`; el método síncrono bloqueante solo existe en llamadas unarias y puede provocar bloqueos.

## Opciones de `GrpcChannelOptions`

| Opción | Por defecto | Nota |
|---|---|---|
| `HttpHandler` / `HttpClient` | nuevo | `DisposeHttpClient = true` para liberarlo con el canal |
| `MaxReceiveMessageSize` | 4 MB | Desde 2.85.0 aplica al tamaño descomprimido (probado) |
| `MaxSendMessageSize` | `null` | |
| `Credentials` | `null` | `CallCredentials` exige canal seguro |
| `CompressionProviders` | gzip | |
| `ThrowOperationCanceledOnCancellation` | `false` | `true`: vencer el plazo lanza `OperationCanceledException` (probado `TaskCanceledException`) en vez de `RpcException` |
| `UnsafeUseInsecureChannelCallCredentials` | `false` | No en producción |
| `ServiceConfig` | `null` | Reintentos y *hedging* |
| `MaxRetryAttempts` | 5 | Tope de lo que diga `ServiceConfig` |
| `MaxRetryBufferSize` / `MaxRetryBufferPerCallSize` | 16 MB / 1 MB | Memoria para reenviar |
| `LoggerFactory` | `null` | Registro del cliente |

## Plazos y cancelación

```csharp
try
{
    var r = await cliente.OperarAsync(p, deadline: DateTime.UtcNow.AddSeconds(5), cancellationToken: ct);
}
catch (RpcException e) when (e.StatusCode == StatusCode.DeadlineExceeded) { /* tiempo agotado */ }
```

- El plazo es una hora **UTC**; sin él la llamada no tiene límite. El plazo cuenta **todos** los reintentos.
- El servidor propaga con `context.Deadline`; con `AddGrpcClient(...).EnableCallContextPropagation()` (Grpc.Net.ClientFactory) se propagan plazo y cancelación automáticamente, usando el menor.
- Cancelar: `CancellationToken` o `Dispose` de la llamada de streaming.

## Reintentos

```csharp
ServiceConfig = new ServiceConfig { MethodConfigs = { new MethodConfig {
    Names = { MethodName.Default },
    RetryPolicy = new RetryPolicy {
        MaxAttempts = 4, InitialBackoff = TimeSpan.FromMilliseconds(50),
        MaxBackoff = TimeSpan.FromSeconds(5), BackoffMultiplier = 1.5,
        RetryableStatusCodes = { StatusCode.Unavailable } } } } }
```

Probado: un método que respondió `Unavailable` dos veces se completó al tercer intento; el servidor ve la cabecera `grpc-previous-rpc-attempts` solo en los reintentos (1 en el primero, 2 en el segundo; ausente en la llamada original). Reglas:

- Se reintenta si el código coincide, quedan intentos, la llamada no está **comprometida** (cabeceras recibidas o búfer superado) y el plazo no venció.
- Los *streams* de servidor no se reintentan tras el primer mensaje.
- *Hedging* (`HedgingPolicy`) envía copias en paralelo y **no se combina** con reintentos: solo para operaciones sin efectos.
- Un retroceso es aleatorio entre 0 y el actual.
- **Escrituras no idempotentes:** no usar `ServiceConfig`; reintentar a mano con clave de idempotencia (SICAFIN: `MaximoIntentosEscritura`, `CA-13`).

## Interceptores de cliente

No se configuran en `GrpcChannelOptions`: `canal.Intercept(new MiInterceptor())` devuelve un `CallInvoker` y el cliente se crea con él (`new Mi.MiClient(invocador)`). Sobrescribir `AsyncUnaryCall`, `BlockingUnaryCall`, `AsyncClientStreamingCall`, `AsyncServerStreamingCall` y `AsyncDuplexStreamingCall`.

## Rendimiento

- *Keep-alive* (requiere cooperación del servidor; si no, recibe `GOAWAY`): `SocketsHttpHandler { KeepAlivePingDelay = 60 s, KeepAlivePingTimeout = 30 s, PooledConnectionIdleTimeout = Timeout.InfiniteTimeSpan }`.
- Cliente de consola o de escritorio muy concurrente: `ServerGarbageCollection`.
- Balanceo: un balanceador L4 manda todas las llamadas de una conexión HTTP/2 al mismo destino; usar balanceo de cliente o un proxy L7.
- Entre procesos de la misma máquina, *sockets* de dominio o tuberías con nombre.

## Streams

`using var llamada = cliente.Flujo();` y completar con `RequestStream.CompleteAsync()`. Un flujo olvidado deja la llamada viva en el servidor. `RequestStream.WriteAsync` **no** es seguro entre hilos: una cola `Channel<T>` por delante.

## Cliente con inyección

`Grpc.Net.ClientFactory` (`AddGrpcClient<T>`) centraliza canales y plazos. SICAFIN no lo usa: un canal único en `CanalServicio`.
