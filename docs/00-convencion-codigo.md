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

### 3. FluentValidation (`11.11.x` / `12.x ready`)
*Instalado en: `SICAFIN.Application`*
- **Convenciones**:
  1. Un validador declarativo por cada comando (`AbstractValidator<TComando>`).
  2. Validación estricta de formatos, obligatoriedad (`NotEmpty`), rangos numéricos y longitudes de texto.
  3. Desacopla a los handlers de validaciones primitivas (`if (string.IsNullOrWhiteSpace(...))`), garantizando que el handler reciba datos sintácticamente válidos.
  4. Código preparado para FluentValidation 12: uso exclusivo de `ClassLevelCascadeMode` / `RuleLevelCascadeMode`, inyección estándar en constructor e inmutabilidad.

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

En SICAFIN, la validación de entrada es un pilar transversal de arquitectura diseñado para garantizar que ninguna petición corrupta, incompleta o mal formateada alcance la capa de negocio o la base de datos. Se fundamenta en **FluentValidation** integrado en el pipeline de ejecución de **MediatR**.

---

### 7.1 Arquitectura de Tres Barreras y Separación de Responsabilidades

SICAFIN implementa una estricta segregación de responsabilidades en tres capas secuenciales:

```text
[ Cliente / UI ]
       │  (Envía Comando)
       ▼
┌────────────────────────────────────────────────────────────────────────┐
│ 1. BARRERA DE ENTRADA: FluentValidation (ValidationBehavior<T, R>)     │
│    - Sintaxis, formatos, nulabilidad, obligatoriedad, longitudes,     │
│      rangos numéricos, precisión monetaria y cuadratura estructural.   │
│    - Falla Rápido (Fail-Fast): Si es inválido, retorna Resultado.Fallido│
│      sin invocar al Handler ni tocar la base de datos ni repositorios. │
└──────────────────────────────────┬─────────────────────────────────────┘
                                   │  (Datos sintácticamente válidos)
                                   ▼
┌────────────────────────────────────────────────────────────────────────┐
│ 2. BARRERA DE APLICACIÓN: MediatR Command Handlers                     │
│    - Orquestación de casos de uso y verificación de existencia.        │
│    - Búsqueda en repositorios (NotFound, Conflict).                    │
│    - Autorización de estado operacional (EstaActivo, EstaAbierto).    │
└──────────────────────────────────┬─────────────────────────────────────┘
                                   │  (Entidades cargadas en memoria)
                                   ▼
┌────────────────────────────────────────────────────────────────────────┐
│ 3. BARRERA DE DOMINIO: Entidades y Agregados DDD                       │
│    - Invariantes financieras, transiciones de estado y cálculo de mora.│
│    - Reglas de negocio puras protegidas contra estados inválidos.      │
│    - Eventos de dominio generados tras la mutación atómica.           │
└────────────────────────────────────────────────────────────────────────┘
```

#### Registro e Inyección de Dependencias
Todos los validadores se registran automáticamente en el contenedor de servicios mediante escaneo de ensamblado en `DependencyInjection.cs`:

```csharp
// Registro automático de todos los AbstractValidator<T> del ensamblado de aplicación (incluyendo internal sealed)
services.AddValidatorsFromAssemblyContaining<IUnitOfWork>(includeInternalTypes: true);

// Registro del pipeline behavior en MediatR
services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
    cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>)); // Validación previa al handler
});
```

#### Funcionamiento del `ValidationBehavior<TRequest, TResponse>`
El behavior intercepta cada comando antes de su ejecución:
1. Resuelve todos los `IValidator<TRequest>` registrados para el mensaje.
2. Si no hay validadores asociados, continúa inmediatamente con `next()`.
3. Ejecuta la validación de forma asíncrona:
   ```csharp
   var context = new ValidationContext<TRequest>(request);
   var validationResults = await Task.WhenAll(
       validators.Select(v => v.ValidateAsync(context, cancellationToken)));
   ```
4. Agrupa los fallos (`ValidationFailure`) y los convierte a `DomainError.Invalid($"{f.PropertyName}: {f.ErrorMessage}")`.
5. Retorna `Resultado<T>.Fallido(errores)` mediante una fábrica compilada por expresiones (`ResultFactory<TResponse>`), garantizando **cero asignaciones por reflexión** en caliente y evitando el lanzamiento innecesario de excepciones como mecanismo de control de flujo.

---

### 7.2 Primeros Pasos y Creación de Validadores (Getting Started)

#### Definición Básica con `AbstractValidator<T>`
Para definir reglas de validación para un comando o modelo, se crea una clase `internal sealed` que hereda de `AbstractValidator<TComando>`. Las reglas se declaran en el constructor:

```csharp
using FluentValidation;

namespace SICAFIN.Application.Caja.Validadores;

internal sealed class CrearCajaValidator : AbstractValidator<CrearCaja>
{
    public CrearCajaValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre de la caja es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no puede superar 100 caracteres.");

        RuleFor(x => x.SucursalId)
            .NotEmpty().WithMessage("La sucursal es obligatoria.");

        RuleFor(x => x.UsuarioId)
            .NotEmpty().WithMessage("El usuario operador es obligatorio.");
    }
}
```

#### Encadenamiento de Validadores (Chaining Validators)
Es posible encadenar múltiples reglas sobre una misma propiedad. Se evalúan en el orden declarado:

```csharp
RuleFor(x => x.Codigo)
    .NotEmpty().WithMessage("El código no puede estar vacío.")
    .Length(3, 10).WithMessage("El código debe tener entre 3 y 10 caracteres.")
    .Matches("^[A-Z0-9]+$").WithMessage("El código solo admite letras mayúsculas y números.");
```

#### Ejecución Manual y el Objeto `ValidationResult`
Cuando se requiere ejecutar un validador manualmente (por ejemplo, en pruebas unitarias o procesos batch):

