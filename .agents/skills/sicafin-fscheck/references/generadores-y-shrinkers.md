# Generadores, Shrinkers y `Arbitrary<T>` en FsCheck 3.6.0

Referencia C# agnóstica (`using FsCheck; using FsCheck.Fluent;`).

## 1. Modelo v3: `Gen<T>`, `Arbitrary<T>` e `IArbMap`

En FsCheck 3.x desapareció el registro global estático mutable (`Arb.Register` de v2). Todo mapa de generadores es inmutable mediante `IArbMap`:
- `ArbMap.Default`: mapa inmutable con todos los `Arbitrary` por defecto.
- `ArbMap.Default.ArbFor<T>()`: obtiene `Arbitrary<T>` (generador + shrinker).
- `ArbMap.Default.GeneratorFor<T>()`: obtiene solo `Gen<T>`.
- `Arb.From(gen)` o `gen.ToArbitrary()`: crea `Arbitrary<T>` **sin shrinker** (devuelve secuencia vacía).
- `Arb.From(gen, shrinker)`: empaqueta `Gen<T>` con un shrinker `Func<T, IEnumerable<T>>`.
- `arb.Convert(to, from)`: proyecta `Arbitrary<A>` en `Arbitrary<B>` **conservando el shrinker** de `A`. Es la forma recomendada para tipos de valor y envoltorios de dominio.
- `arb.Filter(pred)` / `arb.MapFilter(map, pred)`: filtra/mapea valores y filtra los *shrinks* para que sigan cumpliendo el predicado. Preferir `MapFilter` o `Convert` sobre `Filter` puro.

## 2. Combinadores de `FsCheck.Fluent.Gen` (verificados en 3.6.0)

| Categoría | Métodos C# | Uso y detalles |
|---|---|---|
| Básicos | `Gen.Constant(v)`, `Gen.Fresh(() => ...)`, `Gen.Choose(min, max)` | `Choose` es inclusivo en ambos extremos (y tolera `min > max`). `Fresh` crea una instancia nueva en cada muestra. |
| Selección | `Gen.Elements(seq)`, `Gen.GrowingElements(seq)`, `Gen.OneOf(gens)`, `Gen.Frequency((peso, gen), ...)` | `GrowingElements` amplía el prefijo según `size`. `Frequency` lanza `ArgumentException` si suma de pesos ≤ 0. |
| Colecciones | `gen.ListOf()`, `gen.ListOf(n)`, `gen.NonEmptyListOf()`, `gen.ArrayOf()`, `gen.ArrayOf(n)`, `gen.Array2DOf()`, `Gen.SubListOf(seq)`, `Gen.Shuffle(seq)` | `ListOf`/`ArrayOf` escalan su longitud con `size`; `ListOf(n)`/`ArrayOf(n)` fijan longitud exacta. |
| Composición y tuplas | `gen.Two()`, `gen.Three()`, `gen.Four()`, `gen.Zip(g2)`, `gen.Zip(g2, g3)`, `Gen.CollectToList/Array/Sequence` | Soporta LINQ completo: `from a in g1 from b in g2 where ... select ...` (`Select`, `SelectMany`, `Where`). |
| Control de tamaño | `Gen.Sized(s => ...)`, `gen.Resize(n)`, `gen.ScaleSize(f)` | Esencial en matrices (`Math.Sqrt(s)`) y tipos recursivos (`s == 0` caso base, `s / 2` recursión). |
| Nulos y particiones | `gen.OrNull()`, `gen.Or(otroGen)`, `Gen.Piles(n, sum)` | `OrNull()` inyecta `null` en tipos referencia; `Piles(n, sum)` reparte una suma entera en `n` partes. |
| Diagnóstico | `gen.Sample(size, count)` | Útil al depurar un generador en REPL/prueba exploratoria; no usar dentro de propiedades. |

> Nota: `Gen.delay` (3.5.0) y `Gen.pick`/`Gen.tryPick` (3.3.3) están disponibles en `FsCheck.FSharp.GenModule` si necesitás construcción diferida o selección filtrada desde F# o interop directo.

## 3. Generadores integrados y novedades de FsCheck 3.6.0

