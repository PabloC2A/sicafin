# 00 — Convención de Código, Versiones de Paquetes y Buenas Prácticas SICAFIN

Este documento establece las reglas oficiales de arquitectura, convenciones de código moderno en C# 14, versiones de dependencias NuGet y buenas prácticas para todas las capas del proyecto **SICAFIN**.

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
   // Creación directa:
   string[] fondos = ["Aportes de socios", "Financiamiento externo"];
   List<int> numeros = [1, 2, 3];
   IReadOnlyList<CargoDto> vacio = [];

   // Concatenación / Spread:
   var todos = [.. activos, .. inactivos];
   ```
3. **File-Scoped Namespaces**:
   Todos los archivos deben usar namespaces con ámbito de archivo para eliminar niveles innecesarios de indentación:
   ```csharp
   namespace SICAFIN.Infrastructure.Persistence;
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
   Toda clave primaria autogenerada en el dominio debe crearse con `Guid.CreateVersion7()`. Esto asegura orden temporal ascendente, eliminando la fragmentación de índices B-Tree en SQLite y bases relacionales.
7. **APIs Criptográficas Modernas**:
   Uso de métodos estáticos optimizados de la BCL: `Rfc2898DeriveBytes.Pbkdf2` y `CryptographicOperations.FixedTimeEquals` para evitar ataques de canal lateral (timing attacks).
8. **Inmutabilidad con `sealed record`**:
   Los DTOs, comandos, consultas y eventos de dominio deben declararse como `sealed record`:
   ```csharp
   public sealed record CrearCliente(string Cedula, string Nombres, string Apellidos) : IComando<Guid>;
   ```

---

## 0.1 Matriz de Paquetes NuGet y Convenciones por Versión

A continuación se detalla cada paquete NuGet instalado en la solución, su versión exacta y las convenciones de código modernas que impone dicha versión.

### 1. Microsoft Entity Framework Core 10 (`10.0.12`)
*Instalado en: `SICAFIN.Infrastructure`, `SICAFIN.Tests`*
- **Paquetes**:
  - `Microsoft.EntityFrameworkCore.Sqlite.Core` (`10.0.12`)
  - `Microsoft.EntityFrameworkCore.Design` (`10.0.12`)
  - `Microsoft.EntityFrameworkCore.InMemory` (`10.0.12`)
  - `SQLitePCLRaw.bundle_e_sqlcipher` (`2.1.11`) (proveedor nativo de cifrado SQLCipher)
- **Convenciones Modernas**:
  1. **Configuraciones Modulares (`IEntityTypeConfiguration<T>`)**:
     Prohibido agrupar mapeos en un `OnModelCreating` gigante. Cada entidad tiene su clase de configuración en `Configurations/` y se registran automáticamente con:
     ```csharp
     modelBuilder.ApplyConfigurationsFromAssembly(typeof(SicafinDbContext).Assembly);
     ```
  2. **Consultas de Lectura con `.AsNoTracking()`**:
     Toda consulta para listados, combos o DTOs debe incluir `.AsNoTracking()` para no saturar el `ChangeTracker`.
  3. **Mitigación de Producto Cartesiano con `.AsSplitQuery()`**:
     En entidades con múltiples colecciones dependientes (ej. `Credito` con cuotas, garantes y transacciones), invocar `.AsSplitQuery()` para evitar explosión cartesiana de joins.
  4. **Adición Sincrónica con `DbSet.Add()`**:
     Usar `DbSet.Add(entidad)` en lugar de `AddAsync`, salvo que se use un generador de valores asíncrono especial.
  5. **Operaciones en Lote (`ExecuteUpdateAsync` / `ExecuteDeleteAsync`)**:
     Para actualizaciones masivas de estado (ej. inactivación de múltiples registros), usar `ExecuteUpdateAsync` en lugar de cargar entidades a memoria para luego llamar a `SaveChangesAsync`.
  6. **Aislamiento de Migraciones CLI**:
     Implementar `IDesignTimeDbContextFactory<SicafinDbContext>` para desacoplar las herramientas de línea de comando (`dotnet ef migrations`) de la UI.

---