```csharp
var validador = new CrearCajaValidator();
var comando = new CrearCaja("Caja Principal", sucursalId, "operador1");

ValidationResult resultado = validador.Validate(comando);

if (!resultado.IsValid)
{
    foreach (ValidationFailure fallo in resultado.Errors)
    {
        Console.WriteLine($"Propiedad: {fallo.PropertyName}, Error: {fallo.ErrorMessage}");
    }
}

// Consolidación de todos los mensajes con un separador personalizado:
string mensajes = resultado.ToString(" | ");
```

#### Lanzamiento de Excepciones (`ValidateAndThrow`)
Aunque el pipeline de SICAFIN prioriza el tipo de retorno funcional `Resultado<T>`, FluentValidation proporciona `ValidateAndThrow` para escenarios donde se requiere una excepción imperativa:

```csharp
// Lanza FluentValidation.ValidationException si falla la validación
validador.ValidateAndThrow(comando);

// Equivalente con opciones avanzadas:
validador.Validate(comando, options =>
{
    options.ThrowOnFailures();
    options.IncludeProperties(x => x.Nombre);
});
```

---

### 7.3 Propiedades Complejas (Complex Properties)

Cuando un comando contiene objetos anidados, se reutilizan validadores especializados mediante `SetValidator`:

```csharp
public sealed record RegistrarDireccionDto(string Calle, string Numero, string Ciudad, string Provincia);
public sealed record RegistrarCliente(string Nombres, string Apellidos, RegistrarDireccionDto Direccion);

internal sealed class DireccionDtoValidator : AbstractValidator<RegistrarDireccionDto>
{
    public DireccionDtoValidator()
    {
        RuleFor(x => x.Calle).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Ciudad).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Provincia).NotEmpty().MaximumLength(100);
    }
}

internal sealed class RegistrarClienteValidator : AbstractValidator<RegistrarCliente>
{
    public RegistrarClienteValidator()
    {
        RuleFor(x => x.Nombres).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Apellidos).NotEmpty().MaximumLength(100);

        // Si Direccion es null, el validador hijo no se ejecuta automáticamente
        RuleFor(x => x.Direccion)
            .NotNull().WithMessage("La dirección es obligatoria.")
            .SetValidator(new DireccionDtoValidator());
    }
}
```

> [!NOTE]
> En FluentValidation 12.0, el método obsoleto `InjectValidator()` fue eliminado. Para inyectar validadores registrados en el contenedor de dependencias, use inyección estándar por constructor: `public RegistrarClienteValidator(IValidator<RegistrarDireccionDto> dirValidator) => RuleFor(x => x.Direccion).SetValidator(dirValidator);`.

#### Reglas Anidadas en Línea (Inline Child Rules)
Si no se justifica una clase validadora separada:

```csharp
RuleFor(x => x.Direccion.Calle)
    .NotEmpty()
    .When(x => x.Direccion != null);
```

---

### 7.4 Validación de Colecciones (Collections)

#### Colecciones de Tipos Simples (`RuleForEach`)
Para validar cada elemento individual dentro de una lista o arreglo:

```csharp
public sealed record AsignarPermisos(Guid RolId, List<string> Permisos);

internal sealed class AsignarPermisosValidator : AbstractValidator<AsignarPermisos>
{
    public AsignarPermisosValidator()
    {
        RuleFor(x => x.RolId).NotEmpty();

        RuleForEach(x => x.Permisos)
            .NotEmpty().WithMessage("El permiso en la posición {CollectionIndex} no puede estar vacío.")
            .MaximumLength(50);
    }
}
```

#### Colecciones de Objetos Complejos
Se combina `RuleForEach` con `SetValidator` o `ChildRules`:

```csharp
// Enfoque 1: Con validador secundario reutilizable
RuleForEach(x => x.Partidas)
    .SetValidator(new PartidaContableDtoValidator());

// Enfoque 2: Con ChildRules en línea
RuleForEach(x => x.Partidas).ChildRules(partida =>
{
    partida.RuleFor(p => p.CuentaCodigo).NotEmpty().WithMessage("La cuenta es obligatoria.");
    partida.RuleFor(p => p.Debe).GreaterThanOrEqualTo(0);
    partida.RuleFor(p => p.Haber).GreaterThanOrEqualTo(0);
});
```

#### Filtrado de Elementos en Colecciones con `.Where()`
Permite acotar la validación únicamente a los elementos que cumplan un predicado:

```csharp
RuleForEach(x => x.Cuotas)
    .Where(c => c.EstaVencida)
    .Must(c => c.MontoMora > 0).WithMessage("Las cuotas vencidas deben incluir monto de mora.");
```

#### Diferencia entre `RuleFor` y `RuleForEach` en Colecciones
- `RuleFor(x => x.Partidas)`: Aplica reglas sobre la **colección como un todo** (ej. cantidad mínima de elementos, unicidad).
- `RuleForEach(x => x.Partidas)`: Aplica reglas sobre **cada elemento individual**.

```csharp
// Regla sobre la colección completa: mínimo 2 partidas para partida doble
RuleFor(x => x.Partidas)
    .NotEmpty().WithMessage("Debe incluir partidas contables.")
    .Must(p => p.Count >= 2).WithMessage("Un asiento requiere al menos 2 partidas.");

// Regla sobre cada elemento:
RuleForEach(x => x.Partidas)
    .Must(p => p.Debe > 0 || p.Haber > 0).WithMessage("Cada partida debe tener Debe o Haber mayor a cero.");
```

---

### 7.5 Configuración de Validadores (Configuring Validators)

#### Sobrescritura de Mensajes (`WithMessage`) y Marcadores de Posición (Placeholders)
FluentValidation reemplaza marcadores entre llaves `{...}` en tiempo de ejecución con los valores evaluados:

