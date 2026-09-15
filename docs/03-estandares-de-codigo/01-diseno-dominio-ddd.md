# 03.1 — Diseño de Dominio Rico y DDD (Domain-Driven Design)

Este documento establece las directrices oficiales para la construcción del modelo de dominio en **`SICAFIN.Domain`**.

---

## 1. Paradigma de Dominio Rico (Anti-Modelo Anémico)

En SICAFIN queda estrictamente prohibido el uso de modelos de datos anémicos (clases que solo contienen propiedades con getters y setters públicos sin comportamiento).

### Reglas de Oro
- **El Dominio Protege sus Propias Invariantes**: Las reglas de negocio, límites de crédito, transiciones de estado y cálculos de mora deben residir dentro del agregado o en servicios de dominio puros.
- **Bordes Funcionales**: El dominio comunica violaciones de invariantes lanzando `DomainException`.
- **Cálculos Puros**: Servicios como `CalculadoraCredito` y `CalculadoraInteres` son funciones deterministas y sin dependencias externas.

---

## 2. Anatomía Canónica de una Raíz Agregada

Toda entidad de negocio que actúe como raíz agregada debe derivar de `AgregadoRaiz` y seguir esta estructura:

```csharp
namespace SICAFIN.Domain.Catalogos;

public sealed class Cargo : EntidadBase
{
    // 1. Propiedades con get público y set privado
    public string Nombre { get; private set; } = null!;
    public decimal Monto { get; private set; }
    public bool EsActivo { get; private set; }

    // 2. Constructor privado sin parámetros obligatorio para EF Core
    private Cargo() { }

    // 3. Constructor privado con parámetros
    private Cargo(Guid id, string nombre, decimal monto)
    {
        Id = id;
        Nombre = nombre.Trim();
        Monto = monto;
        EsActivo = true;
    }

    // 4. Método de Fábrica Estático (Factory Method)
    public static Cargo Crear(string nombre, decimal monto)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del cargo es obligatorio.", "CARGO_NOMBRE_REQUERIDO");

        if (monto <= 0m)
            throw new DomainException("El monto del cargo debe ser mayor a cero.", "CARGO_MONTO_INVALIDO");

        return new Cargo(Guid.CreateVersion7(), nombre, monto);
    }

    // 5. Métodos Verbo de Mutación de Negocio
    public void Desactivar()
    {
        if (!EsActivo) return;
        EsActivo = false;
        RegistrarModificacion();
    }
}
```

---

## 3. Encapsulación de Colecciones Hijas

Para impedir que agentes externos agreguen o eliminen elementos de una raíz agregada omitiendo sus reglas:

```csharp
public sealed class Credito : AgregadoRaiz
{
    // Lista de respaldo privada:
    private readonly List<CuotaCredito> _cuotas = [];

    // Colección pública de solo lectura:
    public IReadOnlyList<CuotaCredito> Cuotas => _cuotas.AsReadOnly();

    // Mutación controlada exclusivamente mediante método verbo:
    public void PagarCuota(int numeroCuota, decimal monto, DateOnly fechaPago)
    {
        var cuota = _cuotas.FirstOrDefault(c => c.Numero == numeroCuota)
            ?? throw new DomainException($"La cuota número {numeroCuota} no existe en este crédito.");

        cuota.AplicarPago(monto, fechaPago);
        AgregarEvento(new CreditoPagado(Id, numeroCuota, monto, fechaPago));
    }
}
```

---

## 4. Value Objects (Objetos de Valor)

Los objetos de valor representan conceptos que no poseen identidad propia y se definen exclusivamente por sus atributos:

### 4.1 Clase Base `ValueObject`
```csharp
public abstract class ValueObject
{
    protected abstract IEnumerable<object?> ObtenerPropiedades();

    public override bool Equals(object? obj)
    {
        if (obj is null || obj.GetType() != GetType())
            return false;

        var other = (ValueObject)obj;
        return ObtenerPropiedades().SequenceEqual(other.ObtenerPropiedades());
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var p in ObtenerPropiedades())
        {
            hash.Add(p);
        }
        return hash.ToHashCode();
    }

    public static bool operator ==(ValueObject? left, ValueObject? right) =>
        left?.Equals(right) ?? right is null;

    public static bool operator !=(ValueObject? left, ValueObject? right) => !(left == right);
}
```

### 4.2 El Value Object `Money`
Todo valor dinerario encapsula monto y moneda con redondeo reglamentario:

```csharp
public sealed class Money : ValueObject, IComparable<Money>
{
    public decimal Monto { get; }
    public string Moneda { get; }

    public Money(decimal monto, string moneda = "USD")
    {
        Monto = Math.Round(monto, 2, MidpointRounding.AwayFromZero);
        Moneda = moneda.ToUpperInvariant();
    }

    public static Money Zero(string moneda = "USD") => new(0m, moneda);

    public static Money operator +(Money left, Money right)
    {
        ValidarMismaMoneda(left, right);
        return new Money(left.Monto + right.Monto, left.Moneda);
    }
    ...
}
```

---

## 5. Eventos de Dominio (`IDominioEvento`)

Los eventos de dominio notifican a otras partes del sistema sobre hechos consumados e inmutables:

```csharp
namespace SICAFIN.Domain.Clientes.Eventos;

public sealed record ClienteRegistrado(
    Guid ClienteId,
    string NumeroCliente,
    string Identificacion) : IDominioEvento
{
    public Guid Id { get; } = Guid.CreateVersion7();
    public DateTime OcurridoEn { get; } = DateTime.UtcNow;
}
```

El agregado acumula los eventos invocando `protected void AgregarEvento(IDominioEvento evento)`. La infraestructura los despacha al confirmar la transacción en `UnitOfWork`.
