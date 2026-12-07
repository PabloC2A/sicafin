# Contratos, 2.85.0 y pruebas

## `.proto` y `Grpc.Tools`

```xml
<ItemGroup>
  <PackageReference Include="Google.Protobuf" />
  <PackageReference Include="Grpc.Core.Api" />
  <PackageReference Include="Grpc.Tools" PrivateAssets="all" />
  <Protobuf Include="**/*.proto" GrpcServices="Both" />
</ItemGroup>
```

`Grpc.Tools` trae `protoc` y el complemento de gRPC; genera el código en cada compilación bajo `obj/`, no se versiona. `GrpcServices` admite `Both`, `Client`, `Server` y `None`: el proyecto de contratos genera ambos; si solo lo consume el cliente, `Client`. Los `.proto` usan `syntax = "proto3"`, `option csharp_namespace` y paquete versionable (`sicafin.d12.v1` si se necesita).

Convenciones de SICAFIN en los mensajes: identificadores C#, `.proto` y SQLite en español sin tildes; UUID como `string` en formato `D` en minúsculas; fechas como `string` `yyyy-MM-dd`; UTC con `Z`; dinero en `int64` centavos y tasas en `int64` millonésimas (nunca `float`/`double`).

Compatibilidad: no renumerar ni reutilizar números de campo; añadir campos nuevos con número nuevo; `reserved` para los retirados; no cambiar un tipo de campo.

## Mensajes grandes

El mensaje completo se carga en memoria y se deserializa entero. Un `bytes` de más de 85 000 bytes cae en el montón de objetos grandes (LOH). Para archivos grandes, trocear con *streaming*; para evitar copias, `UnsafeByteOperations.UnsafeWrap(ReadOnlyMemory<byte>)` al enviar (no modificar los bytes mientras se usa) y `ByteString.Memory`/`Span` al leer.

## Qué cambió en 2.85.0 (29-oct-2026)

Diferencia real `v2.84.0...v2.85.0` (4 commits, 22 archivos):

- Se aplica `MaxReceiveMessageSize` mientras se **descomprime**: se lee como máximo un byte más allá del límite y se corta (`ResourceExhausted`), en servidor (`PipeExtensions`) y cliente (`StreamExtensions`) con el nuevo auxiliar `CommonGrpcProtocolHelpers.TryReadCompressedMessage`.
- La documentación de `GrpcServiceOptions.MaxReceiveMessageSize` y `GrpcChannelOptions.MaxReceiveMessageSize` indica ahora que el límite vale para el tamaño comprimido **y** el descomprimido.
- Actualización de dependencias .NET y JavaScript, y de la versión (`VersionInfo`).
- Sin cambios de API pública en `Grpc.Core.Api`.

2.84.0 (21-sep-2026) corrigió bytes corruptos tras un `GOAWAY` y un bloqueo en WASM de un solo hilo.

## Resultados probados (servidor Kestrel + cliente, .NET 10)

Servidor con `MaxReceiveMessageSize` de 1 MB y respuestas en gzip; cliente con el límite por defecto de 4 MB.

| Caso | 2.84.0 | 2.85.0 |
|---|---|---|
| 5 MB sin comprimir al servidor | `ResourceExhausted` | `ResourceExhausted` |
| 5 MB en gzip (~5 KB) al servidor | **Pasa** | `ResourceExhausted` |
| 900 KB en gzip al servidor | Pasa | Pasa |
| Respuesta de 5 MB en gzip al cliente | **Pasa** | `ResourceExhausted` |
| Respuesta de 3 MB en gzip al cliente | Pasa | Pasa |

Con 2.85.0 además:

| Caso | Resultado |
|---|---|
| Excepción en el servicio con `EnableDetailedErrors=false` | `Unknown`, `Exception was thrown by handler.` |
| `RpcException(FailedPrecondition, "regla")` con trailer `codigo-error` | El cliente recibe estado, detalle y trailer |
| Plazo de 300 ms contra un método de 3 s | `RpcException DeadlineExceeded` |
| Igual con `ThrowOperationCanceledOnCancellation` | `TaskCanceledException` |
| Servicio no mapeado | `Unimplemented`, `Service is unimplemented.` |
| `Unavailable` ×2 con reintento configurado | Éxito al tercer intento |
| `CallCredentials` sobre canal inseguro | `InvalidOperationException` |

No se probó: TLS con CA interna ni *pinning*, `Grpc.Net.ClientFactory`, compresión de peticiones desde un cliente real de producción, balanceo de carga, *keep-alive* ni gRPC-Web.

## Pruebas recomendadas

- Una por contrato: construir el servicio con dobles de la capa de aplicación y llamarlo con `ServerCallContext` de prueba, o levantar Kestrel en un puerto local con HTTP/2 y un canal real (más fiel).
- Una por mapeo de error: estado, mensaje y trailer `codigo-error`.
- Una por límite: mensaje justo en el límite y uno por encima, **comprimido y sin comprimir**.
- Una por plazo y cancelación: el servicio debe terminar al cancelar.
- Una por interceptor de sesión: sin token, con token vencido y con token válido.

## Revisión rápida

- [ ] Solo paquetes de grpc-dotnet; sin `Grpc.Core` nativo.
- [ ] Límites de envío y recepción explícitos en ambos lados, pensados para el tamaño **descomprimido**.
- [ ] Un canal compartido; `EnableMultipleHttp2Connections` si hay `HttpHandler` propio.
- [ ] Plazo en cada llamada; `CancellationToken` propagado.
- [ ] `EnableDetailedErrors=false` fuera de desarrollo.
- [ ] Errores de negocio con estado correcto y código propio en trailers.
- [ ] Reintentos solo sobre operaciones idempotentes.
- [ ] Sin `CallCredentials` sobre canales inseguros.
- [ ] Números de campo de `.proto` estables.