| Marcador | Descripción | Aplicabilidad |
| :--- | :--- | :--- |
| `{PropertyName}` | Nombre de la propiedad evaluada | Todos |
| `{PropertyValue}` | Valor actual que tomó la propiedad | Todos |
| `{PropertyPath}` | Ruta completa de la propiedad (ej. `Direccion.Calle`) | Todos |
| `{ComparisonValue}` | Valor con el que se compara | `Equal`, `NotEqual`, `GreaterThan`, etc. |
| `{ComparisonProperty}` | Nombre de la propiedad contra la que se compara | Comparaciones entre propiedades |
| `{MinLength}` / `{MaxLength}` | Longitudes mínima y máxima configuradas | `Length`, `MinimumLength`, `MaximumLength` |
| `{TotalLength}` | Cantidad de caracteres ingresados realmente | Validadores de longitud |
| `{From}` / `{To}` | Límites inferior y superior del rango | `InclusiveBetween`, `ExclusiveBetween` |
| `{ExpectedPrecision}` / `{ExpectedScale}` | Precisión y escala esperadas | `PrecisionScale` |
| `{Digits}` / `{ActualScale}` | Dígitos enteros y decimales detectados | `PrecisionScale` |
| `{CollectionIndex}` | Índice numérico del elemento en la colección | `RuleForEach` |

```csharp
RuleFor(x => x.Monto)
    .GreaterThan(0)
    .WithMessage("El campo {PropertyName} debe ser mayor a {ComparisonValue}. Valor recibido: {PropertyValue}");

// Interpolación con lambdas para acceder a otras propiedades del comando:
RuleFor(x => x.MontoRetiro)
    .LessThanOrEqualTo(x => x.SaldoDisponible)
    .WithMessage(x => $"El monto a retirar supera el saldo disponible actual ({x.SaldoDisponible:C2}).");
```

#### Sobrescritura del Nombre de Propiedad (`WithName` vs `OverridePropertyName`)
- `WithName("...")`: Cambia únicamente la etiqueta visible que reemplaza al marcador `{PropertyName}` en el mensaje. En `ValidationResult.Errors`, `PropertyName` conserva el identificador original de C#.
- `OverridePropertyName("...")`: Modifica directamente el valor de `PropertyName` en el `ValidationFailure`.

```csharp
RuleFor(x => x.NumeroIdentificacion)
    .NotEmpty()
    .WithName("Cédula / RUC"); // El mensaje dirá: "'Cédula / RUC' no debe estar vacío."
```

#### Personalización del Indexador de Colecciones (`OverrideIndexer`)
Por defecto, los errores en colecciones se nombran con notación de corchetes (ej. `Partidas[2].CuentaCodigo`). Con `OverrideIndexer` se puede personalizar:

```csharp
RuleForEach(x => x.Documentos)
    .OverrideIndexer((comando, coleccion, item, indice) => item.TipoDocumento)
    .NotEmpty();
// Produce: Documentos[CEDULA].Numero no puede estar vacío.
```

---

### 7.6 Condiciones de Ejecución (Conditions)

#### `When` y `Unless` a Nivel de Regla
Condiciona la ejecución de una regla individual:

```csharp
RuleFor(x => x.NumeroCheque)
    .NotEmpty().WithMessage("El número de cheque es obligatorio para pagos con cheque.")
    .When(x => x.EsPagoCheque);

// Unless es la negación lógica de When:
RuleFor(x => x.CuentaDestinoId)
    .NotEmpty()
    .Unless(x => x.EsRetiroEfectivo);
```

#### Bloques de Condiciones de Nivel Superior (`When` / `Otherwise`)
Aplica la misma condición a múltiples reglas simultáneamente:

```csharp
When(x => x.AplicaInteres, () =>
{
    RuleFor(x => x.TasaInteres).GreaterThan(0).WithMessage("La tasa debe ser mayor a cero.");
    RuleFor(x => x.PlazoMeses).GreaterThan(0).WithMessage("El plazo debe ser mayor a cero.");
}).Otherwise(() =>
{
    RuleFor(x => x.TasaInteres).Equal(0).WithMessage("Productos sin interés deben tener tasa cero.");
});
```

#### Control de Alcance con `ApplyConditionTo`
Por defecto, cuando se encadena `.When(...)` al final de una línea `RuleFor`, la condición se aplica a **todos los validadores previos** de esa cadena (`ApplyConditionTo.AllValidators`). Para acotar la condición exclusivamente al validador inmediatamente anterior, se especifica `ApplyConditionTo.CurrentValidator`:

```csharp
RuleFor(x => x.FotoUrl)
    .NotEmpty() // Se ejecuta SIEMPRE
    .Matches(@"^https?://").When(x => !string.IsNullOrEmpty(x.FotoUrl), ApplyConditionTo.CurrentValidator);
```

---

### 7.7 Catálogo Completo de Validadores Nativos (Built-in Validators)