### 2. MediatR (`14.2.0`)
*Instalado en: `SICAFIN.Application`, `SICAFIN.Infrastructure`*
- **Convenciones Modernas en MediatR v14**:
  1. **Registro Automático Basado en Ensamblado**:
     En [`DependencyInjection.cs`](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/SICAFIN.Infrastructure/DependencyInjection.cs):
     ```csharp
     services.AddMediatR(cfg => cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>());
     ```
  2. **Contratos CQRS Tipados con `sealed record`**:
     - Comandos: implementan `IComando<TResultado>` (que hereda de `IRequest<Resultado<TResultado>>`).
     - Consultas: implementan `IConsulta<TResultado>` (que hereda de `IRequest<Resultado<TResultado>>`).
  3. **Manejadores Delgados e Inmutables**:
     Los handlers son clases `internal sealed` que reciben sus dependencias por constructor primario y retornan siempre `Resultado<T>`:
     ```csharp
     internal sealed class CrearClienteHandler(
         IClienteRepositorio clientes,
         IUnitOfWork uow) : IManejadorComando<CrearCliente, Guid>
     {
         public async Task<Resultado<Guid>> Handle(CrearCliente comando, CancellationToken ct) { ... }
     }
     ```
  4. **Despacho de Eventos de Dominio**:
     Los eventos de dominio se encapsulan en `NotificacionDominio<IDominioEvento>` y se publican con `await _mediator.Publish(notificacion, ct)`.

---

### 3. QuestPDF (`2026.8.0`)
*Instalado en: `SICAFIN.Infrastructure`*
- **Convenciones Modernas en QuestPDF 2026**:
  1. **Configuración de Licencia Comunitaria**:
     Configurar la licencia una sola vez en el constructor estático del servicio:
     ```csharp
     static ServicioReportes() => QuestPDF.Settings.License = LicenseType.Community;
     ```
  2. **Diseño Declarativo y Tipado**:
     Construcción de documentos mediante la Fluent API `Document.Create(container => { ... })`.
  3. **Medidas y Constantes Tipadas**:
     Usar `PageSizes.A4`, `PageSizes.A4.Landscape()`, márgenes y fuentes definidas en constantes de diseño en lugar de números mágicos dispersos.
  4. **Componentización**:
     Para reportes complejos, extraer componentes reutilizables mediante `IComponent` (ej. encabezados con logo de la caja, tablas de amortización, pies de página con numeración).

---

### 4. ClosedXML (`0.105.1`)
*Instalado en: `SICAFIN.Infrastructure`*
- **Convenciones Modernas en ClosedXML**:
  1. **Gestión Determinista de Recursos (`using var`)**:
     Todo libro de cálculo debe crearse con declaración `using`:
     ```csharp
     using var libro = new XLWorkbook();
     ```
  2. **Asignación Fuerte de Celdas**:
     Usar `.SetValue(valor)` con tipos primitivos (`string`, `decimal`, `int`, `DateTime`) en lugar de manipulación débil.
  3. **Ajuste Automático de Columnas**:
     Invocar siempre `hoja.Columns().AdjustToContents()` antes de guardar para garantizar legibilidad.
  4. **Exportación Eficiente a Memoria**:
     Escribir directamente al `MemoryStream` y retornar `ms.ToArray()` sin archivos temporales residuales en disco:
     ```csharp
     using var ms = new MemoryStream();
     libro.SaveAs(ms);
     return ms.ToArray();
     ```

---

### 5. Avalonia UI (`12.1.2`)
*Instalado en: `SICAFIN.Desktop`*
- **Paquetes**:
  - `Avalonia` (`12.1.2`)
  - `Avalonia.Desktop` (`12.1.2`)
  - `Avalonia.Themes.Fluent` (`12.1.2`)
  - `Avalonia.Fonts.Inter` (`12.1.2`)
  - `AvaloniaUI.DiagnosticsSupport` (`2.2.3`, solo en Debug)
- **Convenciones Modernas en Avalonia 12**:
  1. **Compiled Bindings por Defecto**:
     Activado en el `.csproj` mediante `<AvaloniaUseCompiledBindingsByDefault>true</AvaloniaUseCompiledBindingsByDefault>`.
     En vistas XAML, declarar siempre el `x:DataType="vm:MiViewModel"` para detección de errores en tiempo de compilación.
  2. **Tema Fluido y Tipografía**:
     Uso de `FluentTheme` e integración de fuente oficial `Inter` sin depender de tipografías instaladas en el sistema operativo del cliente.
  3. **Cero Lógica de Negocio en Code-Behind**:
     Los archivos `.axaml.cs` contienen únicamente la inicialización de componentes (`InitializeComponent()`). Toda acción es coordinada por ViewModels.

