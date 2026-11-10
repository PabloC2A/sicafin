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

## 5. Journeys de integración y de interfaz

`E2EJourneys*Tests` comprueba los recorridos de negocio con el bootstrap,
login, permisos, pipeline MediatR y SQLite cifrado reales. Los comandos se
ejecutan directamente; esta suite no garantiza que los controles de una
pantalla estén conectados correctamente.

`E2EUiJourneysTests` complementa esa cobertura con las vistas XAML reales
en Avalonia headless, `RootNavigator`, `MainShellView` y `ViewLocator`.
Comprueba los bindings de entrada, las acciones de botones y menús, y la
navegación de login/logout y registro/aprobación de socio/solicitud de crédito.
La entrega y el cobro de crédito siguen cubiertos por los journeys de integración.
Headless no verifica el renderizado nativo de Windows ni la apariencia visual.

Reglas para estos recorridos:

- Usar una base independiente y una fecha operativa fija por caso.
- Registrar el bootstrap con `E2EJourneyTest.Own`: xUnit cierra el contenedor,
  logger y configuración, libera el pool de esa conexión y borra el directorio
  temporal incluso cuando una aserción falla.
- Esperar `CargaActual` para las cargas iniciales; las esperas de estados de
  interfaz deben tener un tiempo límite.
- Probar el efecto anunciado por el nombre: intentar usar un producto inactivo,
  operar tras un cierre o recalificar durante una pausa de mora.
- Para rechazos, usar `Rejected`: verificar el motivo y comparar los datos
  persistidos antes/después. La auditoría del intento puede cambiar; las
  excepciones adicionales, como la bitácora de un proceso fallido, deben ser
  explícitas y comprobarse por separado.
- Comprobar importes esperados, estados y efectos en caja/contabilidad.
- Leer el contenido de PDF y Excel exportados. Abrir el respaldo como una base
  independiente, ejecutar `integrity_check` y comparar sus datos con el origen,
  incluida la auditoría.

Ejecución de todos los journeys:

```powershell
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --filter "FullyQualifiedName~E2E"
```

Para validar un cambio que afecta al entorno headless o a utilidades compartidas,
ejecutar también la suite completa.

## 6. Regla de Oro del Desarrollador

> [!IMPORTANT]
> **REGLA DE COMPILACIÓN Y PRUEBAS**:
> Queda terminantemente prohibido realizar un commit o integrar cambios al repositorio si:
> 1. Existen advertencias de compilación (`<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`).
> 2. Falla cualquiera de las pruebas de la suite (`dotnet test`).

## 7. OperaciÃ³n de la suite de pruebas

- La suite corre en paralelo (`xunit.runner.json`: `parallelizeTestCollections`, 12 hilos). Ninguna prueba puede depender
  del estado que deja otra.
- Las pruebas que leen o modifican variables de entorno `SICAFIN_*` van en la colecciÃ³n `BootstrapLifecycle`
  (`DisableParallelization`), que corre aislada del resto. Una prueba nueva que toque el entorno debe ir en esa colecciÃ³n.
- Toda carpeta o archivo temporal de prueba se crea con `CarpetasPrueba` (`SICAFIN.Tests/Soporte`). Cuelga de
  `%TEMP%sicafin-pruebas<corrida>`, que se borra al terminar el proceso. Para revisar los logs de un fallo,
  `SICAFIN_CONSERVAR_PRUEBAS=1` conserva esa carpeta.
- El nivel de log de las pruebas es `Information` (lo fija `ConfiguracionPruebas`). Una prueba que mida el nivel que trae
  un appsettings debe quitar esa variable mientras corre y restaurarla al terminar.
- Referencia: la suite completa (2088 casos) pasa en unos 3 minutos con 12 hilos.