| Validador | Propósito / Regla | Ejemplo de Sintaxis |
| :--- | :--- | :--- |
| **`NotNull`** | Comprueba que el valor no sea `null`. | `RuleFor(x => x.Id).NotNull();` |
| **`NotEmpty`** | No permite `null`, cadenas vacías, espacios en blanco, colecciones vacías ni ceros (`0`, `0L`, `0.0`, `Guid.Empty`). | `RuleFor(x => x.Nombres).NotEmpty();` |
| **`Null`** | Comprueba que el valor sea estrictamente `null`. | `RuleFor(x => x.FechaCierre).Null();` |
| **`Empty`** | Comprueba que sea `null`, vacío o el valor por defecto del tipo. | `RuleFor(x => x.Observaciones).Empty();` |
| **`Equal`** | Comprueba igualdad con un valor constante u otra propiedad. Admite `StringComparer`. | `RuleFor(x => x.Clave).Equal(x => x.ConfirmarClave);` |
| **`NotEqual`** | Comprueba desigualdad con un valor constante u otra propiedad. | `RuleFor(x => x.OficialDestinoId).NotEqual(x => x.OficialOrigenId);` |
| **`Length`** | Longitud exacta o rango de caracteres para `string`. | `RuleFor(x => x.Codigo).Length(3, 10);` |
| **`MinimumLength`** | Longitud mínima de caracteres para `string`. | `RuleFor(x => x.Clave).MinimumLength(6);` |
| **`MaximumLength`** | Longitud máxima de caracteres para `string`. | `RuleFor(x => x.Descripcion).MaximumLength(500);` |
| **`LessThan`** | Valor estrictamente menor que (`<`). Requiere `IComparable<T>`. | `RuleFor(x => x.Descuento).LessThan(100m);` |
| **`LessThanOrEqualTo`** | Valor menor o igual que (`<=`). | `RuleFor(x => x.Edad).LessThanOrEqualTo(120);` |
| **`GreaterThan`** | Valor estrictamente mayor que (`>`). | `RuleFor(x => x.Monto).GreaterThan(0m);` |
| **`GreaterThanOrEqualTo`**| Valor mayor o igual que (`>=`). | `RuleFor(x => x.SaldoMinimo).GreaterThanOrEqualTo(0m);` |
| **`InclusiveBetween`** | Valor dentro de un rango cerrado `[from, to]` (inclusivo). | `RuleFor(x => x.Mes).InclusiveBetween(1, 12);` |
| **`ExclusiveBetween`** | Valor dentro de un rango abierto `(from, to)` (exclusivo). | `RuleFor(x => x.Porcentaje).ExclusiveBetween(0m, 100m);` |
| **`PrecisionScale`** | Control exacto de dígitos enteros y decimales en `decimal`. | `RuleFor(x => x.Monto).PrecisionScale(19, 2, ignoreTrailingZeros: false);` |
| **`Matches`** | Coincidencia obligatoria con expresión regular (`Regex`). | `RuleFor(x => x.Telefono).Matches(@"^\d{10}$");` |
| **`EmailAddress`** | Formato de correo electrónico válido. Modo simple por defecto (compatible con ASP.NET Core). | `RuleFor(x => x.Email).EmailAddress();` |
| **`CreditCard`** | Número de tarjeta de crédito válido mediante algoritmo de Luhn. | `RuleFor(x => x.NumeroTarjeta).CreditCard();` |
| **`IsInEnum`** | Verifica que un entero pertenezca formalmente a los valores declarados del `enum`. | `RuleFor(x => x.TipoMovimiento).IsInEnum();` |
| **`IsEnumName`** | Verifica que una cadena coincida con el nombre de un miembro de `enum` (case sensitive o insensitive). | `RuleFor(x => x.TipoDocumento).IsEnumName(typeof(TipoDocumento), caseSensitive: false);` |
| **`Must` (Predicate)** | Validación personalizada basada en un delegado `Func<TProperty, bool>`. | `RuleFor(x => x.Cedula).Must(ValidadorIdentificacion.EsCedulaValida);` |

> [!TIP]
> **Precisión Financiera en SICAFIN**: Todos los campos monetarios (`decimal`) que representan montos en dólares (USD) deben validarse con `.PrecisionScale(19, 2, false)` o con `Math.Round(monto, 2) == monto` para garantizar que no existan micro-fracciones de centavo.

---

### 7.8 Validadores Personalizados (Custom Validators)

#### Métodos de Extensión Reutilizables con `Must`
La forma recomendada de encapsular reglas repetitivas (como la verificación de cédula o RUC ecuatoriano) es mediante métodos de extensión sobre `IRuleBuilder<T, TProperty>`:

```csharp
public static class CustomValidationExtensions
{
    public static IRuleBuilderOptions<T, string> CedulaEcuatoriana<T>(
        this IRuleBuilder<T, string> ruleBuilder)
    {
        return ruleBuilder
            .NotEmpty().WithMessage("La cédula es obligatoria.")
            .Must(cedula => ValidadorIdentificacion.EsCedulaValida(cedula))
            .WithMessage("'{PropertyName}' no es una cédula ecuatoriana válida (algoritmo módulo 10).");
    }

    public static IRuleBuilderOptions<T, decimal> MontoPositivoMoneda<T>(
        this IRuleBuilder<T, decimal> ruleBuilder)
    {
        return ruleBuilder
            .GreaterThan(0).WithMessage("El monto debe ser estrictamente positivo.")
            .Must(monto => Math.Round(monto, 2) == monto)
            .WithMessage("El monto admite como máximo 2 decimales en USD.");
    }
}

// Uso en cualquier validador:
RuleFor(x => x.Cedula).CedulaEcuatoriana();
RuleFor(x => x.Monto).MontoPositivoMoneda();
```

#### Placeholders Personalizados en `Must`
Accediendo al `ValidationContext<T>`, se pueden inyectar argumentos de mensaje personalizados:

```csharp
public static IRuleBuilderOptions<T, IList<TElement>> MaximoElementos<T, TElement>(
    this IRuleBuilder<T, IList<TElement>> ruleBuilder, int maximo)
{
    return ruleBuilder.Must((root, lista, context) =>
    {
        context.MessageFormatter
            .AppendArgument("MaximoPermitido", maximo)
            .AppendArgument("TotalRecibido", lista?.Count ?? 0);

        return lista is not null && lista.Count <= maximo;
    }).WithMessage("'{PropertyName}' permite máximo {MaximoPermitido} elementos. Recibidos: {TotalRecibido}.");
}
```

#### Control Total con `Custom`
Para emitir múltiples fallos condicionales sobre un mismo objeto:

```csharp
RuleFor(x => x.Partidas).Custom((partidas, context) =>
{
    if (partidas is null || partidas.Count < 2)
    {
        context.AddFailure("El asiento requiere al menos 2 partidas.");
        return;
    }

    var totalDebe = partidas.Sum(p => p.Debe);
    var totalHaber = partidas.Sum(p => p.Haber);

    if (totalDebe != totalHaber)
    {
        context.AddFailure(nameof(RegistrarAsientoManual.Partidas),
            $"El asiento contable no está cuadrado. Total Debe: {totalDebe:N2}, Total Haber: {totalHaber:N2}. Diferencia: {Math.Abs(totalDebe - totalHaber):N2}.");
    }
});
```

