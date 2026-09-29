# 01.1 — Principios Universales y Patrones Oficiales de Diseño

Este documento establece las directrices de ingeniería de software, principios universales y el catálogo de patrones de diseño aplicados en **SICAFIN**.

---

## 1. Principios Universales de Diseño

### KISS (Keep It Simple, Stupid)
- **Evitar la sobre-ingeniería**: No introducir especificaciones genéricas complejas, dynamic proxying ni metaprogramación opaca cuando una función pura, un método en el agregado o una consulta directa resuelven el caso de uso con claridad.
- **Lógica lineal y plana**: Favorecer cláusulas de guarda (*fail-fast*) al inicio de los métodos en lugar de múltiples niveles de anidamiento condicional (*Arrow Anti-Pattern*).
- **Nombres explícitos**: Utilizar identificadores autodescriptivos alineados con el vocabulario financiero ecuatoriano (`PagarCuota`, `CalcularInteresMora`, `AprobarCredito`), evitando abreviaturas crípticas.

### DRY (Don't Repeat Yourself)
- **En Repositorios**: Persistencia base compartida en `RepositorioBase<T>` para operaciones CRUD elementales (`ObtenerPorIdAsync`, `AgregarAsync`, `Actualizar`), evitando duplicar código de acceso básico a datos.
- **En Consultas Relacionales**: Centralizar los `.Include(...)` de navegación del agregado dentro del repositorio de dominio para no fragmentar joins a lo largo de los handlers.
- **En Generación de Secuencias**: Delegar en `ISecuenciaNumeroCliente` y servicios centralizados de correlativos atómicos (`CLI-01-000042`), impidiendo la generación manual dispersa.

### SOLID
- **S — Responsabilidad Única (Single Responsibility Principle)**:
  Cada clase, handler o entidad tiene una única razón para cambiar. Los handlers de aplicación están enfocados en un único caso de uso; los repositorios son específicos por agregado.
- **O — Abierto / Cerrado (Open/Closed Principle)**:
  El sistema se amplía mediante la adición de nuevos comandos, consultas, comportamientos de pipeline y exportadores sin modificar el código preexistente probado.
- **L — Sustitución de Liskov (Liskov Substitution Principle)**:
  Todas las entidades derivadas de `EntidadBase` y `AgregadoRaiz` respetan estrictamente los contratos de identidad y eventos sin alterar el comportamiento esperado del polimorfismo.
- **I — Segregación de Interfaces (Interface Segregation Principle)**:
  Interfaces pequeñas, atómicas y cohesivas (`IClienteRepositorio`, `ICreditoRepositorio`, `ICifradorClaves`, `IFechaOperativa`) en lugar de contratos monolíticos "Dios".
- **D — Inversión de Dependencias (Dependency Inversion Principle)**:
  Las capas internas de Dominio y Aplicación definen abstracciones (interfaces). La capa de Infraestructura implementa dichas abstracciones. Los módulos de alto nivel nunca dependen de módulos de bajo nivel.

### Composition over Inheritance (Composición sobre Herencia)
- Los agregados ricos modelan conceptos dependientes mediante **Value Objects** inmutables y relaciones hijas propias (`OwnsOne`, `OwnsMany` en EF Core): `Direccion`, `Cuotas`, `HistorialEstados`, `Garantes`, `Abonos`.
- Se evita la herencia de entidades de negocio profundas; la herencia se reserva exclusivamente para las abstracciones estructurales base del dominio (`EntidadBase`, `AgregadoRaiz`, `ValueObject`).

---

## 2. Patrones de Diseño Oficiales

### 2.1 Patrones Creacionales

1. **Factory Method (Métodos de Fábrica Estáticos)**:
   - Todas las entidades y agregados de dominio cuentan con constructores privados sin parámetros (destinados a la hidratación por EF Core) y métodos estáticos de fábrica `Crear(...)`, `Abrir(...)`, `Registrar(...)` o `Solicitar(...)`.
   - La fábrica es la responsable exclusiva de validar las invariantes del negocio y lanzar `DomainException` si alguna precondición se incumple antes de construir el objeto.