---

### 6. CommunityToolkit.Mvvm (`8.4.2`)
*Instalado en: `SICAFIN.Desktop`*
- **Convenciones Modernas (Generadores de Código)**:
  1. **Propiedades Reactivas con `[ObservableProperty]`**:
     Declarar campos privados en `_camelCase`; el generador crea la propiedad pública `PascalCase` con notificación de cambios (`INotifyPropertyChanged`):
     ```csharp
     [ObservableProperty]
     private string _numeroDocumento = string.Empty;
     ```
  2. **Comandos Asíncronos con `[RelayCommand]`**:
     Genera automáticamente la propiedad de comando con gestión de estado `IsRunning` y cancelación:
     ```csharp
     [RelayCommand]
     private async Task GuardarAsync(CancellationToken ct) { ... }
     ```
  3. **Validación en ViewModels**:
     Heredar de `ObservableValidator` cuando se requiera validación visual de formularios en pantalla.

---

### 7. Microsoft Extensions DependencyInjection (`10.0.12`)
*Instalado en: `SICAFIN.Desktop`, `SICAFIN.Infrastructure`*
- **Convenciones**:
  - Modularizar el registro de servicios mediante métodos de extensión: `services.AgregarInfraestructura()`, `services.AgregarAplicacion()`.
  - Inyección por constructor primario en todos los consumidores.
  - Resolución de servicios en la raíz de la aplicación (composición en el arranque de Desktop).

---

### 8. xUnit (`2.9.3`), NSubstitute (`6.2.0`) y Coverlet (`10.0.1`)
*Instalado en: `SICAFIN.Tests`*
- **Convenciones Modernas de Testing**:
  1. **Pruebas Teóricas con `[Theory]` e `[InlineData]`**:
     Para validar invariantes de cálculo financiero (amortización, tasas, redondeos) con múltiples casos de borde.
  2. **Mocks con NSubstitute**:
     Sintaxis concisa y tipada:
     ```csharp
     var repo = Substitute.For<IClienteRepositorio>();
     repo.ObtenerPorIdAsync(clienteId, Arg.Any<CancellationToken>())
         .Returns(cliente);
     
     await repo.Received(1).AgregarAsync(Arg.Any<Cliente>(), Arg.Any<CancellationToken>());
     ```
  3. **Aislamiento en Memoria**:
     Para pruebas de persistencia, usar `SqliteConnection("DataSource=:memory:")` abierta en el constructor de la prueba y desechada en `Dispose()` para garantizar total independencia entre ejecuciones.

---

## 1. Principios Universales de Diseño

### KISS (Keep It Simple, Stupid)
- Mantén cada componente lo más simple posible.
- Evita sobre-ingeniería: no introduzcas árboles de especificaciones abstractas, decoradores innecesarios ni reflexión cuando una consulta LINQ directa o un método puro resuelva el problema.
- Código legible para desarrolladores de cualquier nivel: métodos cortos, nombres explícitos y lógica lineal sin anidamiento excesivo.

### DRY (Don't Repeat Yourself)
- No dupliques lógica de consultas, mapeos ni cálculos financieros.
- **En Repositorios**: Utilizar una clase base de persistencia interna (`RepositorioBase<T>`) para operaciones comunes (`ObtenerPorIdAsync`, `Agregar`, `Actualizar`) en lugar de duplicar código en decenas de archivos.
- **En Carga Relacional**: Centralizar consultas con múltiples `.Include(...)` en métodos reutilizables en lugar de repetir bloques idénticos en cada búsqueda.
- **En Secuencias**: Centralizar la lógica de incremento correlativo en un servicio unificado en lugar de replicar contadores artesanales dispersos.

### SOLID

- **S — Single Responsibility Principle (Responsabilidad Única)**:
  - Cada clase debe tener una sola razón para cambiar.
  - Prohibido acumular múltiples repositorios en un mismo archivo (ej. `MoraCreditoRepositorios.cs` o `CarteraFase2Repositorios.cs`). Cada repositorio debe residir en su propio archivo.
  - Prohibido el `DbContext` monolítico: las configuraciones de EF Core deben modularizarse en clases independientes mediante `IEntityTypeConfiguration<T>`.