#### Clases Reutilizables `PropertyValidator<T, TProperty>`
Para lógica algorítmica compleja que requiera aislamiento completo:

```csharp
using FluentValidation.Validators;

public sealed class CedulaModulo10Validator<T> : PropertyValidator<T, string>
{
    public override string Name => "CedulaModulo10Validator";

    public override bool IsValid(ValidationContext<T> context, string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        return ValidadorIdentificacion.EsCedulaValida(value);
    }

    protected override string GetDefaultMessageTemplate(string errorCode) =>
        "'{PropertyName}' no cumple con el algoritmo de validación módulo 10 de Ecuador.";
}
```

---

### 7.9 Características Avanzadas del Motor

#### Inclusión de Reglas (`Include`)
Permite componer reglas reutilizables entre comandos que comparten contratos:

```csharp
internal sealed class AuditoriaComandoValidator : AbstractValidator<IComandoAuditable>
{
    public AuditoriaComandoValidator()
    {
        RuleFor(x => x.UsuarioId).NotEmpty().WithMessage("El usuario de auditoría es obligatorio.");
    }
}

internal sealed class AprobarCreditoValidator : AbstractValidator<AprobarCredito>
{
    public AprobarCreditoValidator()
    {
        Include(new AuditoriaComandoValidator());
        RuleFor(x => x.CreditoId).NotEmpty();
    }
}
```

#### Modos de Cascada (`CascadeMode`)
Controla si la evaluación debe detenerse al encontrar el primer fallo:

- `CascadeMode.Continue` (Predeterminado): Evalúa todas las reglas y acumula todos los errores.
- `CascadeMode.Stop`: Detiene la ejecución tan pronto como un validador falla.

En FluentValidation moderno, el modo de cascada se configura por regla o a nivel de clase:

```csharp
internal sealed class CrearProductoCreditoValidator : AbstractValidator<CrearProductoCredito>
{
    public CrearProductoCreditoValidator()
    {
        // Detiene validadores subsiguientes en la misma propiedad si el primero falla
        RuleLevelCascadeMode = CascadeMode.Stop;

        // O regla por regla:
        RuleFor(x => x.Nombre)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .Length(3, 100).WithMessage("El nombre debe tener entre 3 y 100 caracteres.");
    }
}
```

#### Validación Asíncrona (`MustAsync`, `ValidateAsync`)
Permite invocar métodos asíncronos cuando se requiere:

```csharp
RuleFor(x => x.CodigoCuenta)
    .MustAsync(async (codigo, cancellationToken) =>
    {
        return await catalogoServicio.ExisteCodigoAsync(codigo, cancellationToken);
    }).WithMessage("El código contable no existe en el catálogo.");
```

> [!CAUTION]
> **Directriz de Rendimiento en SICAFIN**: La capa de validación declarativa (`FluentValidation`) debe enfocarse exclusivamente en **validación sintáctica, dimensional y estructural en memoria**. Evite consultas a bases de datos en `MustAsync`; la existencia de entidades y unicidad debe verificarse en el Handler con `NotFound` / `Conflict` o en base de datos mediante índices únicos (`HasIndex().IsUnique()`).

#### Grupos de Reglas (`RuleSets`)
Permite ejecutar subconjuntos de reglas bajo demanda:

```csharp
RuleSet("EdicionBasica", () =>
{
    RuleFor(x => x.Nombres).NotEmpty();
    RuleFor(x => x.Apellidos).NotEmpty();
});

// Ejecución dirigida:
validador.Validate(comando, options => options.IncludeRuleSets("EdicionBasica"));
```

#### Reglas Dependientes (`DependentRules`)
Por diseño, todas las reglas en FluentValidation se ejecutan de manera desacoplada para permitir la evaluación asíncrona eficiente. Sin embargo, cuando se necesita garantizar de manera estricta que una regla subordinada solo se ejecute si la regla anterior pasó satisfactoriamente, se encadena el método `DependentRules`:

```csharp
RuleFor(x => x.NumeroDocumento)
    .NotEmpty().WithMessage("El número de documento es obligatorio.")
    .DependentRules(() =>
    {
        RuleFor(x => x.NumeroDocumento)
            .Must(ValidadorCedula.EsValida)
            .WithMessage("La cédula no es válida según módulo 10.");
    });
```

> [!TIP]
> **Directriz de Legibilidad en SICAFIN**: Aunque `DependentRules` es nativo, el autor de FluentValidation y el estándar de diseño de SICAFIN recomiendan preferir la combinación de `RuleLevelCascadeMode = CascadeMode.Stop;` junto con bloques declarativos `.When(...)`. Esto evita la sobre-anidación de lambdas y produce código lineal y más fácil de mantener.

#### Niveles de Severidad, Códigos de Error y Estado Personalizado
- **`WithSeverity`**: Asigna severidad `Severity.Error` (defecto), `Severity.Warning` o `Severity.Info`.
- **`WithErrorCode`**: Asocia un código de error unívoco de catálogo (ej. `ERR_VAL_001` o `VAL_DOC_INVALIDO`).
- **`WithCustomState`**: Adjunta metadatos tipados a `ValidationFailure.CustomState` para consumo por la UI o el pipeline.

```csharp
RuleFor(x => x.ScoreBuro)
    .GreaterThanOrEqualTo(700)
    .WithSeverity(Severity.Warning)
    .WithErrorCode("RIESGO_MODERADO")
    .WithCustomState(x => new { NivelAlerta = "RequiereAprobacionGerencial", LimiteMaximo = 5000m });
```

---

### 7.10 Validación Polimórfica y Jerarquías de Herencia (`SetInheritanceValidator`)

Cuando un comando o modelo de entrada expone una propiedad de tipo abstracto o interfaz (por ejemplo, tipos de garantía, medios de pago o transacciones de cartera), FluentValidation permite definir validadores hijos específicos por cada subtipo concreto en tiempo de ejecución mediante `SetInheritanceValidator`:

