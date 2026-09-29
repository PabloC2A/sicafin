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

## 3. Encapsulación de Colecciones Hijas y Cascada de Imputación

Para impedir que agentes externos agreguen o alteren elementos de una raíz agregada omitiendo sus reglas, las colecciones internas se mantienen privadas y se mutan exclusivamente mediante métodos de negocio:

```csharp
namespace SICAFIN.Domain.Creditos;

public sealed class Credito : AgregadoRaiz
{
    // Listas de respaldo privadas:
    private readonly List<CuotaCredito> _cuotas = [];
    private readonly List<TransaccionCredito> _transacciones = [];
    private readonly List<CargoCredito> _cargos = [];

    // Colecciones públicas de solo lectura:
    public IReadOnlyList<CuotaCredito> Cuotas => _cuotas.AsReadOnly();
    public IReadOnlyList<TransaccionCredito> Transacciones => _transacciones.AsReadOnly();
    public IReadOnlyList<CargoCredito> Cargos => _cargos.AsReadOnly();

    /// <summary>
    /// Imputación en cascada según normativa SEPS: mora → cargos → interés → capital.
    /// Si el crédito queda completamente saldado, emite CreditoPagado.
    /// </summary>
    public (decimal ACapital, decimal AInteres, decimal AMora, decimal ACargo, decimal Sobrepago) AplicarPagoConCargos(
        decimal monto,
        DateOnly fechaPago,
        Guid medioPagoId,
        string usuarioId,
        bool permiteExcedente = false,
        Guid? turnoId = null,
        string? referencia = null,
        string? banco = null)
    {
        if (Estado != EstadoCredito.Activo)
            throw new DomainException("Solo se pagan cuotas de créditos activos.");
        if (monto <= 0)
            throw new DomainException("El pago debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El pago admite máximo 2 decimales (USD).");

        var adeudado = TotalAdeudado(fechaPago);
        if (monto > adeudado && !permiteExcedente)
            throw new DomainException($"El pago ({monto:N2}) excede lo adeudado ({adeudado:N2}).");

        var (aCapital, aInteres, aMora, aCargo, resto) = Imputar(monto, fechaPago);

        decimal sobrepago = 0;
        if (resto > 0)
        {
            sobrepago = resto;
            SaldoAFavor += sobrepago;
            resto = 0;
        }

        var pago = new TransaccionCredito(
            TipoTransaccionCredito.Pago, monto - sobrepago == 0 ? monto : monto - sobrepago,
            fechaPago, usuarioId.Trim(), turnoId, medioPagoId, referencia, banco);
        pago.DefinirDesglose(aCapital, aInteres, aMora, aCargo);
        _transacciones.Add(pago);

        if (sobrepago > 0)
            _transacciones.Add(new TransaccionCredito(
                TipoTransaccionCredito.Sobrepago, sobrepago, fechaPago, usuarioId.Trim(), turnoId, medioPagoId, referencia, banco));

        ModificadoEn = DateTime.UtcNow;

        CerrarSiSaldado(fechaPago);

        return (aCapital, aInteres, aMora, aCargo, sobrepago);
    }

    private void CerrarSiSaldado(DateOnly fecha)
    {
        if (TotalAdeudado(fecha) == 0 && Cuotas.All(c => c.Estado == EstadoCuota.Pagada))
        {
            Estado = EstadoCredito.Cancelado;
            FechaCancelacion = fecha;
            AgregarEvento(new Eventos.CreditoPagado(Id, NumeroCredito));
        }
    }
}
```

### 3.1 Modelado de Productos con Plazo Fijo (DPF)
En el agregado `CuentaAhorro`, el soporte para Depósitos a Plazo Fijo se encapsula de manera explícita sin necesidad de jerarquías complejas:
- Las propiedades `PlazoDias` y `FechaVencimiento` definen si una cuenta es de plazo fijo (`EsPlazoFijo => FechaVencimiento.HasValue`).
- Métodos verbo como `EstaVencida(DateOnly hoy)` protegen la invariante: un DPF solo puede liquidarse si ha alcanzado su fecha de maduración pactada.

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
