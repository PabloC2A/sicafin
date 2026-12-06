# API de propiedades y ejecución (`FsCheck.Fluent`)

Referencia C# para **FsCheck 3.6.0** (`using FsCheck; using FsCheck.Fluent;`).

## 1. Tipos testeables (`'Testable`)

Una propiedad puede ser un método o lambda que retorne:
- `bool`: pasa si retorna `true`.
- `void` (`Action`): pasa si no lanza excepción (ideal con `Assert.*` de xUnit).
- `Property`: resultado de combinadores `Prop.*` (`When`, `Label`, `And`, `Or`, `Classify`, `Collect`, `Trivial`).
- `Task`, `Task<bool>`, `Task<Property>` (desde 3.1.0; en 3.6.0 también hay generadores para `ValueTask`/`ValueTask<T>`). Si un método async retorna `Task<T>` donde `T` no es testeable, hacer upcast explícito a `Task`.

Las propiedades **no pueden ser genéricas** (`public bool Prop<T>(T x)` falla); declarar tipos concretos.

## 2. Cuantificación y condicionales

```csharp
using FsCheck;
using FsCheck.Fluent;

// Cuantificación explícita con Arbitrary personalizado
var arbCentavos = Gen.Choose(1, 1_000_000).ToArbitrary();
Property prop = Prop.ForAll(arbCentavos, c => Dinero.DeCentavos(c).Centavos == c);

// Condicional perezoso (OBLIGATORIO si el cuerpo puede lanzar excepción cuando la condición es falsa)
Property divisionSegura = Prop.ForAll<int>(a =>
    new Func<bool>(() => 1 / a == 1 / a).When(a != 0));
```

- `When(bool)` / `Implies`: descarta casos donde la condición es `false`. Si se alcanza `MaxRejected` (por defecto `1000`) antes de completar `MaxTest` (`100`), FsCheck falla con `Arguments exhausted after N tests`.
- **Regla práctica**: si la condición rechaza más del ~20 % de los casos, construir un `Gen<T>` / `Arbitrary<T>` válido en lugar de filtrar con `When`.

## 3. Composición y etiquetas (`And`, `Or`, `Label`)

```csharp
Property compuesta = Prop.ForAll<int, int>((m, n) =>
{
    var suma = (long)m + n;
    return (suma - n == m).Label($"inversa-n: suma={suma}")
        .And((suma - m == n).Label($"inversa-m: suma={suma}"))
        .Label($"entrada=({m},{n})");
});
```

- `And`: exige que ambas sub-propiedades pasen; falla si cualquiera falla; se rechaza si ambas son rechazadas.
- `Or`: pasa si cualquiera pasa; falla si ambas fallan.
- `Label(string)`: muestra qué sub-propiedad falló y permite adjuntar valores intermedios al contraejemplo. En 3.3.3+ se corrigió la propagación de `Label` y `Classify` con `And`/`Or`.

## 4. Observación de distribución (`Trivial`, `Classify`, `Collect`)

Útiles para auditar que el generador realmente cubre casos interesantes y no solo entradas triviales:

```csharp
Prop.ForAll<int[]>(xs =>
    xs.Reverse().Reverse().SequenceEqual(xs)
        .Trivial(xs.Length == 0)
        .Classify(xs.Length == 1, "unitario")
        .Classify(xs.Length > 10, "largo")
        .Collect($"len={xs.Length}"));
```

## 5. Ejecución directa (`Check` y `Config`)

Cuando no se usa `[Property]` (por ejemplo dentro de un `[Fact]` con `Prop.ForAll`):

- `prop.QuickCheckThrowOnFailure()` — 100 pruebas, lanza excepción al fallar (recomendado dentro de `[Fact]`).
- `prop.VerboseCheckThrowOnFailure()` — igual, imprimiendo cada caso generado y cada *shrink*.
- `prop.Check(config)` — usa un `Config` inmutable derivado de `Config.QuickThrowOnFailure` o `Config.Default`:

```csharp
var config = Config.QuickThrowOnFailure
    .WithMaxTest(250)
    .WithStartSize(1)
    .WithEndSize(100)
    .WithMaxRejected(1000)
    .WithArbitrary([typeof(GeneradoresDominio)])
    .WithQuietOnSuccess(true);

prop.Check(config);
```

## 6. Reproducción determinista (`Replay`) y paralelismo

Al fallar, FsCheck 3.3.2+ imprime el mensaje con la semilla `(seed1, seed2)` y sugerencia de `Replay`:
- Con `Config`: `Config.QuickThrowOnFailure.WithReplay(1145655947UL, 296144285UL)`.
- Con `[Property]`: `[Property(Replay = "1145655947,296144285")]`.
- En 3.3.3+ se corrigió el `NullReferenceException` al combinar `Replay` con `Implies`/`When`.

Para propiedades intensivas en CPU o E/S asíncrona, usar `ParallelRunConfig`:
- CPU-bound: `Config.QuickThrowOnFailure.WithParallelRunConfig(new ParallelRunConfig(Environment.ProcessorCount))`.
- I/O-bound async: `MaxDegreeOfParallelism = 1` evita contención en SQLite (`BEGIN IMMEDIATE`).