```csharp
public interface IGarantiaDto
{
    decimal ValorComercial { get; }
}

public sealed record GarantiaHipotecariaDto(
    decimal ValorComercial,
    string NumeroFinca,
    string Notaria) : IGarantiaDto;

public sealed record GarantiaPrendariaDto(
    decimal ValorComercial,
    string NumeroChasis,
    int AnioFabricacion) : IGarantiaDto;

public sealed record RegistrarGarantiasCredito(
    Guid CreditoId,
    IGarantiaDto GarantiaPrincipal,
    List<IGarantiaDto> GarantiasAdicionales,
    string UsuarioId);
```

#### Validadores Específicos por Subclase
```csharp
internal sealed class GarantiaHipotecariaValidator : AbstractValidator<GarantiaHipotecariaDto>
{
    public GarantiaHipotecariaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.ValorComercial).GreaterThan(0);
        RuleFor(x => x.NumeroFinca).NotEmpty().MaximumLength(50);
        RuleFor(x => x.Notaria).NotEmpty().MaximumLength(100);
    }
}

internal sealed class GarantiaPrendariaValidator : AbstractValidator<GarantiaPrendariaDto>
{
    public GarantiaPrendariaValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;
        RuleFor(x => x.ValorComercial).GreaterThan(0);
        RuleFor(x => x.NumeroChasis).NotEmpty().Length(17);
        RuleFor(x => x.AnioFabricacion).InclusiveBetween(1900, DateTime.UtcNow.Year + 1);
    }
}
```

#### Configuración en el Validador Raíz
Se utiliza `SetInheritanceValidator` tanto para propiedades individuales (`RuleFor`) como para colecciones polimórficas (`RuleForEach`):

```csharp
internal sealed class RegistrarGarantiasCreditoValidator : AbstractValidator<RegistrarGarantiasCredito>
{
    public RegistrarGarantiasCreditoValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.CreditoId).NotEmpty();
        RuleFor(x => x.UsuarioId).NotEmpty();

        // 1. Validación polimórfica sobre propiedad individual
        RuleFor(x => x.GarantiaPrincipal)
            .NotNull().WithMessage("La garantía principal es obligatoria.")
            .SetInheritanceValidator(v =>
            {
                v.Add<GarantiaHipotecariaDto>(new GarantiaHipotecariaValidator());
                v.Add<GarantiaPrendariaDto>(new GarantiaPrendariaValidator());
            });

        // 2. Validación polimórfica sobre colecciones (RuleForEach)
        RuleForEach(x => x.GarantiasAdicionales)
            .SetInheritanceValidator(v =>
            {
                // Admite también sobrecargas con factories diferidas (lazy construction)
                v.Add<GarantiaHipotecariaDto>(_ => new GarantiaHipotecariaValidator());
                v.Add<GarantiaPrendariaDto>(_ => new GarantiaPrendariaValidator());
            });
    }
}
```

> [!WARNING]
> **Limitación Crítica**: Cada subclase concreta que deba ser validada debe registrarse **explícitamente** con `v.Add<TSubClase>()`. Registrar una interfaz base o clase intermedia (ej. `v.Add<IGarantiaDto>(new BaseValidator())`) **no** evaluará instancias de `GarantiaHipotecariaDto` ni `GarantiaPrendariaDto`.

---

### 7.11 Localización e Internacionalización de Mensajes (Localization)

FluentValidation incorpora soporte nativo para traducir automáticamente los mensajes de validación al idioma del hilo de ejecución actual (`CultureInfo.CurrentUICulture`).

#### 1. Sobrescritura Localizada por Regla con Archivos de Recursos (`.resx`)
Si se utilizan recursos `.resx` con envolturas fuertemente tipadas en el proyecto:

```csharp
RuleFor(x => x.NumeroDocumento)
    .NotEmpty()
    .WithMessage(x => MensajesValidacion.DocumentoRequerido);
```

#### 2. Integración con `IStringLocalizer` de .NET
Para inyectar el localizador estándar de ASP.NET Core / .NET:

```csharp
internal sealed class ClienteComandoValidator : AbstractValidator<RegistrarCliente>
{
    public ClienteComandoValidator(IStringLocalizer<RegistrarCliente> localizer)
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Nombres)
            .NotEmpty()
            .WithMessage(x => localizer["NombresRequeridos"]);
    }
}
```

#### 3. Reemplazo Global de Mensajes por Defecto (`ILanguageManager`)
Si se desea sustituir el catálogo de mensajes predeterminados de FluentValidation (por ejemplo, el mensaje de `NotNullValidator` o `NotEmptyValidator`), se hereda de `LanguageManager` o se implementa `ILanguageManager`:

```csharp
public sealed class SicafinLanguageManager : FluentValidation.Resources.LanguageManager
{
    public SicafinLanguageManager()
    {
        // Sobrescritura para español (cultura raíz y regional)
        AddTranslation("es", "NotNullValidator", "El campo '{PropertyName}' es obligatorio.");
        AddTranslation("es", "NotEmptyValidator", "El campo '{PropertyName}' no puede estar vacío.");
        AddTranslation("es-EC", "NotNullValidator", "El campo '{PropertyName}' es obligatorio.");
        AddTranslation("es-EC", "NotEmptyValidator", "El campo '{PropertyName}' no puede estar vacío.");

        // Sobrescritura para inglés si aplica
        AddTranslation("en", "NotNullValidator", "'{PropertyName}' is required.");
        AddTranslation("en-US", "NotNullValidator", "'{PropertyName}' is required.");
    }
}
```

El gestor se registra una única vez durante el inicio de la aplicación en `DependencyInjection.cs` o `Program.cs`:

```csharp
ValidatorOptions.Global.LanguageManager = new SicafinLanguageManager();
```

