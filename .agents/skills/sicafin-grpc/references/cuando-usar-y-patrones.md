# Cuándo usar gRPC .NET 2.85.0, patrones RPC y dónde NO conviene (C# 14)

Guía agnóstica para decidir cuándo gRPC aporta valor real, qué patrón RPC elegir y cómo evitar errores costosos en **.NET 10 / C# 14** con **gRPC .NET 2.85.0** y **Google.Protobuf 3.36.2**.

## 1. Dónde SÍ conviene usar gRPC

- **Comunicación tipada cliente-servidor o servicio-servicio de baja latencia**: contratos `.proto` versionados, serialización binaria compacta y multiplexación HTTP/2 en una sola conexión TLS.
- **Clientes de escritorio, móviles o internos con contratos estrictos**: generación automática de clientes y servidores con `Grpc.Tools` sin escribir clientes HTTP manuales ni duplicar DTOs JSON.
- **Streaming eficiente**: reportes grandes por bloques, notificaciones en vivo o carga progresiva sin amortiguar todo en RAM.
- **Plazos (*deadlines*), cancelación propagada y metadatos binarios/cabeceras** nativos en el protocolo.

## 2. Dónde NO conviene usar gRPC

- **APIs públicas consumidas directamente por navegadores sin proxy gRPC-Web / Envoy**: el navegador no expone HTTP/2 trailers completos de gRPC nativo; ahí conviene REST/HTTP JSON o gRPC JSON transcoding.
- **Webhooks o integraciones con terceros no técnicos**: Protobuf binario dificulta depuración con `curl` sin descriptor `.proto` o reflexión.
- **Transferencia de archivos gigantes en una sola llamada unaria**: un mensaje unario carga el payload completo en memoria y choca con `MaxReceiveMessageSize` (que en **2.85.0** aplica también al tamaño **descomprimido**). Para archivos grandes usar **streaming por chunks** (64–256 KB).

## 3. Matriz de patrones RPC (cuándo elegir cada uno)

| Patrón RPC | Cuándo elegirlo | Precaución clave |
|---|---|---|
| **Unary** (`rpc Obtener(Req) returns (Res)`) | 90 % de los casos: comandos idempotentes, consultas acotadas, CRUD. | Fijar siempre `deadline` y `MaxReceiveMessageSize`. |
| **Server streaming** (`returns (stream Chunk)`) | Exportaciones grandes (PDF/Excel), feeds de eventos, listados masivos. | Pasar `context.CancellationToken` a `WriteAsync`; no materializar toda la lista antes de emitir. |
| **Client streaming** (`(stream Chunk) returns (Res)`) | Subida de archivos por fragmentos, ingesta de telemetría en lotes. | Validar tamaño acumulado en el servidor para evitar agotamiento de memoria/disco. |
| **Bidirectional streaming** (`(stream In) returns (stream Out)`) | Sesiones interactivas en tiempo real, sincronización full-duplex. | Separar lectura y escritura en tareas independientes con cancelación coordinada. |

## 4. Patrones de alto valor en C# 14

### Servidor con error de dominio estructurado vía trailers (sin filtrar excepciones internas)
```csharp
public sealed class PedidosGrpc(IServicioPedidos servicio) : ServicioPedidos.ServicioPedidosBase
{
    public override async Task<ObtenerPedidoRespuesta> Obtener(
        ObtenerPedidoSolicitud solicitud,
        ServerCallContext context)
    {
        var resultado = await servicio.ObtenerAsync(solicitud.Id, context.CancellationToken);
        if (resultado.EsFallo)
        {
            var trailers = new Metadata { { "codigo-error", resultado.Error.Codigo } };
            throw new RpcException(new Status(StatusCode.FailedPrecondition, resultado.Error.Mensaje), trailers);
        }

        return new ObtenerPedidoRespuesta { Id = resultado.Valor.Id, TotalCentavos = resultado.Valor.TotalCentavos };
    }
}
```

### Cliente reutilizable con plazo obligatorio y manejo de `RpcException`
```csharp
public sealed class ClientePedidos(ServicioPedidos.ServicioPedidosClient cliente, TimeProvider reloj)
{
    public async Task<ObtenerPedidoRespuesta> ObtenerAsync(string id, CancellationToken ct)
    {
        var plazo = reloj.GetUtcNow().UtcDateTime.AddSeconds(15);
        return await cliente.ObtenerAsync(
            new ObtenerPedidoSolicitud { Id = id },
            deadline: plazo,
            cancellationToken: ct);
    }
}
```

## 5. Antipatrones y APIs obsoletas a evitar

- **Nunca usar `Grpc.Core` (paquete nativo heredado)**: está en mantenimiento con baja planificada (última versión 2.46.6). Usar `Grpc.AspNetCore`, `Grpc.Net.Client` y `Grpc.Core.Api` 2.85.0.
- **No crear un `GrpcChannel` por llamada**: abre sockets/handshakes TLS en cada request; compartir un único canal como singleton (o `AddGrpcClient<T>` con `IHttpClientFactory`).
- **No omitir `deadline`**: sin plazo, una llamada colgada retiene recursos indefinidamente.
- **No habilitar `ServiceConfig` con reintentos en operaciones no idempotentes** (ej. débitos sin clave de idempotencia): puede duplicar efectos secundarios.
- **No subir a 2.85.0 sin revisar límites de mensajes comprimidos**: desde 2.85.0 `MaxReceiveMessageSize` limita el payload **descomprimido** (protección contra *zip bombs* en gRPC).
