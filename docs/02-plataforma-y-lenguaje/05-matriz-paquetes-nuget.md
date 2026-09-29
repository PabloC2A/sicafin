# 02.5 — Matriz de Paquetes NuGet y Convenciones por Capa

Este documento establece la lista oficial de paquetes NuGet, versiones fijadas y convenciones de uso técnico para todas las capas del proyecto **SICAFIN**.

---

## 1. Matriz de Versiones y Dependencias por Proyecto

| Proyecto | Paquete NuGet | Versión | Propósito Arquitectónico |
| :--- | :--- | :--- | :--- |
| **`SICAFIN.Domain`** | *(Ninguno)* | — | **0 dependencias externas** (pureza absoluta del dominio). |
| **`SICAFIN.Application`** | `FluentValidation` | `12.1.1` | Validación declarativa de comandos en pipeline. |
| | `FluentValidation.DependencyInjectionExtensions` | `12.1.1` | Registro de validadores en el contenedor IoC. |
| | `MediatR` | `14.2.0` | Despacho desacoplado CQRS y pipeline behaviors. |
| | `Microsoft.Extensions.Logging.Abstractions` | `10.0.12` | Abstracción de logging tipado sin acoplamiento a Serilog. |
| **`SICAFIN.Infrastructure`** | `Microsoft.EntityFrameworkCore.Sqlite.Core` | `10.0.12` | Proveedor EF Core para SQLite. |
| | `Microsoft.EntityFrameworkCore.Design` | `10.0.12` | Soporte para migraciones de diseño en tiempo de desarrollo. |
| | `SQLitePCLRaw.bundle_e_sqlcipher` | `2.1.11` | Cifrado transparente AES-256 en reposo con SQLCipher. |
| | `QuestPDF` | `2026.8.0` | Generación fluida de reportes y comprobantes en PDF. |
| | `ClosedXML` | `0.105.1` | Exportación tabular de balances y padrón a Excel (.xlsx). |
| | `MediatR` | `14.2.0` | Despacho de notificaciones y eventos de dominio en UoW. |
| **`SICAFIN.Desktop`** | `Avalonia` | `12.0.4` | Framework multiplataforma de interfaz gráfica XAML. |
| | `Avalonia.Desktop` | `12.0.4` | Integración de backend para ventanas de escritorio. |
| | `Avalonia.Themes.Fluent` | `12.0.4` | Tema visual Fluent para controles UI. |
| | `Avalonia.Fonts.Inter` | `12.0.4` | Tipografía institucional Inter embebida. |
| | `Avalonia.Controls.DataGrid` | `12.0.0` | Tablas y grillas de datos financieras. |
| | `CommunityToolkit.Mvvm` | `8.4.1` | MVVM con Source Generators (`[ObservableProperty]`, `[RelayCommand]`). |
| | `Material.Icons.Avalonia` | `3.0.2` | Catálogo de iconografía vectorial para acciones y menú. |
| | `Microsoft.Extensions.DependencyInjection` | `10.0.12` | Contenedor de inversión de control (Composition Root). |
| | `Microsoft.Extensions.Configuration` | `10.0.12` | Carga jerárquica de configuración (Fase 2). |
| | `Microsoft.Extensions.Configuration.Json` | `10.0.12` | Proveedor JSON (`appsettings*.json`, Fase 2). |
| | `Microsoft.Extensions.Configuration.EnvironmentVariables` | `10.0.12` | Proveedor de variables de entorno `SICAFIN_*` (Fase 2). |
| | `Microsoft.Extensions.Configuration.CommandLine` | `10.0.12` | Proveedor CLI de máxima precedencia (Fase 2). |
| | `Serilog` | `4.4.0` | Framework de logging estructurado (Fase 3). |
| | `Serilog.Sinks.File` | `7.0.0` | Sink de archivo rotativo diagnóstico con retención (Fase 3). |
| | `Serilog.Sinks.Console` | `6.1.1` | Sink de consola formateada para diagnósticos (Fase 3). |
| | `Serilog.Extensions.Logging` | `10.0.0` | Adaptador puente Microsoft.Extensions.Logging hacia Serilog (Fase 4). |
| **`SICAFIN.Tests`** | `xUnit` | `2.9.3` | Framework de ejecución de pruebas automáticas (aserciones nativas `Assert`). |
| | `NSubstitute` | `6.2.0` | Mocks y dobles de prueba tipados para interfaces. |
| | `Microsoft.EntityFrameworkCore.InMemory` | `10.0.12` | Base de datos relacional en memoria para tests de integración livianos. |
| | `NetArchTest.Rules` | `1.3.2` | Pruebas automáticas de arquitectura (*Fitness Functions* F8: T-ARCH-1..4, fronteras de capas). |
| | `Avalonia.Headless` | `12.0.4` | Setup headless de Avalonia para tests de navegación/ventana (T3 RootNavigator). *No* usar `Avalonia.Headless.XUnit` (trae xUnit v3 e incompatibilidad con v2.9.3). |