- **O — Open / Closed Principle (Abierto / Cerrado)**:
  - Abierto a extensión, cerrado a modificación.
  - Los servicios que admitan múltiples formatos (como reportes PDF, Excel o CSV) deben basarse en abstracciones e interfaces para permitir nuevos formatos sin editar clases existentes.
  - Evitar acoplamientos rígidos directos a SQLite mediante casts explícitos `(SqliteConnection)` en servicios generales.
- **L — Liskov Substitution Principle (Sustitución de Liskov)**:
  - Cualquier implementación concreta de un repositorio o servicio debe poder reemplazar a su interfaz sin alterar la corrección del programa.
  - Evitar implementar métodos de forma explícita (`IInterfaz.Metodo`) que oculten el contrato natural de la clase.
- **I — Interface Segregation Principle (Segregación de Interfaces)**:
  - Interfaces pequeñas, atómicas y orientadas al cliente (ej. `ICanastaMoraRepositorio`, `IRangoMoraRepositorio`).
  - No obligues a un repositorio a implementar métodos ajenos a su agregado.
- **D — Dependency Inversion Principle (Inversión de Dependencias)**:
  - Los módulos de alto nivel no deben depender de los de bajo nivel; ambos dependen de abstracciones.
  - **Regla Estricta**: Todo servicio de infraestructura (`ServicioReportes`, `ServicioRespaldo`, `CifradorClaves`) consumido por otras capas debe tener una interfaz en `Application` o `Domain` (`IServicioReportes`, `IServicioRespaldo`, `ICifradorClaves`).
  - **Prohibido**: Llamar a métodos estáticos de infraestructura directamente desde la interfaz de usuario (`SICAFIN.Desktop`). Toda interacción pasa por inyección de dependencias (DI).

### YAGNI (You Aren't Gonna Need It)
- Implementa únicamente lo requerido por el caso de uso actual de la cooperativa/caja de ahorro.
- No construyas soporte distribuido, multi-tenant o microservicios que no forman parte del MVP.

### Composition over Inheritance (Composición sobre Herencia)
- Prefiere la composición de objetos frente a jerarquías de herencia complejas.
- En el modelado de EF Core, modela conceptos dependientes mediante Value Objects y colecciones propias usando `OwnsOne` y `OwnsMany` (`Direccion`, `Cuotas`, `HistorialEstados`, `Garantes`), preservando agregados ricos y cohesivos.

---

## 2. Patrones de Diseño Oficiales en SICAFIN

### Creacionales
- **Factory Method**: Métodos estáticos de fábrica `Crear(...)` en entidades de dominio para validar invariantes antes de la instanciación.
- **IDesignTimeDbContextFactory**: Fábrica de diseño (`SicafinDbContextFactory`) para aislar las herramientas de migraciones (`dotnet ef`) de la aplicación final.
- **Builder**: Construcción fluida de reportes con QuestPDF (`Document.Create(...)`) y configuración de entidades con `EntityTypeBuilder<T>`.
- **Singleton**: Servicios sin estado y de costo único (`ICifradorClaves`, `IFechaOperativa`).

### Estructurales
- **Adapter**:
  - Repositorios que adaptan la persistencia relacional de EF Core a los contratos puros de `Domain`.
  - `CifradorClavesPbkdf2` que adapta las primitivas criptográficas de .NET (`Rfc2898DeriveBytes`) a la interfaz `ICifradorClaves`.
- **Facade**: `UnitOfWork` actuando como fachada coordinando la persistencia de cambios en base de datos y la publicación de eventos de dominio con MediatR.

### Comportamiento
- **Observer / Mediator**: Desacoplamiento de casos de uso mediante MediatR (`IComando`, `IConsulta`) y publicación de notificaciones de dominio (`NotificacionDominio<IDominioEvento>`).
- **Repository**: Abstracción de acceso a colecciones de dominio sin filtrar `IQueryable` fuera de la infraestructura.
- **Unit of Work**: Coordinación de transacciones atómicas para asegurar que múltiples cambios en agregados se confirmen conjuntamente.
- **Strategy**: Para algoritmos financieros intercambiables (ej. métodos de amortización, fórmulas de provisión de cartera y motores de exportación).

---

## 3. Paradigma y Arquitectura

- **Dominio: POO rica.** Agregados sellados con invariantes adentro. Nada de entidades anémicas (clases solo con datos y lógica en servicios externos).
- **Bordes funcionales:** `Resultado<T>` explícito en vez de excepciones para reglas de negocio; `Nullable enable`, nada de nulls sorpresa; `Map/MapAsync` para transformar sin `if` anidados.
- **Cálculos puros aislados:** `Calculadora*` sin estado, sin base de datos, 100% testeables en memoria.

