# 00 — Convención de Código, Versiones de Paquetes y Buenas Prácticas SICAFIN

Este documento establece las reglas oficiales de arquitectura, convenciones de código moderno en C# 14, matriz de dependencias NuGet y buenas prácticas para todas las capas del proyecto **SICAFIN**.

---

## 0. Plataforma, Runtime y Versión de C#

- **Target Framework**: `.NET 10.0` (`net10.0`).
- **.NET SDK**: `10.0.400` fijado en `global.json` con `rollForward: latestPatch`.
- **Versión del Lenguaje C#**: **C# 14** (`<LangVersion>latest</LangVersion>` en todos los `.csproj`).

### Convenciones Obligatorias de C# 14 y C# Moderno
1. **Primary Constructors en Clases y Servicios**:
   Evitar constructores ceremoniales con asignación manual de campos privados. Usar constructores primarios directamente en la declaración de clase:
   ```csharp
   // Correcto en C# 14 / .NET 10:
   internal sealed class ClienteRepositorio(SicafinDbContext context) : IClienteRepositorio
   {
       public async Task<Cliente?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default) =>
           await context.Clientes.FirstOrDefaultAsync(c => c.Id == id, ct);
   }
   ```
2. **Collection Expressions (`[...]`) y Operador Spread (`[..]`)**:
   Reemplazar `new List<T>()`, `new T[] { ... }` o llamadas encadenadas a `.ToList()` / `.ToArray()` por la sintaxis unificada de colecciones:
   ```csharp
   string[] fondos = ["Aportes de socios", "Financiamiento externo"];
   List<int> numeros = [1, 2, 3];
   IReadOnlyList<CargoDto> vacio = [];
   var todos = [.. activos, .. inactivos];
   ```
3. **File-Scoped Namespaces**:
   Todos los archivos de código C# deben usar namespaces con ámbito de archivo para eliminar indentación innecesaria:
   ```csharp
   namespace SICAFIN.Infrastructure.Persistence.Clientes;
   ```
4. **Nullable Reference Types Estricto (`<Nullable>enable</Nullable>`)**:
   - Todo tipo por referencia es no-anulable por defecto.
   - Declarar explícitamente `string?` cuando el valor pueda ser nulo.
   - Prohibido el operador de supresión `!` salvo en propiedades inicializadas por EF Core (`public string Codigo { get; private set; } = null!;`).
   - Usar pattern matching para comprobar nulabilidad: `if (entidad is null)` o `if (objeto is { } val)`.
5. **Pattern Matching y Expresiones `switch`**:
   Preferir expresiones de coincidencia de patrones sobre árboles de `if / else if`:
   ```csharp
   var tasa = plazo switch
   {
       <= 30 => 0.05m,
       <= 90 => 0.07m,
       _ => 0.09m
   };
   ```
6. **Native GUID v7 (`Guid.CreateVersion7()`)**:
   Toda clave primaria autogenerada en el dominio debe crearse con `Guid.CreateVersion7()`. Esto asegura orden temporal ascendente y elimina la fragmentación de índices B-Tree en SQLite relacional.
7. **APIs Criptográficas Modernas**:
   Uso de métodos estáticos optimizados de la BCL: `Rfc2898DeriveBytes.Pbkdf2` con SHA-256 (100,000 iteraciones, salt 16 bytes) y `CryptographicOperations.FixedTimeEquals` para prevenir ataques de canal lateral (timing attacks).
8. **Inmutabilidad con `sealed record`**:
   Los DTOs, comandos, consultas y eventos de dominio deben declararse como `sealed record`:
   ```csharp
   public sealed record RegistrarCliente(string NumeroDocumento, string Nombres, string Apellidos) : IComando<Guid>;
   ```

---

## 0.1 Matriz de Paquetes NuGet y Convenciones por Capa

A continuación se detalla cada componente y librería estándar de la solución con sus convenciones de diseño:

### 1. Microsoft Entity Framework Core 10 (`10.0.12`)
*Instalado en: `SICAFIN.Infrastructure`, `SICAFIN.Tests`*
- **Paquetes**:
  - `Microsoft.EntityFrameworkCore.Sqlite.Core` (`10.0.12`)
  - `Microsoft.EntityFrameworkCore.Design` (`10.0.12`)
  - `Microsoft.EntityFrameworkCore.InMemory` (`10.0.12`)
  - `SQLitePCLRaw.bundle_e_sqlcipher` (`2.1.11`) (proveedor nativo de cifrado SQLCipher AES-256 en reposo)