---

## 2. Convenciones Específicas por Tecnología

### 2.1 Entity Framework Core 10 (`10.0.12`)
1. **Cifrado en Reposo**: Inicialización obligatoria de `SQLitePCL.Batteries_V2.Init()` y cadena con contraseña segura (`Password="clave_sqlcipher"`).
2. **Configuraciones Modulares (`IEntityTypeConfiguration<T>`)**:
   Prohibido agrupar mapeos en un `OnModelCreating` monolítico. Cada entidad tiene su clase `internal sealed` en `Persistence/Configurations/` registrada con:
   ```csharp
   modelBuilder.ApplyConfigurationsFromAssembly(typeof(SicafinDbContext).Assembly);
   ```
3. **Consultas de Solo Lectura con `.AsNoTracking()`**:
   Toda consulta para listados, combos o DTOs debe incluir `.AsNoTracking()` para no sobrecargar el `ChangeTracker`.
4. **Mitigación de Producto Cartesiano con `.AsSplitQuery()`**:
   En entidades con múltiples colecciones dependientes (`Credito` con cuotas, garantes y transacciones), invocar `.AsSplitQuery()`.
5. **Operaciones en Lote (`ExecuteUpdateAsync` / `ExecuteDeleteAsync`)**:
   Para actualizaciones masivas de estado (ej. cambio masivo de mora), usar operaciones directas en lote sin materializar entidades en memoria.
6. **Interceptors de EF Core**:
   - `IntegridadContableInterceptor`: Verifica que ningún asiento contable publicado se guarde desbalanceado (`TotalDebe == TotalHaber`).
   - `InmutabilidadFinancieraInterceptor`: Bloquea modificaciones (`EntityState.Modified`) o borrados (`EntityState.Deleted`) sobre transacciones financieras confirmadas.

### 2.2 MediatR (`14.2.0`) y Pipeline CQRS
1. **Registro Automático Basado en Ensamblado y Orden de Behaviors**:
   ```csharp
   services.AddMediatR(cfg => {
       cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
       // Orden: Auditoría regulatoria → Autorización RBAC → Validación de entrada
       cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
       cfg.AddOpenBehavior(typeof(AutorizacionBehavior<,>));
       cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
   });
   ```
2. **Contratos CQRS Tipados con `sealed record`**:
   - Comandos: implementan `IComando<TResultado>` (hereda de `IRequest<Resultado<TResultado>>`).
   - Consultas: implementan `IConsulta<TResultado>` (hereda de `IRequest<Resultado<TResultado>>`).
3. **Pipeline Behaviors Transversales**:
   - `AuditLoggingBehavior`: Registra en `AuditoriaComando` el actor, fecha operativa, comando y resultado (incluso denegaciones).
   - `AutorizacionBehavior`: Verifica sesión activa, permiso `[RequierePermiso]` y correspondencia de actor anti-suplantación.
   - `ValidationBehavior`: Valida con FluentValidation antes del handler. Si falla, retorna `Resultado<T>.Fallido(...)` de inmediato.

### 2.3 FluentValidation (`12.1.1`)
1. Un validador declarativo por cada comando (`AbstractValidator<TComando>`).
2. Validación estricta de formatos, obligatoriedad (`NotEmpty`), rangos numéricos y longitudes de texto.
3. Código preparado para FluentValidation 12: uso exclusivo de `ClassLevelCascadeMode` / `RuleLevelCascadeMode`, inyección estándar en constructor e inmutabilidad.

### 2.4 QuestPDF (`2026.8.0`) y ClosedXML (`0.105.1`)
- **QuestPDF**: Licencia comunitaria configurada una única vez en el constructor estático del servicio:
  ```csharp
  static ServicioReportes() => QuestPDF.Settings.License = LicenseType.Community;
  ```
- **ClosedXML**: Manejo determinista con `using var libro = new XLWorkbook();`, asignación fuerte de celdas (`.SetValue(valor)`), ajuste automático de columnas (`AdjustToContents()`) y exportación a `MemoryStream`.

### 2.5 Avalonia UI 12 y CommunityToolkit.Mvvm
- Compiled Bindings obligatorios (`x:DataType="vm:MiViewModel"`), FluentTheme y tipografía `Inter`.
- Cero lógica de negocio en code-behind (`.axaml.cs`).