---

## 4. Gets, Sets y Métodos de Dominio

```csharp
public sealed class Cargo : EntidadBase
{
    public string Nombre { get; private set; } = null!; // get público, set privado. Siempre.
    private Cargo() { }                                  // solo para EF Core.
    public static Cargo Crear(...) { ... }               // única forma de nacer: valida y devuelve.
    public void Desactivar() { ... }                     // verbos de negocio, no setters.
}
```

Reglas:
- `get` público + `set` privado (`protected` en `EntidadBase`). **Prohibido `set` público**.
- Constructor privado sin parámetros (requerido por EF Core) + factory estática `Crear(...)`.
- La factory valida y lanza `DomainException` si la regla se rompe (`DomainException` = regla de negocio violada, nunca error de programación).
- Cambios de estado únicamente mediante métodos verbo (`Aprobar`, `Desactivar`, `Pagar`, `Cerrar`...). Cada método actualiza `ModificadoEn = DateTime.UtcNow`.
- Sin borrado físico: `Desactivar` / `Anular` / `Reversar` (borrado lógico obligatorio para auditoría financiera).
- Colecciones hijas: expuestas como `IReadOnlyList<T>` y mapeadas con `OwnsMany` en EF Core, manipuladas exclusivamente a través de métodos en el agregado raíz.
- `AgregadoRaiz` se reserva para entidades que publican eventos de dominio (`RegistrarEvento`) o cruzan invariantes entre entidades hijas; en caso contrario, heredar de `EntidadBase`.

---

## 5. Dinero, Tipos de Valor y Precisión Financiera

- **Dinero**: Todo monto monetario se expresa en USD con `decimal` exacto, 2 decimales y redondeo explícito (`MidpointRounding.AwayFromZero`).
  - Validación repetida en cada factory: montos `> 0` y validación de escala decimal.
- **Enums**: Valores explícitos alineados al dominio del negocio (ej. `EstadoIdentificador : Activo = 200`), nunca cadenas mágicas ni enteros implícitos.
- **Records**: Uso de `sealed record` para DTOs, comandos, consultas y `DomainError`.
- **Fechas**: Fechas de operación del negocio con `DateOnly`; marcas temporales de auditoría del sistema con `DateTime.UtcNow` (nunca hora local).
- **Cadenas**: `Trim()` al recibir, `ToUpperInvariant()` en códigos y claves de catálogo, `null` si la cadena queda vacía.

---

## 6. Manejo de Resultados (Sin dependencias externas)

```csharp
public async Task<Resultado<Guid>> Handle(CrearCargo comando, CancellationToken ct)
{
    if (string.IsNullOrWhiteSpace(comando.UsuarioId))
        return DomainError.Invalid("El usuario es obligatorio.");
    
    try
    {
        // Ejecución de negocio...
        return cargo.Id;
    }
    catch (DomainException ex)
    {
        return DomainError.Invalid(ex.Message);
    }
}
```

- Todo handler de comando/consulta retorna `Resultado<T>`: `EsExitoso`, `Valor`, `Errores`.
- Códigos de error tipados con `DomainError`: `NotFound`, `Invalid`, `Conflict`, `BusinessRule`.
- Implementación propia de `Resultado<T>`: cero dependencias NuGet, mensajes claros en español de caja y códigos estables para la UI.

---

## 7. Validación de Entrada

La validación se orquesta en el handler en este orden estricto:
1. **Validación de formato y obligatoriedad**: Campos requeridos (`UsuarioId`), formatos de texto, rangos numéricos y enums con `Enum.TryParse`.
2. **Validación de existencia y conflictos de persistencia**: Chequeo contra repositorios (`ObtenerPorNombreAsync` → `Conflict`, inexistente → `NotFound`).
3. **Invariantes de dominio**: La entidad valida sus reglas internas en su factory/método y lanza `DomainException` si se viola alguna, la cual se captura y traduce a `DomainError`.

---

## 8. Mapeo Entidad → DTO

```csharp
internal static class CatalogosMapper
{
    public static Dtos.CargoDto ADto(Cargo c) => new(...);
}
```

- Un `XxxMapper` estático e `internal` por cada submódulo de Aplicación, con métodos puros `ADto`.
- DTOs definidos como `sealed record` con los datos estrictos que la interfaz de usuario necesita.
- Mapeos explícitos, auditables y sin generadores de código de terceros.

