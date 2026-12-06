---
name: sicafin-xunit
description: "Trigger: xUnit v3, xunit.v3, [Fact], [Theory], TheoryData, IAsyncLifetime, TestContext, FakeTimeProvider, TimeProvider, Assert.Multiple, Assert.Equivalent, Microsoft Testing Platform. Enseña cuándo, dónde y cómo usar xUnit v3 (4.0.3) y FakeTimeProvider (10.11.1) en C# 14."
license: Apache-2.0
metadata:
  author: "PabloC2A"
  version: "1.0"
---

## Activation Contract

Diseña, escribe y revisa pruebas unitarias y de integración en C# 14 / .NET 10 con **`xunit.v3` 4.0.3** (sobre Microsoft Testing Platform) y **`Microsoft.Extensions.TimeProvider.Testing` 10.11.1** (`FakeTimeProvider`). Fuentes: XML docs compilados de `xunit.v3.assert 4.0.3`, `xunit.v3.core 4.0.3` y `Microsoft.Extensions.TimeProvider.Testing 10.11.1`.

## Hard Rules

- **Usar API de xUnit v3 (4.0.3), no v2**: `IAsyncLifetime` hereda de `IAsyncDisposable` (implementar `ValueTask InitializeAsync()` y `ValueTask DisposeAsync()`, nunca `Task DisposeAsync()` de v2). `ITestOutputHelper` vive en `Xunit` (no `Xunit.Abstractions`).
- **Propagar siempre el token de cancelación del runner**: pasar `TestContext.Current.CancellationToken` a toda operación asíncrona (`await`, I/O, HTTP, BD) para que `Timeout` y cancelaciones corten la prueba limpiamente.
- **Usar sintaxis de Microsoft Testing Platform (MTP)** al filtrar en CLI: `dotnet test --project <proj> -- --filter-trait ...`, `--filter-class ...`, `--filter-method ...` (nunca `dotnet test --filter` de VSTest).
- **Determinismo temporal con `FakeTimeProvider`**: jamás usar `Task.Delay`, `Thread.Sleep` ni `DateTime.UtcNow` en código testeable; inyectar `TimeProvider` y avanzar el reloj con `fake.Advance(TimeSpan)` o `fake.SetUtcNow(...)`.
- **Elegir la aserción más específica**: `Assert.Equal`, `Assert.Equivalent` (comparación estructural), `Assert.EquivalentWithExclusions`, `Assert.Multiple` / `Assert.MultipleAsync` (agrupa fallos sin detenerse en el primero), `Assert.AllAsync`, `Assert.CollectionAsync`, `Assert.ThrowsAsync<T>`. Nunca usar `Assert.True(a == b)` cuando existe `Assert.Equal(a, b)`.
- **Evitar estado compartido mutable entre pruebas**: xUnit crea una instancia nueva de la clase por cada test. Usar `IClassFixture<T>` / `ICollectionFixture<T>` solo para recursos costosos de solo lectura o con aislamiento explícito por prueba; desactivar paralelismo únicamente donde haya recurso exclusivo (`DisableParallelization = true`).
- **Cuándo usar `[Fact]` vs `[Theory]` vs `[Property]`**: `[Fact]` para un escenario puntual o regresión exacta; `[Theory]` + `[InlineData]` / `TheoryData<...>` para tablas de casos conocidos; delegar a FsCheck (`[Property]`) cuando exista una ley universal sobre un espacio combinatorio.

## Decision Gates

| Necesidad | Leer |
|---|---|
| Catálogo completo de `Assert.*`, `FactAttribute`, `TheoryData`, `TestContext.Current`, `IAsyncLifetime`, `FakeTimeProvider` y patrones C# 14 | `references/api-y-patrones.md` |
| Pruebas basadas en propiedades (`[Property]`, `Gen`, `Arb`) | `.agents/skills/sicafin-fscheck/SKILL.md` |

## Execution Steps

1. Elegir el nivel adecuado: `[Fact]` (escenario único), `[Theory]` + `TheoryData<...>` (matriz tipada) o `IClassFixture<T>` (recurso compartido).
2. Inyectar `FakeTimeProvider` si hay lógica dependiente de fechas, vencimientos, sesiones o timers.
3. Propagar `TestContext.Current.CancellationToken` y usar aserciones específicas (`Assert.Multiple`, `Assert.Equivalent`, `Assert.ThrowsAsync<T>`).
4. Ejecutar con sintaxis MTP (`dotnet test --project ... -- --filter-class ...`) y confirmar determinismo.

## Output Contract

Pruebas deterministas en C# 14 con `xunit.v3 4.0.3` (sin APIs v2 ni `Thread.Sleep`), `CancellationToken` propagado y evidencia de ejecución real en verde.

## References

- `references/api-y-patrones.md`
- `.agents/skills/sicafin-fscheck/SKILL.md`
