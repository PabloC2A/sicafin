# 03.6 — Estrategia de Pruebas Automáticas y Fitness Functions

Este documento define la estrategia de pruebas unitarias, de integración y pruebas de arquitectura (*Fitness Functions*) en **`SICAFIN.Tests`**.

---

## 1. Pirámide y Tipos de Pruebas

```text
       ┌────────────────────────┐
       │   Fitness Functions    │  NetArchTest.Rules (Reglas de dependencias y sellado)
       ├────────────────────────┤
       │ Pruebas de Integración │  EF Core SQLite en memoria, Pipeline MediatR
       ├────────────────────────┤
       │   Pruebas Unitarias    │  xUnit, Teorías de cálculo financiero puro, NSubstitute
       └────────────────────────┘
```

---

## 2. Pruebas Teóricas para Cálculos Financieros (`[Theory]`)

Los algoritmos de amortización, interés simple, mora y verificación de cédulas/RUC deben cubrir múltiples casos de borde mediante `[Theory]` y `[InlineData]`:

```csharp
[Theory]
[InlineData("1710034065", true)]   // Cédula válida Pichincha
[InlineData("0923456789", false)]  // Dígito verificador inválido
[InlineData("171003406", false)]   // Longitud menor a 10
[InlineData("", false)]            // Cadena vacía
public void ValidarCedula_CasosBorde_EvaluaCorrectamente(string cedula, bool esperado)
{
    var resultado = ValidadorIdentificacion.EsCedulaValida(cedula);
    Assert.Equal(esperado, resultado);
}
```

---

## 3. Aislamiento de Persistencia en Memoria

Para probar repositorios e interceptores sin afectar archivos de base de datos reales:

```csharp
var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

var options = new DbContextOptionsBuilder<SicafinDbContext>()
    .UseSqlite(connection)
    .Options;

using var context = new SicafinDbContext(options);
context.Database.EnsureCreated();
```

---

## 4. Pruebas de Arquitectura (*Fitness Functions* con `NetArchTest.Rules`)

El proyecto `SICAFIN.Tests` incluye pruebas automáticas que validan que la arquitectura no sufra degradación ni acoplamientos prohibidos con el paso del tiempo:

```csharp
[Fact]
public void Dominio_NoDebeDependerDe_OtrasCapas()
{
    var resultado = Types.InAssembly(typeof(Cliente).Assembly)
        .ShouldNot()
        .HaveDependencyOnAny("SICAFIN.Application", "SICAFIN.Infrastructure", "SICAFIN.Desktop")
        .GetResult();

    Assert.True(resultado.IsSuccessful,
        string.Join(Environment.NewLine, resultado.FailingTypeNames ?? []));
}

[Fact]
public void ComandosYConsultas_DebenSer_SealedRecords()
{
    var resultado = Types.InAssembly(typeof(AutenticarUsuario).Assembly)
        .That()
        .ImplementInterface(typeof(MediatR.IRequest<>))
        .And()
        .AreClasses()
        .Should()
        .BeSealed()
        .GetResult();

    Assert.True(resultado.IsSuccessful,
        string.Join(Environment.NewLine, resultado.FailingTypeNames ?? []));
}
```

### 4.1 Fitness Functions de Fase 8 (Application Lifecycle)

`FitnessFunctionsFase8Tests` y `ApplicationLifecycleFase8Tests` (colección
`BootstrapLifecycle`) validan de forma continua el refactor F8:

| ID | Regla |
| :--- | :--- |
| **T-ARCH-1** | Ningún ViewModel ni Shell referencia `App.Servicios`. |
| **T-ARCH-2** | Un único `BuildServiceProvider`/`new ServiceCollection` en `DependencyInjectionConfigurator.cs`. |
| **T-ARCH-3** | Ningún ViewModel usa `GetRequiredService`/`GetService`. |
| **T-ARCH-4** | `IServiceProvider`/`GetRequiredService` solo en el allowlist: `DependencyInjectionConfigurator`, `Bootstrapper`, `BootstrapResult`, `IViewModelFactory`, `RootNavigator`, `App`, `Program`. |
| **T1–T9** | Composition Root único, lifetime seam, scopes, `NavigationStore.Clear`, `MainShell.Dispose`, `IViewModelFactory`, `BootstrapResult` ownership. |

---

## 5. Regla de Oro del Desarrollador

> [!IMPORTANT]
> **REGLA DE COMPILACIÓN Y PRUEBAS**:
> Queda terminantemente prohibido realizar un commit o integrar cambios al repositorio si:
> 1. Existen advertencias de compilación (`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`).
> 2. Falla cualquiera de las pruebas de la suite (`dotnet test`).
