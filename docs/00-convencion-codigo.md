# 00 — Convención de código SICAFIN

Cómo se escribe cada capa, sin excepciones. Si el diagrama de arquitectura
dice otra librería, manda este documento (el diagrama es aspiracional).

## 1. Paradigma

- **Dominio: POO rica.** Agregados sellados con invariantes adentro.
  Nada de entidades anémicas (clases solo con datos y lógica en servicios).
- **Bordes funcionales:** `Resultado<T>` explícito en vez de excepciones
  para reglas de negocio; `Nullable enable`, nada de nulls sorpresa;
  `Map/MapAsync` para transformar sin `if` anidados.
- **Cálculos puros aislados:** `Calculadora*` sin estado, sin BD, testeables.

## 2. Gets, sets y métodos (dominio)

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

- `get` público + `set` privado (`protected` en `EntidadBase` para que las
  derivadas lo usen). **Prohibido `set` público.**
- Constructor privado sin parámetros (EF) + factory estática `Crear(...)`.
- La factory valida y lanza `DomainException` si la regla se rompe.
  (`DomainException` = regla de negocio violada, nunca error de programación.)
- Cambios de estado solo por métodos verbo (`Aprobar`, `Desactivar`,
  `Pagar`, `Cerrar`...). Cada método deja `ModificadoEn = UtcNow`.
  La auditoría de actor usa `EstablecerCreadoPor/ModificadoPor` y
  `RegistrarCreacion/Modificacion` (la pone infraestructura).
- Sin borrado físico: `Desactivar` / `Anular` / `Reversar` (borrado lógico).
- Colecciones hijas: `IReadOnlyList` + `OwnsMany` en EF, se manipulan
  solo desde el agregado padre.
- Agregado raíz (`AgregadoRaiz`) solo si publica eventos o cruza
  invariantes entre hijos; si no, `EntidadBase` basta.

## 3. Value objects, enums y dinero

- `Money`: todo monto en USD, 2 decimales, redondeo explícito.
  Validación repetida en cada factory: `> 0` y `Round(x,2) == x`.
- Enums con valores explícitos alineados al negocio
  (ej. `EstadoIdentificador : Activo = 200`), nunca `m_code` genérico.
- `record` para DTOs, comandos, consultas y `DomainError`.
- Fechas operativas `DateOnly`; auditoría `DateTime.UtcNow` (nunca hora local).
- Texto: `Trim()` al entrar, `ToUpperInvariant()` en claves, `null` si vacío.

## 4. Resultado explícito (equivale al "FluentResults" del diagrama)

```csharp
public async Task<Resultado<Guid>> Handle(CrearCargo comando, CancellationToken ct)
{
    if (string.IsNullOrWhiteSpace(comando.UsuarioId))
        return DomainError.Invalid("El usuario es obligatorio."); // regla de entrada
    ...
    catch (DomainException ex)
    {
        return DomainError.Invalid(ex.Message); // regla de dominio -> error tipado
    }
}
```

- Todo handler devuelve `Resultado<T>`: `EsExitoso` / `Valor` / `Errores`.
- `DomainError`: `NotFound` / `Invalid` / `Conflict` / `BusinessRule`.
- No se usa la librería FluentResults: `Resultado<T>` propio, cero
  dependencias, mensajes en español, códigos estables para la UI.

## 5. Validación de entrada (sin FluentValidation)

La validación vive en el handler, en este orden:

1. Campos obligatorios y formatos (`UsuarioId`, enums por `TryParse`,
   rangos, `Trim`).
2. Existencia y conflictos contra repositorio (`ObtenerPorNombreAsync`
   → `Conflict`, inexistente → `NotFound`).
3. Regla de dominio (la entidad lanza `DomainException` → se convierte).

Motivo: las reglas necesitan repositorio y español de caja; una librería
de validadores añade paquete sin quitar código.

## 6. Mapeo entidad → DTO (sin Mapperly)

