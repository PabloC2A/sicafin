# Generadores, Shrinkers y `Arbitrary<T>` en FsCheck 3.6.0

Referencia C# (`using FsCheck; using FsCheck.Fluent;`).

## 1. Arquitectura v3: `Gen<T>`, `Arbitrary<T>` y `IArbMap`

En FsCheck 3.x se eliminó el registro estático global mutable (`Arb.Register` de v2). Todo mapa de generadores es inmutable vía `IArbMap`:
- `ArbMap.Default`: mapa inmutable con todos los generadores integrados.
- `ArbMap.Default.ArbFor<T>()`: obtiene `Arbitrary<T>` (generador + shrinker).
- `ArbMap.Default.GeneratorFor<T>()`: obtiene solo `Gen<T>`.
- `Arb.From(gen)` o `gen.ToArbitrary()`: crea `Arbitrary<T>` **sin shrinker** (`Shrinker` devuelve vacío).
- `Arb.From(gen, shrinker)`: crea `Arbitrary<T>` con generador y función `Func<T, IEnumerable<T>>`.
- `arb.Convert(to, from)`: proyecta un `Arbitrary<A>` existente en `Arbitrary<B>` **preservando el shrinker**.
- `arb.Filter(pred)` / `arb.MapFilter(map, pred)`: filtra/mapea valores y filtra shrinks. Preferir `MapFilter` o `Convert` sobre `Filter` puro.

## 2. Combinadores de `FsCheck.Fluent.Gen` (verificados en 3.6.0)

| Categoría | Métodos C# | Notas |
|---|---|---|
| Básicos | `Gen.Constant(v)`, `Gen.Fresh(() => ...)`, `Gen.Choose(min, max)` | `Choose` es inclusivo en ambos extremos y tolera orden invertido. |
| Selección | `Gen.Elements(seq)`, `Gen.GrowingElements(seq)`, `Gen.OneOf(gens)`, `Gen.Frequency((peso, gen), ...)` | `Frequency` lanza `ArgumentException` si suma de pesos ≤ 0. |
| Colecciones | `gen.ListOf()`, `gen.ListOf(n)`, `gen.NonEmptyListOf()`, `gen.ArrayOf()`, `gen.ArrayOf(n)`, `gen.Array2DOf()`, `Gen.SubListOf(seq)`, `Gen.Shuffle(seq)` | La longitud de `ListOf`/`ArrayOf` escala con `size`. |
| Tuplas y composición | `gen.Two()`, `gen.Three()`, `gen.Four()`, `gen.Zip(g2)`, `gen.Zip(g2, g3)`, `Gen.CollectToList/Array/Sequence` | También LINQ: `from a in g1 from b in g2 select ...` (`Select`, `SelectMany`, `Where`). |
| Tamaño y recursión | `Gen.Sized(s => ...)`, `gen.Resize(n)`, `gen.ScaleSize(f)` | Obligatorio en tipos recursivos: caso base en `s == 0` y paso `s / 2`. |
| Nulos y alternativas | `gen.OrNull()`, `gen.Or(otroGen)`, `Gen.Piles(n, sum)` | `OrNull()` inyecta `null` en tipos referencia; `Piles` particiona una suma en `n` sumandos. |
| Depuración | `gen.Sample(size, count)` | Solo para diagnóstico local; no usar dentro de propiedades. |

> Nota: `Gen.delay` (3.5.0) y `Gen.pick` / `Gen.tryPick` (3.3.3) existen en el módulo F# `FsCheck.FSharp.GenModule` si se requieren desde F# o interoperabilidad directa.

## 3. Generadores integrados y novedades de 3.6.0 (`net8.0`+)

- **Novedades 3.6.0 (`net8.0`/`net10.0`)**: `DateOnly`, `TimeOnly`, `Half`, `Int128`, `UInt128`, `Rune`, `Index`, `Range`, `Memory<T>`, `ReadOnlyMemory<T>`, `ReadOnlySequence<T>`, `ValueTask`, `ValueTask<T>`, y **`NullableRef<T>`**.
- **Novedades 3.2.0–3.3.4**: soporte nativo por reflexión para C# `record` y `record struct` (corregido en 3.3.4).
- **Nulos en v3**: los generadores por defecto de tipos referencia (`string`, `record`, clases) **no producen `null`**. Usar `NullableRef<T>` (genera `null` 1/8 de las veces) cuando se prueban entradas anulables.
- **Rangos por tamaño**: los tipos numéricos (`int`, `long`, `decimal`) escalan con `size` (`StartSize=1`..`EndSize=100`). Para cubrir el rango completo del tipo usar `DoNotSize<T>` o `IntWithMinMax`.

## 4. Wrappers útiles integrados (`namespace FsCheck`)

| Wrapper | Garantía | Acceso al valor |
|---|---|---|
| `PositiveInt` | `> 0` | `.Get` / `.Item` |
| `NonNegativeInt` | `>= 0` | `.Get` |
| `NegativeInt` | `< 0` | `.Get` |
| `NonZeroInt` | `!= 0` | `.Get` |
| `IntWithMinMax` | Incluye `int.MinValue`/`int.MaxValue` | `.Get` |
| `NonEmptyString` | No `null`, no `""`, sin `\0` | `.Get` |
| `StringNoNullChar` | Sin carácter `\0` | `.Get` |
| `NonEmptyArray<T>` / `NonEmptySet<T>` | Al menos 1 elemento | `.Get` |
| `FixedLengthArray<T>` | Longitud fija sin encoger tamaño | `.Get` |
| `NullableRef<T>` | Genera `null` con prob. 1/8 (3.6.0) | `.Item` |
| `DoNotShrink<T>` / `DoNotSize<T>` | Desactiva shrink / escala de tamaño | `.Item` |

## 5. Clase de `Arbitrary` personalizados para dominio SICAFIN

FsCheck detecta métodos `public static Arbitrary<T>` por su tipo de retorno (sin atributos especiales). Para conservar *shrinking* en tipos de valor como `Dinero` o `Tasa`, derivar con `Convert`:

```csharp
using FsCheck;
using FsCheck.Fluent;
using SICAFIN.Dominio.Comun;

public sealed class GeneradoresDominioSicafin
{
    public static Arbitrary<Dinero> DineroPositivo() =>
        Gen.Choose(1, 100_000_000)
            .Select(c => Dinero.DeCentavos(c))
            .ToArbitrary();

    // Variante que conserva shrinking automático de PositiveInt:
    public static Arbitrary<Dinero> DineroConShrink() =>
        ArbMap.Default.ArbFor<PositiveInt>()
            .Convert(p => Dinero.DeCentavos(p.Get), d => PositiveInt.NewPositiveInt((int)d.Centavos));

    // Inyección de IArbMap para tipos compuestos/genéricos:
    public static Arbitrary<Tasa> TasaVigente(IArbMap mapa) =>
        Gen.Choose(1, 300_000) // 0.0001 % a 30 % en millonésimas
            .Select(m => Tasa.DeMillonesimas(m))
            .ToArbitrary();
}
```
