---
name: sicafin-fscheck
description: "Trigger: FsCheck, [Property], [Properties], property-based testing, pruebas basadas en propiedades, Gen, Arb, ArbMap, Prop.ForAll, shrinker, Replay, Machine, StateMachine, FsCheck.Xunit.v3. Enseña cuándo, dónde y cómo usar FsCheck 3.6.0 para sacar valor real en C#/.NET."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "2.0"
---

## Activation Contract

Usa esta skill para decidir **si conviene** aplicar *property-based testing* (PBT) y para diseñar, escribir o revisar propiedades efectivas con **FsCheck 3.6.0** y **`FsCheck.Xunit.v3` 3.6.0** en C#/.NET (targeting `net8.0`+ / `netstandard2.1`). Fuentes: documentación oficial (`Properties`, `TestData`, `RunningTests`, `TipsAndTricks`, `StatefulTestingNew`), releases hasta **3.6.0** (21-oct-2026) y API compilada de `FsCheck 3.6.0`.

FsCheck complementa (no reemplaza) las pruebas por ejemplos: en lugar de afirmar un caso puntual (`f(2) == 4`), especificas una **ley universal** que debe cumplirse para todo el espacio de entradas válidas; FsCheck genera cientos de casos, explora bordes que un humano olvida y **reduce (*shrinks*)** cualquier fallo al contraejemplo mínimo.

## Hard Rules

- **Usar FsCheck solo donde exista una ley verificable sobre un espacio de entradas** (parsers/serializadores, aritmética, reglas de negocio puras, estructuras de datos, optimizaciones con oráculo simple, máquinas de estado). **No usar FsCheck** para mapeos triviales 1:1, flujos acoplados a I/O lento/red/UI, ni reglas de un único caso donde un `[Fact]` es más claro y rápido.
- **Prohibido escribir tautologías**: si el test reimplementa la misma fórmula del código bajo prueba, no prueba nada. Elegir un patrón real (ida y vuelta, invariante, idempotencia, oráculo simple, relación metamórfica o modelo de estado).
- **Usar API de FsCheck v3 (3.6.0)**: `using FsCheck; using FsCheck.Fluent;` en C# y `using FsCheck.Xunit;` desde el paquete `FsCheck.Xunit.v3` (para xUnit v3 / 4.x). Nunca usar API v2 eliminada (`Arb.Default`, `Arb.Register` global mutable).
- **Propiedades no genéricas y retornos testeables**: anotar tipos concretos; retornar `bool`, `void` (con `Assert.*`), `Property`, `Task`, `Task<bool>` o `Task<Property>`. Si un método async retorna `Task<T>` no testeable, hacer upcast explícito a `Task`.
- **Construir entradas válidas en vez de filtrar**: usar `Gen.Choose`, `Select`, `Arb.Convert` o wrappers (`PositiveInt`, `NonEmptyString`) antes que `When`/`Where`. Cuando `When` sea inevitable y el cuerpo pueda lanzar excepción, envolverlo en `new Func<bool>(() => ...)` para evaluación perezosa.
- **Preservar el *shrinking***: nunca mutar argumentos generados dentro de la propiedad (construir el objeto mutable adentro o usar `DoNotShrink<T>`). Preferir `arb.Convert(to, from)` sobre `gen.ToArbitrary()` (que deja el shrinker vacío).
- **Aprovechar generadores nativos de 3.6.0**: en `net8.0`+ ya vienen con generador y shrinker `DateOnly`, `TimeOnly`, `Half`, `Int128`, `UInt128`, `Rune`, `Index`, `Range`, `Memory<T>`, `ReadOnlyMemory<T>`, `ReadOnlySequence<T>`, `ValueTask` y `ValueTask<T>`. Los tipos referencia **no generan `null` por defecto** en v3: usar `NullableRef<T>` (3.6.0, `null` 1/8 de las veces) o `Gen.OrNull` para probar nulos.
- **Controlar tamaño en generadores recursivos**: usar `Gen.Sized` con caso base en `size == 0` y reducción `size / 2` para evitar `StackOverflowException`.
- **Auditar distribución y gestionar semillas**: usar `Classify`/`Collect`/`Trivial` al diseñar generadores complejos para confirmar que no son triviales; usar `Replay` solo para depurar un fallo y luego promover el contraejemplo mínimo a un `[Fact]`/`[Theory]` de regresión retirando `Replay`.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Decidir si conviene PBT, elegir el patrón de propiedad adecuado y evitar antipatrones | `references/patrones-de-valor.md` |
| Escribir propiedades en C# (`Prop`, `When` perezoso, `And`/`Or`, `Label`, `Classify`, `Config`, `Replay`, `ParallelRunConfig`) | `references/api-propiedades.md` |
| Diseñar generadores y shrinkers (`Gen`, LINQ, `Arb`, `ArbMap.Default`, `IArbMap`, wrappers y tipos 3.6.0) | `references/generadores-y-shrinkers.md` |
| Integrar con `FsCheck.Xunit.v3` (`[Property]`/`[Properties]`, `Timeout`, `IAsyncLifetime`) o probar sistemas con estado (`Machine`/`Operation`) | `references/xunit-v3-y-stateful.md` |

## Execution Steps

1. Validar contra `references/patrones-de-valor.md` que el problema se beneficia de PBT (si no, escribir `[Fact]`/`[Theory]`).
2. Elegir el patrón de propiedad (ida y vuelta, invariante, idempotencia, oráculo, metamórfica o máquina de estado) y definir qué debe cumplirse sin duplicar la implementación.
3. Elegir wrappers/generadores integrados de 3.6.0 o componer un `Arbitrary<T>` constructivo preservando *shrinking*.
4. Etiquetar sub-propiedades con `Label` y comprobar con `Classify`/`Collect` que los casos cubren bordes reales sin `Arguments exhausted`.
5. Al encontrar un fallo, reproducir con `Replay`, corregir el bug, fijar el contraejemplo mínimo como test de regresión y retirar `Replay`.

## Output Contract

Entregar:
- Justificación breve de por qué PBT aporta valor en este caso y qué patrón de propiedad se aplicó.
- Propiedad y generadores/shrinkers mínimos en API FsCheck 3.6.0 (`FsCheck.Fluent` / `FsCheck.Xunit.v3`), sin tautologías ni filtros destructivos.
- Resultado de ejecución real confirmando 0 fallos y ausencia de `Arguments exhausted`.

## References

- `references/patrones-de-valor.md`
- `references/api-propiedades.md`
- `references/generadores-y-shrinkers.md`
- `references/xunit-v3-y-stateful.md`
