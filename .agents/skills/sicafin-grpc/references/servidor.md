# Servidor (Grpc.AspNetCore 2.85.0)

## Arranque

```csharp
builder.Services.AddGrpc(o =>
{
    o.MaxReceiveMessageSize = 32 * 1024 * 1024;
    o.MaxSendMessageSize    = 32 * 1024 * 1024;
    o.EnableDetailedErrors  = false;
    o.Interceptors.Add<ValidadorSesion>();
});

app.MapGrpcService<MiServicio>();
```

`Grpc.AspNetCore` es un metapaquete: `Grpc.AspNetCore.Server`, `Grpc.Tools` y `Google.Protobuf`. gRPC necesita **HTTP/2**; en Kestrel, en TLS se negocia por ALPN, y sin TLS hay que fijar `HttpProtocols.Http2` (probado en un puerto local sin cifrado).

## Opciones de servicio (`AddGrpc`)

| Opción | Por defecto | Nota |
|---|---|---|
| `MaxReceiveMessageSize` | 4 MB | Desde 2.85.0 aplica también al tamaño descomprimido |
| `MaxSendMessageSize` | `null` (sin límite) | Fijarlo |
| `EnableDetailedErrors` | `false` | `true` filtra detalles internos |
| `CompressionProviders` | gzip | Se pueden añadir |
| `ResponseCompressionAlgorithm` / `ResponseCompressionLevel` | `null` | El cliente debe anunciar el algoritmo en `grpc-accept-encoding` |
| `Interceptors` | ninguno | Orden de registro; los globales antes que los de un servicio |
| `IgnoreUnknownServices` | `false` | `true` pasa la petición al siguiente middleware en vez de `Unimplemented` |

Por servicio: `services.AddGrpc().AddServiceOptions<MiServicio>(o => ...)`, que sustituye a lo global. Los interceptores tienen vida por petición; para otra vida, registrar el tipo en DI.

## Implementar un servicio

```csharp
public sealed class MiServicio(IAplicacion app) : Mi.MiBase
{
    public override async Task<Respuesta> Operar(Peticion p, ServerCallContext contexto)
    {
        var resultado = await app.Ejecutar(p, contexto.CancellationToken);
        return resultado.Exitoso
            ? new Respuesta { Valor = resultado.Valor }
            : throw new RpcException(
                new Status(StatusCode.FailedPrecondition, resultado.Mensaje),
                new Metadata { { "codigo-error", resultado.Codigo } });
    }
}
```

- Heredar de la clase `*Base` generada por `Grpc.Tools`; el servicio se crea **por llamada** (usar DI, sin estado de instancia).
- `context.CancellationToken` se activa si el cliente cancela o vence el plazo; el método sigue ejecutándose hasta terminar, así que **hay que pasarlo** a bases de datos y HTTP.
- `context.Deadline`, `context.RequestHeaders`, `context.GetHttpContext()`, `context.WriteResponseHeadersAsync`.
- Una excepción no controlada llega como `Unknown` con `Exception was thrown by handler.`; con `EnableDetailedErrors = true` llega el mensaje real: solo en desarrollo.

## Códigos de estado

| Código | Uso |
|---|---|
| `InvalidArgument` | Datos mal formados (UUID, fecha) |
| `FailedPrecondition` | Regla de negocio no cumplida |
| `NotFound` / `AlreadyExists` | Entidad inexistente / duplicada |
| `Unauthenticated` / `PermissionDenied` | Sesión inválida / sin permiso |
| `ResourceExhausted` | Límite de tasa o de tamaño (probado en tamaño) |
| `Unavailable` | Transitorio: único candidato a reintento automático |
| `DeadlineExceeded` | Lo emite el propio cliente al vencer el plazo |
| `Unimplemented` | Servicio o método no mapeado (probado) |
| `Unknown` | Excepción no controlada |

## Interceptores y middleware

Un `Interceptor` ve la llamada gRPC (tipos de mensaje, metadatos); el middleware de ASP.NET Core ve HTTP. Autenticación de sesión, registro y límites por método van mejor en interceptor; TLS, límite de tasa por IP y registro de eventos del sistema, en el pipeline HTTP. Un interceptor del servidor sobrescribe `UnaryServerHandler`, `ClientStreamingServerHandler`, `ServerStreamingServerHandler` y `DuplexStreamingServerHandler`.

## Kestrel y ventana HTTP/2

Para mensajes mayores de 768 KB (ventana de flujo por defecto) subir `Limits.Http2.InitialStreamWindowSize` y `InitialConnectionWindowSize` (la de conexión ≥ la de flujo), con cuidado: usa más memoria. No subir `MaxStreamsPerConnection` sin medir.

## TLS

El certificado del servidor y su cadena se configuran en Kestrel (`ConfigureHttpsDefaults`); en SICAFIN se cargan desde `Servidor:Certificado` y se exige SAN con DNS e IP (`ADR-032`). Detalles de certificados e internal CA en la skill `sicafin-windows`.