- **Añadidos en 3.6.0 (`netstandard2.1`)**: `System.Index`, `System.Range`, `Memory<T>`, `ReadOnlyMemory<T>`, `ReadOnlySequence<T>`, `ValueTask`, `ValueTask<T>`.
- **Añadidos en 3.6.0 (`net8.0`+)**: `System.Half`, `Int128`, `UInt128`, `DateOnly`, `TimeOnly`, `System.Text.Rune`.
- **Añadido en 3.6.0 (nulos explícitos)**: **`NullableRef<T>`** — genera `null` 1/8 de las veces. En FsCheck v3, los generadores por defecto de tipos referencia (`string`, clases, `record`) **no generan `null`**; usá `NullableRef<T>` cuando el contrato admita nulos.
- **Reflexión en v3 (3.2.0–3.3.4)**: soporte nativo para C# `record`, `record struct`, tuplas, enums y uniones discriminadas.
- **Escala por tamaño**: los tipos numéricos generan valores acotados por `size` (`StartSize=1`..`EndSize=100`). Para explorar todo el rango del tipo usar `DoNotSize<T>` o `IntWithMinMax`.

## 4. Wrappers integrados (`namespace FsCheck`)

| Wrapper | Garantía | Acceso |
|---|---|---|
| `PositiveInt` / `NonNegativeInt` / `NegativeInt` / `NonZeroInt` | `> 0`, `>= 0`, `< 0`, `!= 0` | `.Get` |
| `IntWithMinMax` | Incluye `int.MinValue` y `int.MaxValue` | `.Get` |
| `NormalFloat` | `double` finito (sin `NaN` ni `Infinity`) | `.Get` |
| `NonEmptyString` / `StringNoNullChar` / `UnicodeString` | Cadenas no vacías / sin `\0` / Unicode | `.Get` |
| `NonEmptyArray<T>` / `NonEmptySet<T>` / `FixedLengthArray<T>` | Colecciones con ≥1 elemento o tamaño fijo | `.Get` |
| `NullableRef<T>` | Referencia que genera `null` con prob. 1/8 (3.6.0) | `.Item` |
| `DoNotShrink<T>` / `DoNotSize<T>` | Desactiva shrinking / desactiva escala por `size` | `.Item` |

## 5. Definir y registrar `Arbitrary<T>` personalizados

FsCheck detecta métodos `public static Arbitrary<T>` por su tipo de retorno (no requiere atributos en la clase). Podés recibir `Arbitrary<TArg>` o `IArbMap` como parámetros para componer generadores genéricos o compuestos:

```csharp
using FsCheck;
using FsCheck.Fluent;

public readonly record struct Porcentaje(int PuntosBase); // 0..10_000 (0.00 %..100.00 %)

public sealed class GeneradoresPersonalizados
{
    // Conserva el shrinker entero (encoge hacia 0) usando Arb.From(gen, shrinker):
    public static Arbitrary<Porcentaje> PorcentajeValido() =>
        Arb.From(
            Gen.Choose(0, 10_000).Select(pb => new Porcentaje(pb)),
            p => p.PuntosBase == 0
                ? []
                : [new Porcentaje(0), new Porcentaje(p.PuntosBase / 2), new Porcentaje(p.PuntosBase - 1)]);

    // Proyección que hereda automáticamente el shrinker de PositiveInt:
    public static Arbitrary<TimeSpan> DuracionPositiva() =>
        ArbMap.Default.ArbFor<PositiveInt>()
            .Convert(p => TimeSpan.FromSeconds(p.Get), ts => PositiveInt.NewPositiveInt((int)ts.TotalSeconds));

    // Inyección de IArbMap para tipos genéricos/compuestos:
    public static Arbitrary<List<T>> ListaCorta<T>(IArbMap mapa) =>
        mapa.GeneratorFor<T>()
            .ListOf()
            .Resize(10)
            .Select(xs => xs.ToList())
            .ToArbitrary();
}
```

## 6. Generadores recursivos seguros (sin `StackOverflowException`)

```csharp
public abstract record Nodo;
public sealed record Hoja(int Valor) : Nodo;
public sealed record Rama(Nodo Izquierda, Nodo Derecha) : Nodo;

public static Gen<Nodo> ArbolSeguro() => Gen.Sized(Construir);

private static Gen<Nodo> Construir(int size)
{
    var hoja = ArbMap.Default.GeneratorFor<int>().Select<int, Nodo>(v => new Hoja(v));
    if (size <= 0)
    {
        return hoja;
    }

    var sub = Construir(size / 2);
    var rama = sub.Two().Select<Tuple<Nodo, Nodo>, Nodo>(t => new Rama(t.Item1, t.Item2));
    return Gen.OneOf(hoja, rama);
}
```
