---
name: sicafin-fscheck
description: "Trigger: FsCheck, [Property], [Properties], property-based testing, pruebas basadas en propiedades, Gen, Arb, ArbMap, Prop.ForAll, shrinker, Replay, FsCheck.Xunit.v3. Escribe y revisa pruebas basadas en propiedades con FsCheck 3.6.0 y FsCheck.Xunit.v3 en C#/.NET 10."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, escribe y revisa pruebas basadas en propiedades en C# con **FsCheck 3.6.0** y **FsCheck.Xunit.v3 3.6.0** sobre `xunit.v3` 4.x en .NET 10. Fuentes: https://fscheck.github.io/FsCheck/ (`Properties`, `TestData`, `RunningTests`, `TipsAndTricks`), https://github.com/fscheck/FsCheck/releases (hasta `3.6.0`, 21-oct-2026) y la API compilada del paquete `FsCheck` 3.6.0 (`net8.0`).

## Hard Rules

- Usar namespaces de **FsCheck v3**: `FsCheck`, `FsCheck.Fluent` (API C#: `Gen`, `Arb`, `ArbMap`, `Prop`, `Check`) y `FsCheck.Xunit` (del paquete `FsCheck.Xunit.v3`, nunca `FsCheck.Xunit` de xUnit v2). No usar API v2 (`Arb.Default`, `Arb.Register` global mutable).
- Toda propiedad debe ser **no genérica** (anotar tipos concretos) y retornar `bool`, `void` (con `Assert.*`), `Property`, `Task`, `Task<bool>` o `Task<Property>`. Si un método retorna `Task<T>` donde `T` no es testeable, convertirlo explícitamente a `Task`.
- En condicionales (`When` / `Implies`), envolver expresiones que puedan fallar en `new Func<bool>(() => ...)` para evaluación perezosa; si el filtro descarta demasiados casos (`Arguments exhausted`), reemplazar `When`/`Where` por un generador constructivo (`Gen.Choose`, `Select`, `Arb.MapFilter`).
- Los tipos por referencia (`string`, clases, `record`) **no generan `null` por defecto** en v3; usar `NullableRef<T>` (nuevo en 3.6.0, genera `null` 1/8 de las veces) o `Gen.OrNull` cuando se prueben nulos explícitamente.
- En 3.6.0 (`net8.0`+), `DateOnly`, `TimeOnly`, `Half`, `Int128`, `UInt128`, `Rune`, `Index`, `Range`, `Memory<T>`, `ReadOnlyMemory<T>`, `ReadOnlySequence<T>`, `ValueTask` y `ValueTask<T>` ya tienen generador y shrinker integrados; no reescribirlos salvo para acotar rangos de dominio.
- Nunca mutar un argumento generado dentro de la propiedad: rompe el *shrinking* y produce contraejemplos falsos. Construir el objeto mutable dentro de la propiedad o envolver con `DoNotShrink<T>`.
- Generadores recursivos deben controlar el tamaño con `Gen.Sized` y reducirlo (`size / 2`) con caso base en `size == 0` para evitar `StackOverflowException`.
- Para dominio SICAFIN (`Dinero`, `Tasa`, fechas operativas): generar `long` centavos o `int` acotados con `Gen.Choose`/`PositiveInt`/`NonNegativeInt`, nunca `float`/`double`.
- Reproducir fallos con la semilla reportada (`Replay = "s1,s2"` en `[Property]` o `Config.Quick.WithReplay(s1, s2)`), nunca ignorar ni subir `MaxRejected` para esconder un generador sesgado.

## Decision Gates

| Necesidad | Leer |
|---|---|
| `Prop.ForAll`, `When` perezoso, `And`/`Or`, `Label`, `Classify`, `Collect`, `Config`, `Replay`, `ParallelRunConfig`, `Task` | `references/api-propiedades.md` |
| `Gen`, LINQ, `Arb`, `ArbMap.Default`, `IArbMap`, shrinkers, wrappers y generadores integrados en 3.6.0 | `references/generadores-y-shrinkers.md` |
| `FsCheck.Xunit.v3`, `[Property]`/`[Properties]`, `Timeout`, `IAsyncLifetime`, `[Trait]` y trampas comunes | `references/xunit-v3-y-practicas.md` |

## Choques con el repositorio

`Directory.Packages.props` ya fija `FsCheck` **3.6.0**, `FsCheck.Xunit.v3` **3.6.0** y `xunit.v3` **4.0.3** en `tests/SICAFIN.Pruebas`; no hay choque de versiones ni hace falta tocar `packages.lock.json` (`DEC-88`). Hoy solo `tests/SICAFIN.Pruebas/Dominio/Comun/DineroPruebas.cs` usa `[Property]` (2 propiedades simples). Toda prueba en `SICAFIN.Pruebas` debe llevar `[Trait("Categoria", ...)]`, `[Trait("Historia", ...)]` y `[Trait("Criterio", ...)]` según `sicafin-qa-pruebas`.

## Execution Steps

1. Identificar la invariante algebraica o de dominio (simetría, idempotencia, conservación de centavos, ida y vuelta, orden, no-negatividad).
2. Elegir wrappers integrados (`PositiveInt`, `NonNegativeInt`, `NonEmptyString`, `NullableRef<T>`, `DateOnly`) o construir un `Arbitrary<T>` en `references/generadores-y-shrinkers.md`.
3. Escribir `[Property]` con `[Trait]` y etiquetas `Label` si combina varias aserciones (`And`).
4. Ejecutar `dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=<UNIDAD>"` y verificar que no haya `Arguments exhausted`.

## Output Contract

Propiedad mínima, determinista al reproducir por semilla (`Replay`), con generadores constructivos (sin descartes masivos), `[Trait]` de trazabilidad y evidencia de ejecución real en verde.

## References

- `references/api-propiedades.md`
- `references/generadores-y-shrinkers.md`
- `references/xunit-v3-y-practicas.md`
- `.agents/skills/sicafin-qa-pruebas/SKILL.md`
