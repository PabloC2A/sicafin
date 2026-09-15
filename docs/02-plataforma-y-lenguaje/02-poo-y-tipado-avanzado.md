# 02.2 — Programación Orientada a Objetos y Tipado Avanzado en C# 14

Este documento establece las normas de modelado orientado a objetos, tipado estricto, inmutabilidad y polimorfismo para la arquitectura de **SICAFIN**.

---

## 1. Clases, Encapsulamiento y Modificadores de Acceso

### 1.1 Modificadores de Acceso
- `public`: Accesible desde cualquier ensamblado. Reservado para contratos del dominio, agregados de negocio y DTOs públicos.
- `internal`: Accesible exclusivamente dentro del mismo ensamblado (`SICAFIN.Application`, `SICAFIN.Infrastructure`, etc.). **Es el nivel de visibilidad predeterminado en SICAFIN** para handlers, repositorios, configuraciones de EF y validadores.
- `private`: Accesible únicamente dentro del cuerpo del tipo.
- `protected`: Accesible dentro de la clase y clases derivadas (`EntidadBase`).

### 1.2 Constructores Primarios (Primary Constructors)
Constituyen la convención oficial en SICAFIN para la inyección de dependencias en clases y servicios:

```csharp
internal sealed class AperturarCuentaHandler(
    ICuentaAhorroRepositorio cuentas,
    IUnitOfWork unitOfWork,
    IFechaOperativa fechaOperativa) : IManejadorComando<AperturarCuenta, Guid>
{
    public async Task<Resultado<Guid>> Handle(AperturarCuenta comando, CancellationToken ct)
    {
        var fecha = fechaOperativa.Hoy;
        ...
    }
}
```

### 1.3 Regla del Modificador `sealed`
Todas las clases que no actúen explícitamente como clases base abstractas deben marcarse obligatoriamente como `sealed`. Esto previene la herencia no intencionada y permite al compilador JIT de .NET 10 aplicar optimizaciones agresivas de devirtualización (*inlining* y eliminación de tablas vtable).

---

## 2. Records, Tuplas y Tipos Inmutables

### 2.1 Records (`record class` / `record struct`)
Los records proveen igualdad por valor estructural, representación concisa y mutación no destructiva mediante la palabra clave `with`. Se usan obligatoriamente para:
- Todos los Comandos CQRS (`public sealed record MiComando(...) : IComando<T>`).
- Todas las Consultas CQRS (`public sealed record MiConsulta(...) : IConsulta<T>`).
- Todos los Eventos de Dominio (`public sealed record MiEvento(...) : IDominioEvento`).
- DTOs de salida proyectados en la capa de Aplicación.

```csharp
public sealed record SolicitudCreditoDto(Guid ClienteId, decimal Monto, int PlazoMeses);

// Mutación no destructiva:
var original = new SolicitudCreditoDto(clienteId, 5000m, 12);
var modificada = original with { PlazoMeses = 24 }; // Crea nueva instancia preservando ClienteId y Monto
```

### 2.2 Tuplas de Valor (`ValueTuple`)
Estructuras ligeras en stack para retornos múltiples sin crear clases intermedias:
```csharp
public (decimal Capital, decimal Interes, decimal Seguro) DesglosarCuota(decimal cuotaTotal) =>
    (cuotaTotal * 0.70m, cuotaTotal * 0.25m, cuotaTotal * 0.05m);

// Desconstrucción posicional:
var (capital, interes, seguro) = DesglosarCuota(250.00m);
```

---

## 3. Interfaces y Abstracciones

### 3.1 Contratos Desacoplados
Las interfaces definen el comportamiento exigido por el Dominio sin atarse a implementaciones:
```csharp
public interface ITransaccionFinanciera
{
    decimal Monto { get; }
    DateTimeOffset FechaOperacion { get; }

    // Default Interface Method (DIM):
    bool EsReversible => DateTimeOffset.UtcNow - FechaOperacion < TimeSpan.FromHours(24);
}
```

### 3.2 Implementación Explícita de Interfaces
Permite resolver colisiones de nombres o esconder métodos de infraestructura de la API pública del objeto:
```csharp
public sealed class RecursoAuditable : IAuditable, IVersionable
{
    void IAuditable.RegistrarAuditoria() { ... }
    void IVersionable.IncrementarVersion() { ... }
}
```

---

## 4. Tipos Genéricos y Varianza

### 4.1 Restricciones de Tipo Genérico
```csharp
public interface IRepositorio<TEntity> where TEntity : EntidadBase, new()
{
    Task<TEntity?> ObtenerPorIdAsync(Guid id, CancellationToken ct);
    Task AgregarAsync(TEntity entidad, CancellationToken ct);
}
```

### 4.2 Covarianza (`out`) y Contravarianza (`in`)
- **Covarianza (`out T`)**: Permite retornar un tipo más derivado. Solo permitida en posiciones de salida (lectura):
  ```csharp
  public interface IProductor<out T> { T Obtener(); }
  ```
- **Contravarianza (`in T`)**: Permite recibir un tipo menos derivado. Solo permitida en posiciones de entrada (consumo):
  ```csharp
  public interface IConsumidor<in T> { void Procesar(T item); }
  ```

---

## 5. Delegados, Lambdas y Method Group Conversion

### 5.1 Method Group Conversion
Preferir el paso directo de grupos de métodos sobre lambdas ceremoniales:
```csharp
// CORRECTO:
var nombres = clientes.Select(ClienteMapper.AObtenerNombre);

// EVITAR (innecesario):
var nombres = clientes.Select(c => ClienteMapper.AObtenerNombre(c));
```

---

## 6. Tipos de Referencia Anulables (NRT) y Null Safety

Con `<Nullable>enable</Nullable>` activo globalmente:
- **T?**: Indica que la referencia puede ser legítimamente nula.
- **T**: Referencia garantizada como no nula por el compilador.
- **Null-forgiving operator (`!`)**: Solo permitido para inicialización tardía en EF Core (`public string Nombre { get; private set; } = null!;`) o tras validaciones tempranas donde el analizador no infiere nulabilidad.