- **Convenciones Modernas**:
  1. **Cifrado en Reposo**: Inicialización obligatoria de `SQLitePCL.Batteries_V2.Init()` y conexión con `Password="clave_segura"`.
  2. **Configuraciones Modulares (`IEntityTypeConfiguration<T>`)**:
     Prohibido agrupar mapeos en un `OnModelCreating` monolítico. Cada entidad tiene su clase de configuración `internal sealed` en `Persistence/Configurations/` registrada con:
     ```csharp
     modelBuilder.ApplyConfigurationsFromAssembly(typeof(SicafinDbContext).Assembly);
     ```
  3. **Consultas de Lectura con `.AsNoTracking()`**:
     Toda consulta para listados, combos o DTOs debe incluir `.AsNoTracking()` para no saturar el `ChangeTracker`.
  4. **Mitigación de Producto Cartesiano con `.AsSplitQuery()`**:
     En entidades con múltiples colecciones dependientes (`Credito` con cuotas, garantes y transacciones), invocar `.AsSplitQuery()`.
  5. **Operaciones en Lote (`ExecuteUpdateAsync` / `ExecuteDeleteAsync`)**:
     Para actualizaciones masivas de estado, usar operaciones directas en lote.
  6. **Interceptors de EF Core**:
     - `IntegridadContableInterceptor`: Verifica que ningún asiento contable publicado se guarde desbalanceado (`TotalDebe == TotalHaber`).
     - `InmutabilidadFinancieraInterceptor`: Bloquea modificaciones (`EntityState.Modified`) o borrados (`EntityState.Deleted`) sobre asientos publicados y transacciones financieras confirmadas.
  7. **Aislamiento de Migraciones CLI**:
     Implementación de `IDesignTimeDbContextFactory<SicafinDbContext>` para desacoplar herramientas de línea de comando (`dotnet ef migrations`) de la UI.

---

### 2. MediatR (`14.x`) y Pipeline Behaviors
*Instalado en: `SICAFIN.Application`, `SICAFIN.Infrastructure`*
- **Convenciones**:
  1. **Registro Automático Basado en Ensamblado**:
     ```csharp
     services.AddMediatR(cfg => {
         cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
         cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
         cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
     });
     ```
  2. **Contratos CQRS Tipados con `sealed record`**:
     - Comandos: implementan `IComando<TResultado>` (hereda de `IRequest<Resultado<TResultado>>`).
     - Consultas: implementan `IConsulta<TResultado>` (hereda de `IRequest<Resultado<TResultado>>`).
  3. **Pipeline Behaviors (Servicios Transversales)**:
     - `ValidationBehavior<TRequest, TResponse>`: Ejecuta los validadores de `FluentValidation` antes de llegar al handler. Si falla la validación, retorna `Resultado<T>.Fallido(...)` sin tocar la base de datos.
     - `AuditLoggingBehavior<TRequest, TResponse>`: Intercepta comandos que mutan el sistema, registrando en `AuditoriaComando` (equivalente a `m_portfolio_command_source` de Fineract) el usuario, fecha operativa, comando y resultado.
  4. **Manejadores Delgados e Inmutables**:
     Clases `internal sealed` con constructor primario, enfocadas exclusivamente en orquestar el caso de uso.
  5. **Despacho de Eventos de Dominio**:
     Publicados por el `UnitOfWork` tras confirmar la transacción mediante `NotificacionDominio<IDominioEvento>`.

---

### 3. FluentValidation (`11.11.x`)
*Instalado en: `SICAFIN.Application`*
- **Convenciones**:
  1. Un validador declarativo por cada comando (`AbstractValidator<TComando>`).
  2. Validación estricta de formatos, obligatoriedad (`NotEmpty`), rangos numéricos y longitudes de texto.
  3. Desacopla a los handlers de validaciones primitivas (`if (string.IsNullOrWhiteSpace(...))`), garantizando que el handler reciba datos sintácticamente válidos.

---

### 4. Riok.Mapperly (`4.1.x`)
*Instalado en: `SICAFIN.Application`*
- **Convenciones**:
  1. Mapeo de Entidad a DTO mediante Source Generators (`[Mapper]`), ejecutado en tiempo de compilación.
  2. Cero overhead de reflexión en runtime y comprobación estricta de tipos.
  3. Clases de mapeo declaradas como `internal static partial class XxxMapper`.

---

