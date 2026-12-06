# Integración con `FsCheck.Xunit.v3` y prácticas en SICAFIN

Referencia para **`FsCheck.Xunit.v3` 3.6.0** + **`xunit.v3` 4.0.3** en `tests/SICAFIN.Pruebas`.

## 1. Paquete y namespace correctos

- Paquete: `FsCheck.Xunit.v3` (**no** `FsCheck.Xunit`, que es para xUnit v2).
- Namespace en C#: `using FsCheck.Xunit;` (el paquete v3 expone el mismo namespace).
- Compatibilidad: `FsCheck.Xunit.v3` soporta `xunit.v3` 4.x desde 3.4.0, `Timeout` desde 3.5.0 e `IAsyncLifetime` desde 3.2.0.

## 2. `[Property]` y `[Properties]`

`[Property]` decora métodos individuales; `[Properties]` aplica configuración común a una clase o ensamblado (`[assembly: Properties(...)]`). La configuración del método prevalece sobre la de la clase y esta sobre la del ensamblado.

```csharp
using FsCheck;
using FsCheck.Xunit;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "U-01")]
[Properties(Arbitrary = [typeof(GeneradoresDominioSicafin)], MaxTest = 200, QuietOnSuccess = true)]
public sealed class DineroPropiedadesPruebas
{
    [Property]
    [Trait("Criterio", "U-01/CA-2")]
    public bool SumaEsConmutativa(Dinero a, Dinero b) => a + b == b + a;

    [Property(MaxTest = 500, Timeout = 5000)]
    [Trait("Criterio", "U-01/CA-2")]
    public void Redondeo_EsSimetrico(int milesimos)
    {
        var d = milesimos / 1000m;
        Assert.Equal(-Dinero.DeDolares(d).Centavos, Dinero.DeDolares(-d).Centavos);
    }
}
```

### Parámetros clave de `[Property]` / `[Properties]`
- `MaxTest` (default `100`): cantidad de casos válidos exigidos.
- `MaxRejected` (default `1000`): máximo de descartes por `When`/`Where` antes de fallar con `Arguments exhausted`.
- `StartSize` (default `1`) y `EndSize` (default `100`): rango de crecimiento del parámetro `size`.
- `Arbitrary = [typeof(...)]`: clases con métodos estáticos `Arbitrary<T>`.
- `Replay = "s1,s2"`: fija la semilla exacta para depurar un fallo reportado.
- `QuietOnSuccess = true`: suprime salida en verde (mantiene el detalle completo al fallar).
- `Timeout = ms`: propiedad heredada de xUnit v3 (soportada desde 3.5.0); aplica a la corrida completa de la propiedad.

## 3. Ejecución con Microsoft Testing Platform (xUnit v3 en SICAFIN)

Respetar siempre la sintaxis de `AGENTS.md` (nunca `dotnet test --filter` de VSTest):

```powershell
dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=U-01"
dotnet test --project tests/SICAFIN.Pruebas -- --filter-class "SICAFIN.Pruebas.Dominio.Comun.DineroPruebas"
```

## 4. Trampas frecuentes y cómo evitarlas

1. **`Arguments exhausted` silencioso por filtros estrictos**: si una propiedad usa `.When(a > 0 && b > a && a % 10 == 0)`, fallará por descartes. Reemplazar por `Gen.Choose` + `Select` constructivo.
2. **Desbordamiento aritmético en `Dinero` (`long`)**: con `IntWithMinMax` o `long` sin acotar, `a + b` o `-long.MinValue` lanza `OverflowException`. Si la propiedad prueba aritmética sin desbordamiento, acotar el rango con `Gen.Choose` o `int` (como hace `DineroPruebas`).
3. **Mutar colecciones/entidades generadas**: provoca que el *shrinker* reutilice estado contaminado y reporte falsos positivos o contraejemplos irreproducibles. Usar valores inmutables (`record`, `Dinero`, `Tasa`) o instanciar el objeto mutable dentro del cuerpo de la propiedad.
4. **`string` nunca es `null` en v3**: si el código bajo prueba debe rechazar `null`, no asumir que `[Property] void Prueba(string s)` lo probará; usar `NullableRef<string>` o un `[Fact]` explícito.
5. **Propiedades contra SQLite real**: evitar `MaxTest = 100` con `BaseDePrueba` (crea 100 bases o 100 transacciones pesadas). Usar FsCheck prioritariamente en **Dominio puro** (0 ms/caso) y reservar `MaxTest` reducido (10–20) si toca persistencia.
6. **Olvidar retirar `Replay`**: `Replay = "..."` fija un único recorrido determinista y anula la exploración aleatoria en CI; si un contraejemplo es valioso de forma permanente, promoverlo a `[Fact]`/`[Theory]` de regresión y quitar `Replay`.
