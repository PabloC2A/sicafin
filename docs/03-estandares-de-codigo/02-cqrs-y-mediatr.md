# 03.2 — Patrón CQRS con MediatR y Mapeos con Riok.Mapperly

Este documento establece las directrices para la implementación del patrón **CQRS (Command Query Responsibility Segregation)**, el diseño de contratos, manejadores y transformaciones de datos en **`SICAFIN.Application`**.

---

## 1. Segregación CQRS

SICAFIN separa estrictamente las operaciones que alteran el estado del sistema de aquellas que únicamente leen información:

```text
┌────────────────────────────────────────────────────────┐
│                        CLIENTE / UI                    │
└──────────────┬───────────────────────────┬─────────────┘
               │ Envía Comando             │ Envía Consulta
               ▼                           ▼
┌──────────────────────────────┐ ┌──────────────────────────────┐
│        WRITE MODEL           │ │         READ MODEL           │
│   Comandos (IComando<T>)     │ │   Consultas (IConsulta<T>)   │
│   ValidationBehavior         │ │   .AsNoTracking()            │
│   AuditLoggingBehavior       │ │   Proyección Directa a DTO   │
│   Agregados Ricos            │ │   Alto Rendimiento           │
│   UnitOfWork & Repositorios  │ │   Cero ChangeTracker         │
└──────────────────────────────┘ └──────────────────────────────┘
```

---

## 2. Contratos Tipados: Comandos y Consultas

Tanto comandos como consultas se declaran como `public sealed record` inmutables:

### 2.1 Comandos de Mutación
Implementan `IComando<TResultado>`:
```csharp
namespace SICAFIN.Application.Creditos.Comandos;

public sealed record DesembolsarCredito(
    Guid CreditoId,
    Guid CajaId,
    Guid TurnoCajaId,
    string UsuarioId,
    DateOnly FechaDesembolso) : IComando<Guid>;
```

### 2.2 Consultas de Lectura
Implementan `IConsulta<TResultado>`:
```csharp
namespace SICAFIN.Application.Creditos.Consultas;

public sealed record ObtenerTablaAmortizacion(Guid CreditoId) 
    : IConsulta<IReadOnlyList<CuotaCreditoDto>>;
```

---

## 3. Handlers Delgados e Inmutables

Los manejadores (`Handlers`) orquestan el caso de uso sin implementar reglas de cálculo matemático ni usurpar la lógica interna del dominio:

```csharp
namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class DesembolsarCreditoHandler(
    ICreditoRepositorio creditos,
    ITurnoCajaRepositorio turnos,
    IUnitOfWork uow) : IRequestHandler<DesembolsarCredito, Resultado<Guid>>
{
    public async Task<Resultado<Guid>> Handle(DesembolsarCredito comando, CancellationToken ct)
    {
        // 1. Carga de raíces agregadas
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        var turno = await turnos.ObtenerPorIdAsync(comando.TurnoCajaId, ct);
        if (turno is null)
            return DomainError.NotFound("Turno de Caja", comando.TurnoCajaId);

        // 2. Invocación de métodos verbo del dominio
        credito.Desembolsar(comando.FechaDesembolso, comando.UsuarioId);
        turno.RegistrarEgreso(credito.MontoAprobado, $"Desembolso crédito {credito.NumeroCredito}");

        // 3. Confirmación atómica y despacho de eventos de dominio
        await uow.SaveChangesAsync(ct);

        return Resultado<Guid>.Exitoso(credito.Id);
    }
}
```

---

## 4. Pipeline Behaviors de MediatR

Los servicios transversales se ejecutan de manera transparente en el orden registrado:

```csharp
services.AddMediatR(cfg => {
    cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
    cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
});
```

1. **`ValidationBehavior<TRequest, TResponse>`**:
   Ejecuta todos los validadores de `FluentValidation` registrados para el comando. Si existe algún fallo de validación, aborta la ejecución antes de invocar el handler y retorna `Resultado<T>.Fallido(...)`.
2. **`AuditLoggingBehavior<TRequest, TResponse>`**:
   Inspecciona la ejecución de comandos. Al completarse exitosamente o fallar, crea y persiste un registro en `AuditoriaComando` con la información del actor, comando, payload JSON y resultado.

---

## 5. Mapeo Entidad a DTO con Riok.Mapperly

Para proyecciones de alto rendimiento sin sobrecarga de reflexión en tiempo de ejecución:

- Se utiliza **Riok.Mapperly** mediante Source Generators en tiempo de compilación (`[Mapper]`).
- Los mapeadores se declaran como `internal static partial class XxxMapper`.

```csharp
using Riok.Mapperly.Abstractions;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes.Mapeos;

[Mapper]
internal static partial class ClienteMapper
{
    public static partial ClienteDto AClienteDto(Cliente cliente);
    public static partial IReadOnlyList<ClienteDto> AListaClienteDto(IEnumerable<Cliente> clientes);
}
```
