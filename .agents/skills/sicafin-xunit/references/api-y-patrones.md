# API y patrones de xUnit v3 (4.0.3) y `FakeTimeProvider` (10.11.1) en C# 14

Catálogo verificado contra `xunit.v3.assert 4.0.3`, `xunit.v3.core 4.0.3` y `Microsoft.Extensions.TimeProvider.Testing 10.11.1` (0 métodos obsoletos).

## 1. Dónde SÍ y dónde NO usar cada mecanismo

| Mecanismo | Cuándo SÍ usarlo | Cuándo NO usarlo |
|---|---|---|
| `[Fact]` | Regla puntual, caso borde concreto, regresión de un bug. | Cuando copiás el mismo test 5 veces cambiando solo los datos. |
| `[Theory]` + `[InlineData]` | Primitivos constantes (números, strings, enums) en tablas cortas. | Objetos complejos, `DateOnly`, `decimal` o escenarios con setup rico. |
| `[Theory]` + `[MemberData]` con `TheoryData<T1, T2>` | Casos tipados con `DateOnly`, `record`, colecciones o `decimal`. | No usar `IEnumerable<object[]>` sin tipar (pierde verificación en compilación). |
| `IClassFixture<T>` | Contenedor/servidor/migración costosa compartida en una clase. | Estado mutable que una prueba ensucia y rompe a las siguientes. |
| `FakeTimeProvider` | Vencimientos, tokens, *sliding expiration*, *retries*, `PeriodicTimer`, intereses diarios. | Código que no depende del reloj o pruebas E2E de latencia real de red. |

## 2. Propiedades de `[Fact]` / `[Theory]` y `TestContext.Current` (v3 4.0.3)

- `FactAttribute`: `DisplayName`, `Timeout` (ms), `Explicit`, `Skip`, `SkipWhen`, `SkipUnless`, `SkipType`, `SkipExceptions`, `DisableParallelization`.
- `TestContext.Current`: `CancellationToken`, `TestOutputHelper`, `Attachments`, `KeyValueStorage`, `Test`, `TestClass`, `TestMethod`, `TestStatus`, `Warnings`.

```csharp
public sealed class SesionExpiracionPruebas : IAsyncLifetime
{
    private readonly FakeTimeProvider _reloj = new(new DateTimeOffset(2026, 12, 6, 12, 0, 0, TimeSpan.Zero));

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public static TheoryData<TimeSpan, bool> VentanasExpiracion => new()
    {
        { TimeSpan.FromMinutes(29), true },
        { TimeSpan.FromMinutes(30), false },
        { TimeSpan.FromMinutes(45), false },
    };

    [Theory]
    [MemberData(nameof(VentanasExpiracion))]
    public async Task Sesion_RespetaVentanaDeExpiracion(TimeSpan transcurrido, bool debeSeguirActiva)
    {
        var ct = TestContext.Current.CancellationToken;
        var servicio = new GestorSesiones(_reloj);
        var id = await servicio.CrearAsync(ct);

        _reloj.Advance(transcurrido);
        var activa = await servicio.EstaActivaAsync(id, ct);

        Assert.Equal(debeSeguirActiva, activa);
    }
}
```

## 3. Catálogo de `Xunit.Assert` en 4.0.3 (90 métodos verificados)

- **Igualdad y equivalencia**: `Equal`, `NotEqual`, `StrictEqual`, `NotStrictEqual`, `Same`, `NotSame`, `Equivalent(expected, actual, strict)`, `EquivalentWithExclusions`.
- **Nulos y tipos**: `Null`, `NotNull` (estrecha nulabilidad en C# 14), `IsType<T>`, `IsNotType<T>`, `IsAssignableFrom<T>`, `IsNotAssignableFrom<T>`.
- **Colecciones**: `Empty`, `NotEmpty`, `Single`, `Contains`, `DoesNotContain`, `Distinct`, `All` / `AllAsync`, `Collection` / `CollectionAsync`, `Subset`, `Superset`, `ProperSubset`, `ProperSuperset`.
- **Rangos y cadenas**: `InRange`, `NotInRange`, `StartsWith`, `EndsWith`, `Matches`, `DoesNotMatch`.
- **Excepciones y eventos**: `Throws<T>`, `ThrowsAny<T>`, `ThrowsAsync<T>`, `ThrowsAnyAsync<T>`, `Raises<T>`, `RaisesAsync<T>`, `NotRaisedAny`, `NotRaisedAnyAsync`, `PropertyChanged`, `PropertyChangedAsync`.
- **Agrupación**: `Multiple(Action[])`, `MultipleAsync(Func<Task>[])` — ejecuta todas las aserciones y reporta todos los fallos juntos.
- **Límites de diagnóstico**: `OverrideMaxStringLength`, `OverrideMaxEnumerableLength`, `OverrideMaxObjectDepth`, `OverrideMaxObjectMemberCount`.

## 4. API completa de `FakeTimeProvider` (10.11.1)

- Constructor: `new FakeTimeProvider()` o `new FakeTimeProvider(DateTimeOffset startDateTime)`.
- Métodos: `Advance(TimeSpan delta)` (dispara timers vencidos en orden), `SetUtcNow(DateTimeOffset)` (avanza disparando timers), `AdjustTime(DateTimeOffset)` (mueve reloj **sin** disparar timers), `SetLocalTimeZone(TimeZoneInfo)`, `CreateTimer(...)`, `GetUtcNow()`, `GetTimestamp()`.
- Propiedades: `AutoAdvanceAmount` (avanza automáticamente en cada lectura de `GetUtcNow()`), `LocalTimeZone`, `Start`, `TimestampFrequency`.

## 5. Antipatrones a evitar

- **Usar `Task.Delay(100)` para esperar timers**: lento y flaky en CI; inyectar `TimeProvider` y usar `_reloj.Advance(...)`.
- **Ignorar `TestContext.Current.CancellationToken`**: causa pruebas colgadas que no respetan `Timeout`.
- **Mezclar `Xunit.Abstractions` (v2) con `xunit.v3`**: usar `Xunit.ITestOutputHelper` y `ValueTask DisposeAsync()`.
- **Usar `dotnet test --filter` con MTP**: con xUnit v3 / MTP usar `-- --filter-trait`, `-- --filter-class`, `-- --filter-method`.