### 5. QuestPDF (`2026.8.0`) y ClosedXML (`0.105.1`)
*Instalado en: `SICAFIN.Infrastructure`*
- **QuestPDF**:
  - Licencia comunitaria configurada una única vez en el constructor estático del servicio:
    ```csharp
    static ServicioReportes() => QuestPDF.Settings.License = LicenseType.Community;
    ```
  - Construcción declarativa con `Document.Create(container => { ... })` y medidas tipadas.
- **ClosedXML**:
  - Manejo determinista con `using var libro = new XLWorkbook();`.
  - Asignación fuerte de celdas (`.SetValue(valor)`), ajuste automático de columnas (`AdjustToContents()`) y exportación directa a `MemoryStream`.

---

### 6. Avalonia UI (`12.1.2`), FluentAvalonia y CommunityToolkit.Mvvm (`8.4.2`)
*Instalado en: `SICAFIN.Desktop`*
- **Avalonia UI 12**: Compiled Bindings obligatorios (`x:DataType="vm:MiViewModel"`), FluentTheme y tipografía `Inter`. Cero lógica de negocio en code-behind (`.axaml.cs`).
- **CommunityToolkit.Mvvm**: Propiedades reactivas con `[ObservableProperty]` y comandos asíncronos con `[RelayCommand]`.

---

### 7. Serilog
*Instalado en: `SICAFIN.Infrastructure`, `SICAFIN.Desktop`*
- Logging estructurado con parámetros con nombre (message templates), niveles semánticos (`Information`, `Warning`, `Error`) y trazabilidad de excepciones sin swallow.

---

### 8. xUnit (`2.9.3`), FluentAssertions, NSubstitute y NetArchTest.Rules
*Instalado en: `SICAFIN.Tests`*
- **Pruebas Teóricas**: `[Theory]` e `[InlineData]` para validar cálculos financieros e invariantes.
- **Mocks**: Sintaxis concisa con NSubstitute.
- **Aislamiento en Memoria**: `SqliteConnection("DataSource=:memory:")` para pruebas de persistencia.
- **Pruebas de Arquitectura (Fitness Functions)**:
  `NetArchTest.Rules` valida automáticamente que:
  - `Domain` no dependa de ninguna capa externa ni de paquetes de persistencia.
  - `Application` solo dependa de `Domain`.
  - Comandos, consultas y eventos sean `sealed record`.
  - Los repositorios de persistencia residan bajo `SICAFIN.Infrastructure.Persistence`.

---

## 1. Principios Universales de Diseño

### KISS (Keep It Simple, Stupid)
- Evitar sobre-ingeniería: no introducir especificaciones abstractas innecesarias ni metaprogramación opaca cuando LINQ o un método puro resuelven el caso.
- Métodos concisos, nombres explícitos y lógica lineal sin anidamiento profundo.

### DRY (Don't Repeat Yourself)
- **En Repositorios**: Persistencia base en `RepositorioBase<T>` para operaciones comunes (`ObtenerPorIdAsync`, `AgregarAsync`, `Actualizar`).
- **En Consultas Relacionales**: Centralizar `.Include(...)` necesarios del agregado para no duplicar joins.
- **En Secuencias**: Servicio centralizado `ISecuenciaNumeroCliente` y numeradores atómicos para evitar generación artesanal de correlativos.

### SOLID
- **S — Responsabilidad Única**: Cada clase tiene una sola razón para cambiar. Prohibidos los repositorios que mezclan entidades o archivos monolíticos.
- **O — Abierto / Cerrado**: Servicios de exportación y reportes basados en interfaces que permiten nuevos formatos sin modificar lógica existente.
- **L — Sustitución de Liskov**: Implementaciones de repositorios sustituibles sin efectos colaterales.
- **I — Segregación de Interfaces**: Contratos de repositorio atómicos y específicos para cada agregado.
- **D — Inversión de Dependencias**: El Dominio define interfaces de repositorio (`IClienteRepositorio`, `ICreditoRepositorio`); la Infraestructura las implementa.

### Composition over Inheritance
- Modelado de conceptos dependientes mediante Value Objects y entidades hijas en EF Core (`OwnsOne`, `OwnsMany`) para `Direccion`, `Cuotas`, `HistorialEstados`, `Garantes`.

---

## 2. Patrones de Diseño Oficiales

### Creacionales
- **Factory Method**: Métodos estáticos `Crear(...)` en entidades de dominio para validar invariantes antes de la instanciación.
- **IDesignTimeDbContextFactory**: Fábrica desacoplada para migraciones EF Core CLI.
- **Builder**: Construcción fluida de reportes en QuestPDF y configuración con `EntityTypeBuilder<T>`.

