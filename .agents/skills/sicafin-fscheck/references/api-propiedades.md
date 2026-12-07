# API de propiedades y ejecución (`FsCheck.Fluent` — 3.6.0)

Referencia C# agnóstica para **FsCheck 3.6.0** (`using FsCheck; using FsCheck.Fluent;`).

## 1. Formas testeables (`'Testable`)

Una propiedad puede ser un método o lambda que retorne:
- `bool`: pasa si devuelve `true`.
- `void` (`Action`): pasa si no lanza excepción (compatible con `Assert.*` de xUnit/NUnit).
- `Property`: resultado de combinadores `Prop.*` (`When`, `Label`, `And`, `Or`, `Classify`, `Collect`, `Trivial`).
- `Task`, `Task<bool>`, `Task<Property>` (soportado desde 3.1.0; en 3.6.0 también hay generadores para `ValueTask`/`ValueTask<T>`). Si un método async retorna `Task<T>` donde `T` no es testeable, convertir explícitamente a `Task`.

Las propiedades **no pueden ser genéricas**: declarar siempre tipos concretos en los parámetros.

## 2. Cuantificación explícita y condicionales perezosos

```csharp
using FsCheck;
using FsCheck.Fluent;

// Cuantificación explícita con Arbitrary personalizado
var paresOrdenados = ArbMap.Default.ArbFor<int[]>()
    .MapFilter(xs => xs.OrderBy(x => x).ToArray(), xs => EsOrdenado(xs));

Property prop = Prop.ForAll<int>(x =>
    Prop.ForAll(paresOrdenados, xs => EsOrdenado(Insertar(xs, x))));

// Evaluación perezosa OBLIGATORIA si el cuerpo puede lanzar excepción cuando la condición es falsa
Property divisionSegura = Prop.ForAll<int>(a =>
    new Func<bool>(() => 1 / a == 1 / a).When(a != 0));
```

- `When(bool)` / `Implies`: descarta casos donde la condición es `false`. Si se alcanza `MaxRejected` (por defecto `1000`) antes de juntar `MaxTest` (`100`) casos válidos, FsCheck falla con `Arguments exhausted after N tests`.
- **Cuándo reemplazar `When`**: si un filtro descarta muchos casos, construir entradas válidas directamente con `Gen`/`Arb` en vez de subir `MaxRejected`.

## 3. Composición y diagnóstico de fallos (`And`, `Or`, `Label`)

```csharp
Property compuesta = Prop.ForAll<int, int>((m, n) =>
{
    var suma = (long)m + n;
    return (suma - n == m).Label($"inversa-n (suma={suma})")
        .And((suma - m == n).Label($"inversa-m (suma={suma})"))
        .Label($"entrada=({m}, {n})");
});
```

- `And`: exige que ambas sub-propiedades pasen; falla si una falla; se rechaza solo si ambas son rechazadas.
- `Or`: pasa si cualquiera pasa; falla si ambas fallan.
- `Label(string)`: identifica qué sub-propiedad falló y adjunta valores intermedios al contraejemplo. Desde 3.3.3 se mejoró la propagación de etiquetas y *stamps* a través de `And`/`Or`.

## 4. Auditoría de distribución (`Trivial`, `Classify`, `Collect`)

Permiten comprobar que las entradas generadas realmente ejercitan los caminos interesantes:

```csharp
Prop.ForAll<int[]>(xs =>
    xs.Reverse().Reverse().SequenceEqual(xs)
        .Trivial(xs.Length == 0)
        .Classify(xs.Length == 1, "unitario")
        .Classify(xs.Length > 10, "largo")
        .Collect($"len={xs.Length}"));
```

- `Trivial(cond)`: reporta el porcentaje de casos triviales.
- `Classify(cond, etiqueta)`: acumula porcentajes por categoría (un caso puede pertenecer a varias).
- `Collect(valor)`: agrupa y reporta el histograma de valores observados.

## 5. Ejecución directa (`Check` y `Config` inmutable)

Cuando ejecutás una propiedad desde un `[Fact]`, consola o script:

- `prop.QuickCheckThrowOnFailure()` — 100 pruebas, lanza excepción al fallar (recomendado dentro de test runners).
- `prop.VerboseCheckThrowOnFailure()` — imprime cada entrada generada y cada paso de *shrinking*.
- `prop.Check(config)` — usa un `Config` inmutable derivado de `Config.QuickThrowOnFailure`, `Config.Quick`, `Config.Verbose`, `Config.VerboseThrowOnFailure` o `Config.Default`:

```csharp
var config = Config.QuickThrowOnFailure
    .WithMaxTest(250)
    .WithStartSize(1)
    .WithEndSize(100)
    .WithMaxRejected(1000)
    .WithArbitrary([typeof(MisGeneradores)])
    .WithQuietOnSuccess(true);

prop.Check(config);
```

Métodos inmutables disponibles en `Config` (3.6.0): `WithMaxTest`, `WithMaxRejected`, `WithStartSize`, `WithEndSize`, `WithArbitrary`, `WithReplay`, `WithParallelRunConfig`, `WithQuietOnSuccess`, `WithRunner`, `WithName`, `WithEvery`, `WithEveryShrink`.

## 6. Reproducción por semilla (`Replay`) y paralelismo (`ParallelRunConfig`)

Desde 3.3.2, cada fallo incluye la semilla `(s1, s2)` y una pista de `Replay`:
- Por `Config`: `Config.QuickThrowOnFailure.WithReplay(1145655947UL, 296144285UL)`.
- Por atributo: `[Property(Replay = "1145655947,296144285")]`.
- En 3.3.3+ se corrigió el `NullReferenceException` al usar `Replay` junto con `Implies`/`When`.

Para acelerar propiedades CPU-intensivas o ejecutar propiedades asíncronas:
- CPU-bound: `Config.QuickThrowOnFailure.WithParallelRunConfig(new ParallelRunConfig(Environment.ProcessorCount))`.
- I/O-bound asíncrono (sin contención): `new ParallelRunConfig(1)`.
