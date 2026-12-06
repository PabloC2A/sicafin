---
name: sicafin-grpc
description: "Trigger: gRPC, .proto, Grpc.AspNetCore, Grpc.Net.Client, RpcException, StatusCode, interceptor, deadline, canal gRPC, Kestrel HTTP/2. Diseña y revisa servicios y clientes gRPC con gRPC .NET 2.85.0."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Diseña, escribe y revisa servicios y clientes gRPC con **gRPC para .NET 2.85.0** (estable, 29-oct-2026): `Grpc.AspNetCore`, `Grpc.Net.Client` y `Grpc.Core.Api` 2.85.0 (`net8.0`/`net9.0`/`net10.0`), `Grpc.Tools` 2.85.0 y `Google.Protobuf` 3.36.2. Fuentes: https://github.com/grpc/grpc-dotnet (tags `v2.84.0` y `v2.85.0`), https://grpc.io/docs/languages/csharp/, Microsoft Learn (gRPC en ASP.NET Core), NuGet y una prueba real servidor + cliente en .NET 10.

## Hard Rules

- Solo la implementación **grpc-dotnet**. `Grpc.Core` (la biblioteca nativa) está en modo mantenimiento, con baja planificada por el proyecto; su última versión es 2.46.6: no usarla. `using Grpc.Core;` sigue siendo válido porque `RpcException`, `StatusCode`, `Metadata` y `ServerCallContext` viven en `Grpc.Core.Api`.
- **Novedad 2.85.0 (seguridad):** el límite de recepción (`MaxReceiveMessageSize`) se aplica también al tamaño **descomprimido**. Probado con la misma sonda: un mensaje de 5 MB comprimido con gzip a ~5 KB contra un límite de 1 MB pasaba en 2.84.0 y en 2.85.0 devuelve `ResourceExhausted`; igual en el cliente (límite 4 MB, respuesta de 5 MB). No subir la versión del servidor sin revisar los límites.
- Fijar siempre `MaxReceiveMessageSize`/`MaxSendMessageSize` en servidor **y** cliente; los valores por defecto son 4 MB (recepción) y sin límite (envío).
- Un solo `GrpcChannel` reutilizable y compartido; los clientes generados son baratos. Con `HttpHandler` propio, `EnableMultipleHttp2Connections = true`.
- Toda llamada lleva **plazo** (`deadline`) y el servidor pasa `context.CancellationToken` a todo lo asíncrono. No existe plazo por defecto.
- `EnableDetailedErrors = false`: una excepción de la implementación llega como `Unknown` con el texto genérico `Exception was thrown by handler.` (probado). Para errores de negocio, lanzar `RpcException(Status, Metadata)` con un código propio en los trailers (probado: `codigo-error`).
- Reintentos solo con `ServiceConfig` y códigos seguros (`Unavailable`), y solo en operaciones **idempotentes**: una llamada ya *comprometida* (el cliente recibió cabeceras) no se reintenta. Cobertura de escrituras: ver el choque de abajo.
- `CallCredentials` solo sobre canal seguro; en canal inseguro lanza `InvalidOperationException` (probado) salvo `UnsafeUseInsecureChannelCallCredentials`, que no se usa en producción.
- No inventar API: `Grpc.Core.Api` 2.85.0 no cambió; la 2.85.0 solo trae el límite descomprimido y actualizaciones de dependencias. `Google.Protobuf` 4.0 está en candidata: no usarla.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Cuándo sí/no usar gRPC, matriz Unary vs Streaming, patrones C# 14 y antipatrones | `references/cuando-usar-y-patrones.md` |
| `AddGrpc`, opciones de servicio, interceptores, errores, Kestrel, límites | `references/servidor.md` |
| `GrpcChannel`, opciones, plazos, reintentos, interceptores de cliente, TLS, rendimiento | `references/cliente.md` |
| `.proto`, `Grpc.Tools`, mensajes grandes, qué cambió en 2.85.0, resultados probados, pruebas | `references/contratos-y-pruebas.md` |

## Choques con el repositorio

`Directory.Packages.props` ya fija 2.85.0 en `Grpc.AspNetCore`, `Grpc.Net.Client`, `Grpc.Core.Api` y `Grpc.Tools`, y `Google.Protobuf` 3.36.2: coherente. `SICAFIN.Contratos` genera cliente y servidor (`GrpcServices="Both"`); `Servicio` usa Kestrel con TLS (`ServidorGrpc.cs`) y límite de 32 MB; el cliente (`CanalServicio.cs`) fija los mismos límites, `SocketsHttpHandler` con `EnableMultipleHttp2Connections`, pinning SPKI e interceptor de sesión. Los reintentos de escritura son **propios** (`MaximoIntentosEscritura` 1-3, `CA-13`) y no usan `ServiceConfig`: correcto para operaciones no idempotentes. Cambiar versiones exige `packages.lock.json` y `LICENCIAS_TERCEROS.md` (`DEC-88`). Con 2.85.0 un mensaje que **descomprimido** pase de 32 MB se rechaza.

## Execution Steps

1. Confirmar rol (servidor o cliente), versión y límites.
2. Leer la referencia que corresponda.
3. Escribir, compilar y probar con una llamada real (estado, plazo y tamaño).

## Output Contract

Código mínimo, límites y plazos explícitos, y qué se verificó en ejecución frente a lo que viene solo de la documentación.

## References

- `references/cuando-usar-y-patrones.md`
- `references/servidor.md`
- `references/cliente.md`
- `references/contratos-y-pruebas.md`
- `.agents/skills/sicafin-windows/references/certificados.md`