### Estructurales
- **Adapter**: Repositorios que adaptan EF Core a los contratos del Dominio.
- **Facade**: `UnitOfWork` coordinando persistencia y eventos de dominio.

### Comportamiento
- **Mediator & Pipeline**: MediatR coordinando comandos, validaciones transversales, auditoría y consultas.
- **CQRS (Segregación Estricta de Lectura y Escritura)**:
  - **Write Model (Comandos)**: Cargan el agregado completo desde repositorios de dominio para ejecutar operaciones de negocio y proteger invariantes.
  - **Read Model (Consultas de UI)**: Ejecutan consultas directas proyectadas a DTOs con `.AsNoTracking()` y `.Select(...)`, sin cargar entidades enteras al `ChangeTracker`.
- **Repository**: Abstracción para el almacenamiento y recuperación de agregados de dominio.
- **Unit of Work**: Confirmación atómica de transacciones y publicación coordinada de eventos.

---

## 3. Paradigma y Arquitectura

- **Dominio Rico**: Agregados sellados con reglas de negocio e invariantes adentro. Cero entidades anémicas.
- **Bordes Funcionales**: Retorno explícito de `Resultado<T>` tipado; tipos anulables estrictos sin sorpresas de `NullReferenceException`.
- **Cálculos Puros**: `CalculadoraCredito` y `CalculadoraInteres` sin estado, sin base de datos y 100% testeables en memoria.

---

## 4. Encapsulación y Métodos de Dominio

```csharp
public sealed class Cargo : EntidadBase
{
    public string Nombre { get; private set; } = null!; // get público, set privado.
    private Cargo() { }                                  // constructor privado para EF Core.
    public static Cargo Crear(...) { ... }               // factory que valida y construye.
    public void Desactivar() { ... }                     // métodos verbo de negocio.
}
```

Reglas:
- `get` público con `set` privado (`protected` en `EntidadBase`). **Prohibido `set` público**.
- Constructor privado sin parámetros para EF Core + factory estática `Crear(...)`.
- La factory valida y lanza `DomainException` si se viola una regla de negocio.
- Transición de estado mediante métodos verbo (`Aprobar`, `Desactivar`, `PagarCuota`, `ReversarPago`).
- **Sin borrado físico**: Toda baja es lógica (`Desactivar`, `Anular`, `Reversar`) por exigencia regulatoria financiera.
- Colecciones expuestas como `IReadOnlyList<T>`, modificables únicamente a través de métodos del agregado raíz.

---

## 5. Precisión Financiera y Tipos de Valor

- **Dinero**: Tipo `decimal` exacto en USD, 2 decimales y redondeo explícito (`MidpointRounding.AwayFromZero`).
- **Enums**: Valores explícitos alineados al dominio del negocio (ej. `EstadoIdentificador : Activo = 200`), nunca cadenas mágicas ni enteros implícitos.
- **Fechas**: Fechas operativas del negocio con `DateOnly`; marcas de auditoría técnica con `DateTime.UtcNow`.
- **Cadenas**: `Trim()` al recibir, `ToUpperInvariant()` en códigos y claves de catálogo.

---

## 6. Manejo Explícito de Resultados (`Resultado<T>`)

- Todo handler de comando o consulta retorna un `Resultado<T>` tipado:
  ```csharp
  public async Task<Resultado<Guid>> Handle(CrearCargo comando, CancellationToken ct)
  ```
- Códigos de error estructurados con `DomainError`: `NotFound`, `Invalid`, `Conflict`, `BusinessRule`.
- Prohibido el uso de excepciones como mecanismo de control de flujo para errores de validación o negocio esperados.

---

## 7. Validación de Entrada (Pipeline FluentValidation)

1. Cada comando cuenta con su validador declarativo `AbstractValidator<TComando>`.
2. El `ValidationBehavior` de MediatR valida el comando antes de ejecutar el handler.
3. El handler recibe datos pre-validados sintácticamente y se enfoca en verificar existencia (`NotFound`/`Conflict`) y orquestar el agregado.
4. El agregado valida sus invariantes internos y de negocio al invocar sus métodos.

---

## 8. Mapeo Entidad ↔ DTO (Riok.Mapperly)

- Uso de generadores de código de compilación `Riok.Mapperly` mediante clases `internal static partial class XxxMapper`.
- Mapeos fuertemente tipados, seguros ante renombrados y sin asignaciones manuales repetitivas.
- DTOs definidos como `sealed record` inmutables.

---