#### 4. Fijar Cultura Global o Deshabilitar Localización
- **Fijar idioma forzado a nivel de aplicación**:
  ```csharp
  ValidatorOptions.Global.LanguageManager.Culture = new CultureInfo("es-EC");
  ```
- **Deshabilitar la localización automática** (fuerza siempre el inglés base, ignorando `CurrentUICulture`):
  ```csharp
  ValidatorOptions.Global.LanguageManager.Enabled = false;
  ```

---

### 7.12 Ciclo de Vida y Características Avanzadas del Motor

#### Intercepción Previa al Motor con `PreValidate`
Si se requiere ejecutar lógica especial antes de que FluentValidation aplique cualquier regla e inclusive antes de la comprobación estándar de nulidad del modelo, se sobrescribe el método `PreValidate`:

```csharp
internal sealed class ComandoTransaccionalValidator<T> : AbstractValidator<T> where T : class
{
    protected override bool PreValidate(ValidationContext<T> context, ValidationResult result)
    {
        if (context.InstanceToValidate is null)
        {
            result.Errors.Add(new ValidationFailure("", "El comando recibido no puede ser nulo."));
            return false; // Aborta la ejecución de todas las reglas subsiguientes
        }
        return true; // Continúa con la validación normal
    }
}
```

#### Contexto de Datos de Nivel Superior (`RootContextData`)
Dado que los validadores son **sin estado (stateless)**, si un validador personalizado o un delegado `Custom` requiere acceso a metadatos externos no presentes en el DTO (como fecha operativa del sistema, identificador de tenant o flags de auditoría), se utiliza el diccionario `RootContextData` de `ValidationContext`:

```csharp
// 1. En el emisor o pipeline behavior:
var context = new ValidationContext<RegistrarAsientoManual>(comando);
context.RootContextData["FechaOperativa"] = fechaOperativaHoy;

// 2. Dentro del validador declarativo:
RuleFor(x => x.Fecha)
    .Custom((fecha, ctx) =>
    {
        if (ctx.RootContextData.TryGetValue("FechaOperativa", out var fechaObj) &&
            fechaObj is DateOnly fechaHoy &&
            fecha > fechaHoy)
        {
            ctx.AddFailure("Fecha", "La fecha del asiento no puede ser posterior a la fecha operativa actual.");
        }
    });
```

#### Personalización de Excepciones (`RaiseValidationException`)
Cuando se invoca `ValidateAndThrow`, el motor lanza `ValidationException`. Es posible personalizar este comportamiento sobrescribiendo `RaiseValidationException`:

```csharp
protected override void RaiseValidationException(ValidationContext<T> context, ValidationResult result)
{
    var errores = result.Errors.Select(e => e.ErrorMessage);
    throw new DomainException($"Falló la validación de entrada: {string.Join(", ", errores)}");
}
```

---

### 7.13 Estrategia Integral de Pruebas Unitarias (`FluentValidation.TestHelper`)

#### Filosofía de Caja Negra (Black-Box Testing)
Los validadores deben probarse como componentes de "caja negra": se provee un comando con datos específicos y se asevera que los errores o la aprobación sean los esperados, **sin hacer suposiciones sobre el orden interno o la estructura de las reglas**.

#### Métodos `TestValidate` y `TestValidateAsync`
FluentValidation incluye métodos especializados de prueba en el namespace `FluentValidation.TestHelper`:

```csharp
using FluentValidation.TestHelper;
using Xunit;

public sealed class AprobarClienteValidatorTests
{
    private readonly AprobarClienteValidator _validator = new();

    [Fact]
    public void Validar_ComandoCompleto_NoGeneraErrores()
    {
        var comando = new AprobarCliente(Guid.NewGuid(), "admin");
        var resultado = _validator.TestValidate(comando);

        resultado.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validar_SinUsuario_FallaConErrorEspecifico()
    {
        var comando = new AprobarCliente(Guid.NewGuid(), "");
        var resultado = _validator.TestValidate(comando);

        // Aserciones encadenadas granulares:
        resultado.ShouldHaveValidationErrorFor(x => x.UsuarioId)
            .WithErrorMessage("El usuario que aprueba es obligatorio.")
            .WithSeverity(Severity.Error);
    }
}
```

#### Aserciones Estrictas con `.Only()` y Métodos Inversos
Para garantizar que **únicamente** falló la propiedad deseada y que no se colaron errores no intencionados:

```csharp
var resultado = _validator.TestValidate(comando);

// Garantiza que SOLO falló la propiedad Nombre y ninguna otra:
resultado.ShouldHaveValidationErrorFor(x => x.Nombre).Only();

// Garantiza que falló con ese mensaje exacto y fue el único fallo en todo el resultado:
resultado.ShouldHaveValidationErrorFor(x => x.Nombre)
    .WithErrorMessage("El nombre de la caja es obligatorio.")
    .Only();
```

Métodos inversos disponibles para verificaciones negativas:
- `WithoutMessage("...")`
- `WithoutErrorCode("...")`
- `WithoutSeverity(Severity.Info)`
- `WithoutCustomState()`

#### Rutas en Cadenas para Propiedades Profundas o Colecciones
Cuando no es posible expresar la propiedad mediante una lambda tipada (ej. indexación de colecciones):

```csharp
resultado.ShouldHaveValidationErrorFor("Partidas[0].Debe");
resultado.ShouldNotHaveValidationErrorFor("Direcciones[1].Calle");
```

#### Directriz Estricta sobre Mocks: Evitar Mocking de Validadores
> [!CAUTION]
> **Prohibido Mockear `IValidator<T>` con Librerías Dinámicas**:
> Mockear `IValidator<T>` con bibliotecas como `NSubstitute` o `Moq` acopla las pruebas a detalles de implementación internos de FluentValidation (estructuras internas de `ValidationResult`, selectores de reglas y extensiones), haciendo los tests extremadamente frágiles ante actualizaciones de versiones mayores.
> 
> **Enfoque Recomendado**:
> 1. En pruebas de handlers o casos de uso, provea la **instancia real** del validador con datos inválidos para disparar el fallo.
> 2. Si en un escenario excepcional de integración de pipeline se requiere simular un fallo forzado, use **`InlineValidator<T>`** nativo de FluentValidation:
>    ```csharp
>    var stubValidator = new InlineValidator<RegistrarCliente>();
>    stubValidator.RuleFor(x => x.NumeroDocumento).Must(_ => false).WithMessage("Error de prueba");
>    // stubValidator implementa IValidator<RegistrarCliente> de forma nativa y segura
>    ```

