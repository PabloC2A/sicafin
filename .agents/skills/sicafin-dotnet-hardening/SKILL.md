---
name: sicafin-dotnet-hardening
description: "Trigger: C#, .NET 10, backend, Dapper, SQLite, Dinero, Resultado, ValidadorSesion, AsyncLocal. Aplica reglas estrictas de dominio, persistencia y seguridad en src/."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Activar al codificar o revisar C# 14 / .NET 10 en `Dominio`, `Aplicacion`, `Infraestructura.*` o `Servicio`. Excluir SQL puro (`database/sqlite/`) y vistas `.axaml`.

## Hard Rules

- `SICAFIN.Dominio`: `0` dependencias externas; reglas de negocio aquí (`ADR-034`). `TreatWarningsAsErrors=true`, `Nullable=enable`; `*.cs` en UTF-8 BOM + CRLF.
- `Dinero` (`long` centavos) y `Tasa` (`long` millonésimas) con `MidpointRounding.AwayFromZero`; prohibido `float`, `double` o persistir `decimal`.
- `Guid.CreateVersion7()` minúsculas, `DateOnly`, `DateTimeOffset` UTC, `Resultado<T>` (`Error.Funcional`/`Tecnico`) sin excepciones de flujo, `YaProcesado` idempotente e identificadores sin tildes/`ñ` (`DEC-06`).
- `Dapper` vía `FabricaConexiones` (`00_pragmas.sql`, `Pooling=False`), `ctx_sesion()` en `AsyncLocal` (`SesionActual`), `BeginTransaction(deferred: false)` (`BEGIN IMMEDIATE`), `ITraductorErrores` + `SanitizarDetalle` (`[LoggerMessage]`) y `EjecutarSecuencialTrasRechazo`.
- `TimeProvider` en `ValidadorSesion`; `Datos:Proteccion=Ninguna` solo en `Development`; `Argon2` solo en `Datos`; `QuestPDF`/`ClosedXML` solo en `Reportes`.

## Decision Gates

| Situación | Acción |
|---|---|
| Cálculo con tasas o decimales | Usar `Dinero.AplicarTasa` / `MidpointRounding.AwayFromZero` |
| Rechazo exige persistir alerta PLA o fallo login | Usar `EjecutarSecuencialTrasRechazo` (`ROLLBACK` + tx nueva) |
| Trampa MTP, XamlX, PS 5.1 o roles | Consultar `references/gotchas.md` antes de reintentar |

## Execution Steps

1. Ubicar invariante en `SICAFIN.Dominio` y puerto en `SICAFIN.Aplicacion/Puertos/`.
2. Implementar comando con `YaProcesado`, `uow.Iniciar`, `ManejadoresDeTipo` y `SanitizarDetalle`.

Good: `var m = capital.AplicarTasa(tasa); using var tx = await uow.Iniciar(ct);`
Bad: `var m = (long)(capital * 0.12d); using var tx = cn.BeginTransaction();`

3. Validar `-warnaserror`, pruebas de dominio, `Arquitectura` e integración.

## Output Contract

Devolver cambios por capa confirmando `long`, `BEGIN IMMEDIATE`, `Pooling=False`, sanitización de logs y resultados de pruebas.

## References

- `references/gotchas.md`
- `.agents/skills/sicafin-csharp14/SKILL.md` (guía v3.0 de las 9 características oficiales de C# 14 / .NET 10)
- `src/SICAFIN.Dominio/Comun/Dinero.cs`
- `src/SICAFIN.Infraestructura.Datos/UnidadDeTrabajo.cs`
- `src/SICAFIN.Servicio/Modulos/Comun/ModuloComun.cs`
