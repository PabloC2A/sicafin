# Integración con `FsCheck.Xunit.v3` y pruebas basadas en estado (`Machine`)

Referencia C# para **FsCheck 3.6.0** + **`FsCheck.Xunit.v3` 3.6.0** (`xunit.v3` 4.x).

## 1. Integración con `FsCheck.Xunit.v3`

- Instalar `FsCheck.Xunit.v3` (**no** `FsCheck.Xunit`, que es para xUnit v2).
- Usar `using FsCheck.Xunit;` (mismo namespace).
- Compatibilidad verificada: `xunit.v3` 4.x (desde 3.4.0), `Timeout` en `[Property]` (desde 3.5.0), `IAsyncLifetime` (desde 3.2.0) y propiedades `async Task` / `Task<bool>` / `Task<Property>` (desde 3.1.0).

### `[Property]` y `[Properties]`

`[Properties]` configura una clase o ensamblado (`[assembly: Properties(...)]`); `[Property]` sobreescribe a nivel de método (precedencia: método > clase > ensamblado).

```csharp
using FsCheck;
using FsCheck.Xunit;
using Xunit;

[Properties(Arbitrary = [typeof(GeneradoresPersonalizados)], MaxTest = 200, QuietOnSuccess = true)]
public sealed class PorcentajePropiedades
{
    [Property]
    public bool Complemento_SumaCienPorCiento(Porcentaje p) =>
        p.PuntosBase + (10_000 - p.PuntosBase) == 10_000;

    [Property(MaxTest = 500, Timeout = 5000)]
    public void ReversoDoble_EsIdentidad(int[] xs) =>
        Assert.Equal(xs, xs.Reverse().Reverse());

    [Property]
    public void RechazaNuloCuandoCorresponde(NullableRef<string> entrada)
    {
        if (entrada.Item is null)
        {
            Assert.Throws<ArgumentNullException>(() => Normalizar(entrada.Item!));
        }
        else
        {
            Assert.NotNull(Normalizar(entrada.Item));
        }
    }
}
```

### Parámetros clave de `[Property]` / `[Properties]`
- `MaxTest` (default `100`): casos válidos requeridos para aprobar.
- `MaxRejected` (default `1000`): descartes máximos por `When`/`Where` antes de `Arguments exhausted`.
- `StartSize` (default `1`) y `EndSize` (default `100`): crecimiento del parámetro `size`.
- `Arbitrary = [typeof(...)]`: clases con métodos `public static Arbitrary<T>`.
- `Replay = "s1,s2"`: semilla fija para reproducir un fallo exacto durante depuración (retirar tras promover el contraejemplo a `[Fact]`/`[Theory]`).
- `QuietOnSuccess = true`: evita salida en consola cuando la propiedad pasa; mantiene todo el diagnóstico si falla.
- `Timeout = ms`: propiedad heredada de xUnit v3 que limita la corrida completa de la propiedad.

## 2. Model-Based / Stateful Testing (`FsCheck.Experimental`)

> Aviso oficial: `FsCheck.Experimental` no está sujeto a garantías de semver entre versiones menores, pero es el mecanismo estándar de FsCheck 3.x para probar objetos o servicios con estado mediante secuencias aleatorias de operaciones.

### Cuándo usarlo
Cuando el bug solo aparece tras una **secuencia específica de operaciones** (ej. insertar → eliminar → reinsertar → consultar; depositar → bloquear → intentar retirar → desbloquear). FsCheck genera secuencias aleatorias, detecta divergencias entre el sistema real (`TActual`) y un modelo simple (`TModel`), y **encoge la secuencia** al mínimo número de pasos que reproduce el bug.

### Componentes en `FsCheck.Experimental` (3.6.0)
- `Setup<TActual, TModel>`: crea una instancia fresca del sistema real (`Actual()`) y su modelo inicial (`Model()`).
- `Operation<TActual, TModel>`:
  - `Pre(TModel m)` (opcional): precondición sobre el modelo para decidir si la operación aplica en el estado actual.
  - `Run(TModel m)`: calcula el nuevo estado del modelo (puro, sin mutar el estado anterior).
  - `Check(TActual actual, TModel modeloPosterior)`: ejecuta la operación sobre `actual` y devuelve un `Property` comparando contra `modeloPosterior` (usar `.Label(...)`).
  - `ToString()`: nombre legible de la operación para que el contraejemplo encogido se entienda al instante.
- `Machine<TActual, TModel>`: define `Setup`, `Next(TModel)` (generador de operaciones válidas desde ese estado) y opcionalmente `TearDown` (ej. `new DisposeCall<TActual>()`).
- `StateMachine.ToProperty(machine)`: convierte la máquina en un `Property` ejecutable con `[Property]` o `.QuickCheckThrowOnFailure()`.

```csharp
using FsCheck;
using FsCheck.Experimental;
using FsCheck.Fluent;

public sealed class Contador
{
    public int Valor { get; private set; }
    public Contador(int inicial) => Valor = inicial;
    public void Incrementar() => Valor++;
    public void Decrementar()
    {
        if (Valor <= 0) throw new InvalidOperationException();
        Valor--;
    }
}

public sealed class MaquinaContador : Machine<Contador, int>
{
    public override Arbitrary<Setup<Contador, int>> Setup =>
        Gen.Choose(0, 5)
            .Select<int, Setup<Contador, int>>(n => new SetupContador(n))
            .ToArbitrary();

    public override Gen<Operation<Contador, int>> Next(int modelo) =>
        Gen.Elements<Operation<Contador, int>>(new OpInc(), new OpDec());

    private sealed class SetupContador(int inicial) : Setup<Contador, int>
    {
        public override Contador Actual() => new(inicial);
        public override int Model() => inicial;
    }

    private sealed class OpInc : Operation<Contador, int>
    {
        public override int Run(int m) => m + 1;
        public override Property Check(Contador c, int m)
        {
            c.Incrementar();
            return (c.Valor == m).Label($"Inc: esperado={m}, actual={c.Valor}");
        }
        public override string ToString() => "Inc";
    }

    private sealed class OpDec : Operation<Contador, int>
    {
        public override bool Pre(int m) => m > 0;
        public override int Run(int m) => m - 1;
        public override Property Check(Contador c, int m)
        {
            c.Decrementar();
            return (c.Valor == m).Label($"Dec: esperado={m}, actual={c.Valor}");
        }
        public override string ToString() => "Dec";
    }
}

// Uso desde xUnit v3:
// [Property]
// public Property Contador_SigueElModelo() => new MaquinaContador().ToProperty();
```