2. **IDesignTimeDbContextFactory**:
   - Fábrica desacoplada para la instanciación de `SicafinDbContext` durante migraciones CLI (`dotnet ef migrations`), separando la herramienta de desarrollo del arranque de la UI.
3. **Builder**:
   - Construcción declarativa fluida de documentos y tablas contables en QuestPDF y configuración fluida de entidades en EF Core mediante `EntityTypeBuilder<T>`.

### 2.2 Patrones Estructurales

1. **Adapter**:
   - Las clases de repositorio en `SICAFIN.Infrastructure.Persistence` adaptan las capacidades de EF Core y LINQ a los contratos de repositorio definidos en `SICAFIN.Domain`.
2. **Facade**:
   - `UnitOfWork` actúa como una fachada que coordina la persistencia atómica en la base de datos y la publicación de eventos de dominio acumulados en las raíces agregadas.

### 2.3 Patrones de Comportamiento

1. **Mediator & Pipeline**:
   - **MediatR** desacopla completamente el emisor de una acción (UI/ViewModel) de su receptor (Handler).
   - Los **Pipeline Behaviors** transversales interceptan la ejecución en un orden estricto y determinista:
     1. `AuditLoggingBehavior`: Registra la trama, actor, fecha operativa y resultado (incluidos accesos denegados).
     2. `AutorizacionBehavior`: Verifica la autenticación activa, evalúa el permiso `[RequierePermiso]` y previene suplantación de identidad (`UsuarioId`/`EjecutadoPor`).
     3. `ValidationBehavior`: Ejecuta las validaciones declarativas de `FluentValidation` antes de alcanzar el handler.
2. **CQRS (Command Query Responsibility Segregation)**:
   - **Write Model (Comandos)**: Cargan el agregado completo desde repositorios para proteger invariantes y persistir mutaciones. Retornan `Resultado<T>`.
   - **Read Model (Consultas)**: Consultas directas proyectadas con `.AsNoTracking()` hacia DTOs inmutables (`sealed record`) mediante clases de mapeo estáticas (`XxxMapper`) o proyecciones LINQ directas, maximizando el rendimiento sin sobrecargar el `ChangeTracker`.
3. **Domain Events (Eventos de Dominio)**:
   - Todo cambio significativo en el estado del negocio emite un evento inmutable (`public sealed record ... : IDominioEvento`).
   - Los agregados acumulan eventos en memoria (`_eventos`) y la infraestructura los despacha al confirmar la transacción.
4. **Repository Pattern (Repositorio)**:
   - Abstracción que simula una colección en memoria para la recuperación y almacenamiento de agregados completos.
5. **Unit of Work (Unidad de Trabajo)**:
   - Garantiza que todas las modificaciones sobre múltiples agregados se confirmen en una única transacción atómica de base de datos.
6. **Composition Root & Scope Ownership (F8)**:
   - Un único `ServiceProvider` se construye en `DependencyInjectionConfigurator` (invocado por `Bootstrapper`/`Program`). `App.axaml.cs` no construye contenedores: consume el puente temporal `App.Servicios` solo durante el lifetime de escritorio.
   - **Ownership de scopes**: `Program` es dueño de `BootstrapResult`; `RootNavigator` es dueño de `LoginScope` y `SessionScope` (`IDisposable` idempotente, suscrito a `Window.Closed`); `NavigationStore` es Scoped por sesión y se limpia con `Clear()` en logout.
   - **Cadena de disposición**: en logout `Clear → SesionActual.Cerrar → SessionScope.Dispose → ShowLogin`; en shutdown `App.RestablecerServicios → BootstrapResult.Dispose` (orden determinista: contenedor → logger → configuration).
   - **Anti-Service-Locator (§6.2 del contrato F0)**: ViewModels y Shell reciben sus dependencias por ctor DI; la resolución imperativa (`GetRequiredService`) solo está permitida en los tipos del allowlist de fitness (`DependencyInjectionConfigurator`, `Bootstrapper`, `ScopeViewModelFactory`, `RootNavigator`, `Program`, `App`).