## 9. CQRS con MediatR

```text
SICAFIN.Application/<Modulo>/
  Comandos/CrearX.cs        -> sealed record CrearX(...) : IComando<Guid>;
  Consultas/ListarX.cs      -> sealed record ListarX(...) : IConsulta<IReadOnlyList<XDto>>;
  Handlers/CrearXHandler.cs -> internal sealed class ... : IManejadorComando<CrearX, Guid>;
  Dtos/XDtos.cs             -> sealed records de solo lectura.
  XxxMapper.cs              -> [Mapper] partial class de Mapperly.
```

- Comandos que mutan el estado deben incluir `UsuarioId` para auditoría obligatoria (`CreadoPor`).
- Comandos con intención semántica explícita (`PagarCuota`, `AprobarCredito`, no `UpdateCredito`).
- Las consultas jamás modifican la base de datos y leen proyecciones directas.

---

## 10. Organización de Persistencia e Inyección de Dependencias

- Todos los repositorios de infraestructura deben residir bajo `SICAFIN.Infrastructure/Persistence/` organizados por Bounded Context:
  - `Persistence/Clientes/`
  - `Persistence/Contabilidad/` (asientos, cierres, cuentas contables, mapeos)
  - `Persistence/Creditos/`
  - `Persistence/Caja/`
  - `Persistence/Ahorros/`
  - `Persistence/Catalogos/`
  - `Persistence/Configurations/` (configuraciones EF Core)
- Ciclos de Vida:
  - `AddScoped`: Repositorios, `IUnitOfWork`, contextos de base de datos (`SicafinDbContext`).
  - `AddSingleton`: Servicios sin estado (`ICifradorClaves`, `IServicioReportes`, `IFechaOperativa`).

---

## 11. Seguridad, Auditoría e Inmutabilidad

- **Cifrado de Claves**: PBKDF2-SHA256 con 100,000 iteraciones, salt criptográfico de 16 bytes y comparación en tiempo constante (`CryptographicOperations.FixedTimeEquals`).
- **Seguridad en Reposo**: Base de datos SQLite cifrada al 100% con **SQLCipher AES-256**.
- **Auditoría Transaccional**: Registro automático en `AuditoriaComando` a través del `AuditLoggingBehavior` de MediatR.
- **Inmutabilidad Financiera**: Prohibida la edición o borrado de asientos publicados y transacciones financieras; corrección obligatoria vía reversos.

---

## 12. Logging Estructurado con Serilog

- Inyección de `ILogger<T>` en componentes de infraestructura y pipeline.
- Prohibido `Console.WriteLine` en código de producción. Mensajes parametrizados con trazabilidad de variables de contexto.

---

## 13. Estrategia de Pruebas Automáticas

- **Pruebas de Dominio**: `SICAFIN.Tests/Domain` (montos, amortización francesa, estados, mora, cálculo de provisión).
- **Pruebas de Aplicación**: `SICAFIN.Tests/Application` (casos de uso con dependencias sustituidas con NSubstitute).
- **Pruebas de Persistencia**: `SICAFIN.Tests/Persistencia` (SQLite en memoria `:memory:`, validación de esquemas y transacciones).
- **Pruebas de Arquitectura**: `SICAFIN.Tests/Architecture` (fitness functions con `NetArchTest.Rules`).

---

## 14. Lenguaje Ubicuo (DDD) y Convención de Idioma

- Todos los identificadores de dominio, tablas, comandos y métodos se expresan en **español técnico del ámbito cooperativo financiero**: `TurnoCaja`, `PagarCuota`, `AsientoContable`, `SaldoCapital`, `InteresMora`.
- **Alineación Fineract**:
  - En el backend técnico se utiliza `Cliente` (`m_client`), sus identificadores y ecosistema relacional.
  - En la interfaz de usuario y presentación se utiliza el término cooperativo local: **Socio**.

---

## 15. Convenciones de Git y Commits (Conventional Commits)

Todo commit debe seguir estrictamente **Conventional Commits v1.0.0**:
```text
<tipo>(<alcance>): <descripción concisa en imperativo/minúsculas>

[cuerpo opcional con viñetas explicando el qué y el porqué]
```

### Tipos y Alcances
- **Tipos**: `feat`, `fix`, `refactor`, `perf`, `docs`, `test`, `chore`, `build`, `style`.
- **Alcances**: `domain`, `app`, `infra`, `desktop`, `tests` (o combinados con `+`).
- **Regla de oro**: Prohibido hacer commit con fallos en `dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj`.