---

### 7.14 Integración Moderna: MediatR Pipeline, Minimal APIs y Desktop

#### Exclusión de Tecnologías y Enfoques Obsoletos
> [!IMPORTANT]
> **Tecnologías NO Utilizadas en SICAFIN**:
> - **Prohibido el paquete `FluentValidation.AspNetCore`**: Dicho paquete acoplaba la validación al pipeline sincrónico de `ModelState` de MVC clásico, no soportaba validación asíncrona, generaba comportamiento "mágico" difícil de depurar y se encuentra formalmente deprecado para arquitecturas modernas.
> - **Prohibida la validación sincrónica en controladores**: En arquitecturas limpias y CQRS, los handlers de aplicación no dependen del contexto HTTP ni de `ModelStateDictionary`.

#### 1. Enfoque Primario en SICAFIN: Pipeline Behavior de MediatR
Todo comando que muta el sistema es interceptado automáticamente por `ValidationBehavior<TRequest, TResponse>`:
1. Resuelve los validadores registrados con `includeInternalTypes: true`.
2. Ejecuta `v.ValidateAsync(context, ct)` concurrentemente.
3. Si hay errores, detiene el pipeline inmediatamente (Fail-Fast) y retorna `Resultado<T>.Fallido(errores)`.
4. El handler nunca es invocado y la base de datos no recibe ninguna consulta innecesaria.
5. El comportamiento `AuditLoggingBehavior` registra el intento fallido en `AuditoriaComando`.

#### 2. Enfoque en APIs Web y Minimal APIs (Microservicios / Integraciones HTTP)
En escenarios donde se expongan endpoints HTTP o Minimal APIs en la solución:

```csharp
app.MapPost("/api/clientes", async (
    RegistrarCliente comando,
    IValidator<RegistrarCliente> validator,
    IMediator mediator) =>
{
    // Ejecución explícita del validador:
    ValidationResult validationResult = await validator.ValidateAsync(comando);

    if (!validationResult.IsValid)
    {
        // En FluentValidation 11.1+ y 12.0, ToDictionary() produce el formato RFC 7807 estándar
        return Results.ValidationProblem(validationResult.ToDictionary());
    }

    var resultado = await mediator.Send(comando);
    return resultado.EsExitoso
        ? Results.Created($"/api/clientes/{resultado.Valor}", resultado.Valor)
        : Results.BadRequest(resultado.Errores);
});
```

#### 3. Presentación en Escritorio (Avalonia UI / Desktop)
En la capa de presentación de escritorio:
- El ViewModel envía el comando mediante `IMediator.Send(comando)`.
- El ViewModel recibe la estructura `Resultado<T>` tipada. Si `!resultado.EsExitoso`, proyecta los mensajes de error en el contenedor de notificaciones o badges de la interfaz de usuario con cero excepciones en tiempo de ejecución.

---

### 7.15 Guía Oficial de Compatibilidad y Migración a FluentValidation 12.0

FluentValidation 12.0 es una versión mayor enfocada en modernización de plataforma, remoción de código obsoleto y rendimiento. Se deben considerar los siguientes cambios arquitectónicos:

1. **Requisitos de Plataforma**:
   - .NET 8 es la versión mínima requerida. Se eliminó el soporte para .NET Standard 2.0/2.1, .NET Core 3.1, .NET 5, .NET 6 y .NET 7.
   - En SICAFIN (.NET 10 y C# 14), la compatibilidad es óptima y nativa.
2. **Eliminación de `Transform` y `TransformForEach`**:
   - Los métodos de transformación deprecados en 11.x fueron eliminados. El preprocesamiento de datos (como `.Trim()`) debe realizarse en el constructor del comando o mediante DTOs inmutables.
3. **Eliminación Definitiva de `CascadeMode.StopOnFirstFailure`**:
   - Se removió `CascadeMode.StopOnFirstFailure` y la propiedad obsoleta `AbstractValidator.CascadeMode`.
   - **Migración Oficial**:
     ```csharp
     // Antes (11.x obsoleto):
     CascadeMode = CascadeMode.StopOnFirstFailure;

     // Ahora (12.x):
     ClassLevelCascadeMode = CascadeMode.Continue;
     RuleLevelCascadeMode = CascadeMode.Stop;

     // En llamadas a .Cascade():
     RuleFor(x => x.Campo).Cascade(CascadeMode.Stop).NotEmpty();
     ```
4. **Eliminación de `InjectValidator()`**:
   - `RuleFor(x => x.Prop).InjectValidator()` fue eliminado. Se debe utilizar inyección de dependencias tradicional en el constructor:
     ```csharp
     public class MiValidador(IValidator<HijoDto> hijoValidador) : AbstractValidator<PadreDto>
     {
         public MiValidador() : this(new HijoDtoValidator()) { }
         // o inyectado directamente en el contenedor
     }
     ```
5. **Eliminación de `EnsureInstanceNotNull`**:
   - No es posible sobreescribir la comprobación de instancia nula raíz; FluentValidation siempre garantiza que el modelo validado no sea nulo.
6. **Actualización de la API de Pruebas**:
   - `ShouldHaveAnyValidationError()` fue renombrado a `ShouldHaveValidationErrors()`.
   - `ShouldHaveValidationErrors()` y `ShouldNotHaveAnyValidationErrors()` son ahora métodos de instancia sobre `TestValidationResult`.
   - `ITestValidationContinuation` expone ahora la propiedad `MatchedFailures`.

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