---

## 9. CQRS con MediatR

```text
SICAFIN.Application/<Modulo>/
  Comandos/CrearX.cs        -> sealed record CrearX(...) : IComando<Guid>;
  Consultas/ListarX.cs      -> sealed record ListarX(...) : IConsulta<IReadOnlyList<XDto>>;
  Handlers/CrearXHandler.cs -> internal sealed class ... : IManejadorComando<CrearX, Guid>;
  Dtos/XDtos.cs             -> sealed records solo lectura.
  XxxMapper.cs
```

- Comandos que mutan el estado deben incluir `UsuarioId` para auditoría obligatoria (`CreadoPor`).
- Un comando representa una intención de negocio explícita (`PagarCuota`, `AprobarCredito`, no `UpdateCredito`).
- Las consultas (`IConsulta<T>`) jamás mutan la base de datos.
- Handlers delgados: validan entrada, cargan datos, delegan al dominio y persisten mediante `IUnitOfWork` (un solo `GuardarCambiosAsync` por transacción).

---

## 10. Inyección de Dependencias y Fronteras

- **Puertos en Dominio**: `IClienteRepositorio`, `ICreditoRepositorio`, `ICifradorClaves`.
- **Puertos en Aplicación**: `IUnitOfWork`, `IServicioReportes`, `IServicioRespaldo`, `IFechaOperativa`.
- **Adaptadores en Infraestructura**: Implementan los puertos anteriores sin exponer tipos de EF Core ni de SQLite hacia afuera.
- **Ciclos de Vida de Servicios**:
  - `AddScoped`: Repositorios, `IUnitOfWork`, `IServicioRespaldo`, contextos de base de datos.
  - `AddSingleton`: Servicios sin estado (`ICifradorClaves`, `IServicioReportes`, `IFechaOperativa`).
- La capa de Aplicación no referencia Entity Framework Core ni bibliotecas de persistencia.

---

## 11. Seguridad y Auditoría

- **Cifrado de Claves**: PBKDF2-SHA256 con 100,000 iteraciones, salt criptográfico de 16 bytes (128 bits) y comparación en tiempo constante con `CryptographicOperations.FixedTimeEquals` para prevenir ataques de temporización (cumpliendo estándares OWASP).
- **Auditoría Transaccional**: Registro obligatorio de comandos en `AuditoriaComando` con usuario, fecha operativa, tipo de comando y parámetros.
- **Inmutabilidad Contable**: Los asientos contables con estado `Publicado` no pueden ser modificados ni eliminados a nivel de persistencia; su alteración exige un asiento de reverso.
- **Seguridad en Reposo**: La base de datos SQLite opera con `PRAGMA journal_mode=WAL;`. Próxima integración planificada: cifrado completo en disco mediante SQLCipher.

---

## 12. Logging Estructurado

- Los componentes de infraestructura (inicializadores, procesos por lote, respaldos y manejadores de error de persistencia) deben recibir e inyectar `ILogger<T>`.
- Prohibido `Console.WriteLine` o swallow de excepciones sin traza estructurada.

---

## 13. Estrategia de Pruebas Automáticas

- **Framework**: `xUnit 2.9.3` + `NSubstitute 6.2.0` para mocks.
- **Estructura**:
  - `SICAFIN.Tests/Domain`: Pruebas unitarias puras de factories e invariantes de negocio (montos, amortización francesa, estados, mora).
  - `SICAFIN.Tests/Application`: Pruebas de casos de uso con repositorios y `IUnitOfWork` mockeados.
  - `SICAFIN.Tests/Persistencia`: Pruebas de integración con SQLite en memoria (`DataSource=:memory:`), validando semillas, unicidad de índices y reglas de concurrencia.
- **Nomenclatura**: `Metodo_Condicion_ResultadoEsperado` en español técnico (ej. `Crear_MontoNegativo_LanzaExcepcion`).

---

## 14. Español de Caja, Siempre

- Todos los identificadores de dominio, comandos, eventos, métodos y tablas se nombran en **español del ámbito financiero cooperativo**: `TurnoCaja`, `PagarCuota`, `SaldoCapital`, `InteresMora`, `AsientoContable`.
- Mensajes de error claros y compresibles para cajeros y personal de cooperativa.
- Comentarios y documentación técnica enfocados en el **porqué** de la regla financiera y su trazabilidad regulatoria (SEPS / Fineract).