```csharp
internal static class CatalogosMapper
{
    public static Dtos.CargoDto ADto(Cargo c) => new(...);
}
```

- Un `XxxMapper` estático e `internal` por módulo, método `ADto`.
- DTOs `sealed record` con los campos que la pantalla necesita, nada más.
- Motivo: explícito, auditable, sin paquete NuGet ni código generado.

## 7. CQRS con MediatR

```text
Application/<Modulo>/
  Comandos/CrearX.cs        -> sealed record CrearX(...) : IComando<Guid>;
  Consultas/ListarX.cs      -> sealed record ListarX(...) : IConsulta<IReadOnlyList<XDto>>;
  Handlers/CrearXHandler.cs -> internal sealed ... : IManejadorComando<CrearX, Guid>;
  Dtos/XDtos.cs             -> sealed records solo lectura.
  XxxMapper.cs
```

- Comandos que mutan llevan `UsuarioId` (auditoría `CreadoPor`).
- Un comando = una intención de negocio (`PagarCuota`, no `UpdateCredito`).
- Consultas nunca mutan. Handlers delgados: validan, cargan, delegan
  al dominio, guardan con `IUnitOfWork` (un `GuardarCambiosAsync` por caso).

## 8. Inyección y separación

- Puertos en Dominio (`IClienteRepositorio`), adaptadores en Infraestructura.
- `AddScoped` repositorios y `IUnitOfWork`; singletons solo sin estado
  (`ICifradorClaves`, `IFechaOperativa`).
- Application no referencia EF; Infraestructura registra MediatR
  (`RegisterServicesFromAssemblyContaining<IUnitOfWork>`).
- Reglas transversales con servicios de dominio (`Ventanilla`,
  `Contabilizador`), no lógica regada en handlers.

## 9. Persistencia EF Core + SQLite

- Configuración en `OnModelCreating` (inline por entidad, estilo actual).
- Enums como `string` (`HasConversion<string>()` + `HasMaxLength`).
- Dinero `HasPrecision(19,2)`; textos con `HasMaxLength`; UNIQUE con
  `HasIndex(...).IsUnique()` (nombres, códigos, documento, número cuenta).
- Hijos `OwnsMany`; FKs con índice; nada de lazy loading.
- Seeds idempotentes (`AnyAsync` antes de `Add`) en `Seed*`,
  llamados desde `InicializadorBaseDatos` (que usa `EnsureCreated`).
- SQLite mono-archivo; `Guid` v7 como PK (`Guid.CreateVersion7()`).

## 10. Tests (xUnit + NSubstitute + EF InMemory/SQLite)

- `Tests/Domain`: factories e invariantes (`CrearX_MontoCero_Lanza`).
- `Tests/Application`: handlers con repos mockeados, UoW mockeado.
- `Tests/Persistencia`: SQLite en memoria, seeds y UNIQUE reales.
- Nombres `Metodo_Condicion_ResultadoEsperado`; español de caja.

## 11. Desviaciones asumidas del diagrama

| Diagrama | Realidad | Motivo |
|---|---|---|
| MediatR 12.5 | MediatR 14.2 | versión vigente al construir |
| FluentValidation | validación manual en handler | §5 |
| Mapperly | mappers estáticos | §6 |
| FluentResults (lib) | `Resultado<T>` propio | §4 |
| BCrypt | PBKDF2-SHA256 100k | BCL sin paquete nativo |
| JWT local | sesión local sin token | desktop mono-instalación |
| SQLCipher / Serilog / LiveCharts2 | pendientes | no implementados aún |
| QuestPDF / ClosedXML | implementados | reportes PDF/XLSX en uso |
| CalculadoraAlemana | no existe | solo francesa |

## 12. Español de caja, siempre

Nombres de dominio en español (`TurnoCaja`, `PagarCuota`, `Monto`),
mensajes de error que una cajera entiende, comentarios que explican
el porqué operativo (Fineract/origen entre paréntesis si ayuda).
