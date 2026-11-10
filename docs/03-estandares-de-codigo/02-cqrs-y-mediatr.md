# 03.2 — Patrón CQRS con MediatR y Mapeadores Estáticos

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
│   AuditLoggingBehavior       │ │   .AsNoTracking()            │
│   AutorizacionBehavior (RBAC)│ │   Proyecciones DTO Tipadas   │
│   ValidationBehavior         │ │   Alto Rendimiento           │
│   Agregados Ricos            │ │   Cero ChangeTracker         │
│   UnitOfWork & Repositorios  │ │   Mappers Estáticos Directos │
└──────────────────────────────┘ └──────────────────────────────┘
```

---

## 2. Contratos Tipados: Comandos y Consultas

Tanto comandos como consultas se declaran como `public sealed record` inmutables:

### 2.1 Comandos de Mutación
Implementan `IComando<TResultado>` y declaran explícitamente sus permisos requeridos mediante atributos:
```csharp
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Creditos.Comandos;

[RequierePermiso(Permisos.CreditosDesembolsar)]
public sealed record DesembolsarCredito(
    Guid CreditoId,
    Guid MedioPagoId,
    string UsuarioId,
    Guid? TurnoId = null) : IComando<Guid>;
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
    IMedioPagoRepositorio medios,
    ITurnoCajaRepositorio turnos,
    IAsientoRepositorio asientos,
    ICuentaContableRepositorio planCuentas,
    IPeriodoRepositorio periodos,
    IMapeoRolCreditoRepositorio roles,
    IUnitOfWork unitOfWork,
    IFechaOperativa fecha,
    ICierreContableRepositorio? cierres = null)
    : IManejadorComando<DesembolsarCredito, Guid>
{
    public async Task<Resultado<Guid>> Handle(DesembolsarCredito comando, CancellationToken ct)
    {
        // 1. Carga del agregado
        var credito = await creditos.ObtenerPorIdAsync(comando.CreditoId, ct);
        if (credito is null)
            return DomainError.NotFound("Crédito", comando.CreditoId);

        // 2. Resolución de ventanilla y caja
        var ventanilla = await Ventanilla.ResolverAsync(medios, turnos, comando.MedioPagoId, comando.TurnoId, comando.UsuarioId, ct);
        if (!ventanilla.EsExitoso)
            return Resultado<Guid>.Fallido(ventanilla.Errores);
        var (medio, turno) = ventanilla.Valor;

        try
        {
            // 3. Mutación en el dominio
            credito.Desembolsar(comando.UsuarioId.Trim(), fecha.Hoy, medio.Id, turno?.Id);
            credito.EstablecerModificadoPor(comando.UsuarioId.Trim());
            creditos.Actualizar(credito);

            turno?.RegistrarMovimiento(TipoMovimientoCaja.Salida, credito.MontoAprobado,
                comando.UsuarioId.Trim(), $"Desembolso {credito.NumeroCredito}");
            if (turno is not null)
                turnos.Actualizar(turno);

            // 4. Asiento contable automático: cada lado sale del rol de crédito del producto
            var contabilizado = await ContabilizadorDeCartera.AsentarAsync(
                new(asientos, planCuentas, periodos, roles, cierres), credito.SucursalId, credito.ProductoCreditoId,
                medio.Id, ContabilizadorDeCartera.Desembolso(credito.MontoAprobado),
                $"Desembolso {credito.NumeroCredito}",
                comando.UsuarioId.Trim(), credito.Id, ContabilizadorDeCartera.OrigenDesembolso, fecha.Hoy, ct);
            if (!contabilizado.EsExitoso)
                return Resultado<Guid>.Fallido(contabilizado.Errores);

            // 5. Confirmación transaccional y despacho de eventos
            await unitOfWork.GuardarCambiosAsync(ct);

            return credito.Id;
        }
        catch (DomainException ex)
        {
            return DomainError.BusinessRule(ex.Message);
        }
    }
}
```

---

## 4. Pipeline Behaviors de MediatR

Los servicios transversales se ejecutan de manera transparente en el orden registrado en `SICAFIN.Infrastructure.DependencyInjection`:

```csharp
services.AddMediatR(cfg => {
    cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
    // Orden estricto de intercepción:
    cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(AutorizacionBehavior<,>));
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});
```

1. **`AuditLoggingBehavior<TRequest, TResponse>`**:
   Inspecciona la ejecución de comandos. Al completarse exitosamente o fallar (incluso ante rechazos de autorización), crea y persiste un registro en `AuditoriaComando` con la información del actor, comando, trama JSON, fecha operativa y resultado.
2. **`AutorizacionBehavior<TRequest, TResponse>`**:
   Evalúa si el usuario autenticado posee el permiso requerido (`[RequierePermiso]`) o si el comando es de acceso libre (`[PermitirAnonimo]`). Valida anti-suplantación comparando el actor declarado en el request con la sesión activa.
3. **`ValidationBehavior<TRequest, TResponse>`**:
   Ejecuta todos los validadores de `FluentValidation` registrados para el comando. Si existe algún fallo de validación, aborta la ejecución antes de invocar el handler y retorna `Resultado<T>.Fallido(...)`.

---

## 5. Mapeo Entidad a DTO con Mappers Estáticos Tipados

Para maximizar el rendimiento y evitar la sobrecarga de reflexión o librerías externas opacas:

- Se utilizan **clases de mapeo estáticas manuales** (`internal static class XxxMapper`) ubicadas en la capa de Aplicación de cada módulo.
- Métodos puros `ADto(Entidad e)` que mapean uno a uno los campos primitivos y proyectan colecciones secundarias.

```csharp
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Application.Clientes;

internal static class ClienteMapper
{
    public static Dtos.ClienteDto ADto(Cliente cliente) => new(
        cliente.Id,
        cliente.NumeroCliente,
        cliente.NumeroDocumento,
        cliente.TipoDocumento.ToString(),
        cliente.Nombres,
        cliente.Apellidos,
        cliente.NombreCompleto,
        cliente.FechaNacimiento,
        cliente.Genero?.ToString(),
        cliente.Estado.ToString(),
        cliente.Direccion?.Calle,
        cliente.Direccion?.Numero,
        cliente.Direccion?.Ciudad,
        cliente.Direccion?.Provincia,
        cliente.Telefono,
        cliente.Email,
        cliente.Celular,
        cliente.SucursalId,
        cliente.OficialId,
        cliente.FechaIngreso,
        cliente.Observaciones,
        cliente.FechaAprobacion,
        cliente.AprobadoPorUsuarioId,
        cliente.FechaRechazo,
        cliente.RechazadoPorUsuarioId,
        cliente.MotivoRechazo,
        cliente.FechaCierre,
        cliente.CerradoPorUsuarioId,
        cliente.MotivoCierre,
        cliente.HistorialEstados.Select(ADto).ToList().AsReadOnly(),
        cliente.Identificadores.Select(ADto).ToList().AsReadOnly(),
        cliente.Direcciones.Select(ADto).ToList().AsReadOnly(),
        cliente.Familiares.Select(ADto).ToList().AsReadOnly(),
        cliente.CreadoEn);
}
```