---

## 15. Convenciones de Git y Commits (Conventional Commits)

Todo commit en el repositorio SICAFIN debe seguir el estándar internacional **Conventional Commits (v1.0.0)** para garantizar trazabilidad, historial limpio y generación automatizada de changelogs.

### 15.1 Estructura Estándar
```text
<tipo>(<alcance>): <descripción concisa en imperativo/minúsculas>

[cuerpo opcional con viñetas explicando el qué y el porqué]
[referencias opcionales a issues o tareas]
```

### 15.2 Tipos Permitidos
| Tipo | Significado y Cuándo Usarlo | Ejemplo |
| :--- | :--- | :--- |
| **`feat`** | Nueva funcionalidad para el usuario o nuevo caso de uso/capacidad. | `feat(infra): SQLCipher encryption for SQLite database at rest` |
| **`fix`** | Corrección de un bug, error de cálculo o comportamiento inesperado. | `fix(infra): explicit Restrict, string enums, precision` |
| **`refactor`** | Reestructuración de código sin cambiar funcionalidad externa ni corregir bugs. | `refactor(infra): generic RepositorioBase, one class per file` |
| **`perf`** | Mejora de rendimiento, optimización de memoria o consultas a base de datos. | `perf(infra): notracking on read lists, split queries on wide aggregates` |
| **`docs`** | Modificaciones exclusivas en documentación (`README.md`, `docs/`, XML docs). | `docs: actualizar convenciones con C# 14, .NET 10 y paquetes NuGet` |
| **`test`** | Creación o ajuste de pruebas unitarias o de integración. | `test(domain): amortizacion francesa con redondeo AwayFromZero` |
| **`chore`** | Mantenimiento rutinario, orden de carpetas, dependencias o configuración interna. | `chore(infra): sync Add, fix Strategy comment, relocate seeds` |
| **`build`** | Cambios en el sistema de compilación, proyectos `.csproj`, paquetes o `global.json`. | `build: actualizar Microsoft.NET.Test.Sdk a 18.10.0` |
| **`style`** | Ajustes de formato, espaciado o limpieza de usings que no alteran la semántica. | `style: limpiar imports y aplicar file-scoped namespaces` |

### 15.3 Alcances (Scopes) Oficiales
El alcance identifica la capa o subsistema afectado (en minúsculas):
- **`domain`**: Reglas financieras, agregados, entidades, calculadoras.
- **`app`** / **`application`**: Casos de uso, comandos, consultas, DTOs, mappers, handlers.
- **`infra`** / **`infrastructure`**: Persistencia, EF Core, repositorios, SQLite, SQLCipher, seguridad, reportes.
- **`desktop`** / **`ui`**: Vistas Avalonia, ViewModels, assets, converters.
- **`tests`**: Proyectos de pruebas unitarias o de persistencia.
- **Combinados**: Si un cambio coordinado cruza capas, usar `+` (ej. `refactor(app+infra+desktop): report/respaldo behind interfaces`).

### 15.4 Las 5 Reglas de Oro para Commits en SICAFIN
1. **Compilación y Pruebas 100% en Verde**:
   **Prohibido** hacer commit con errores de build o con pruebas fallidas. Antes de cada commit, debe ejecutarse exitosamente:
   ```bash
   dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj
   ```
2. **Atomicidad y Cohesión**:
   Un commit = un propósito lógico concreto. No mezcles una refactorización de repositorios con un ajuste en la interfaz gráfica o cambios en documentación.
3. **Título Conciso (máximo 72 caracteres)**:
   - En modo imperativo / infinitivo (ej. `feat(infra): agregar...`, `fix(domain): corregir...`).
   - Todo en minúsculas después de los dos puntos.
   - **Sin punto final**.
4. **Cuerpo Explicativo con Viñetas**:
   Para commits significativos (fases arquitectónicas, corrección de bugs complejos o cambios de esquema EF Core), incluir un cuerpo separado por una línea en blanco con viñetas que expliquen:
   - **Qué** cambió técnicamente.
   - **Por qué** se tomó esa decisión o qué riesgo mitiga.
5. **Cero Archivos Residuales**:
   Verificar siempre `git status` antes de hacer commit. Prohibido incluir binarios generados (`bin/`, `obj/`), archivos de usuario del IDE (`.user`, `.DotSettings.user`), o bases de datos SQLite locales (`sicafin.db`).

