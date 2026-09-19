using System.Diagnostics.CodeAnalysis;

namespace SICAFIN.Domain.Common;

public sealed class Money : ValueObject, IComparable<Money>
{
    public static readonly Money Cero = new(0m);

    public decimal Monto { get; }

    [SuppressMessage("Performance", "CA1822:Marcar miembros como static",
        Justification = "Moneda se mantiene como propiedad de instancia para soportar multi-moneda a futuro.")]
    public string Moneda => "USD";

    private const int Decimales = 2;

    private Money(decimal monto)
    {
        Monto = Math.Round(monto, Decimales, MidpointRounding.AwayFromZero);
    }

    public static Money De(decimal monto)
    {
        if (monto < 0)
            throw new DomainException("El monto no puede ser negativo.");

        return new Money(monto);
    }

    public static Money DesdeDecimal(decimal monto) => De(monto);

    public Money Sumar(Money otro) => new(Monto + otro.Monto);

    public Money Restar(Money otro)
    {
        var resultado = Monto - otro.Monto;
        if (resultado < 0)
            throw new DomainException("El resultado no puede ser negativo.");

        return new Money(resultado);
    }

    public Money Multiplicar(decimal factor)
    {
        if (Monto * factor < 0)
            throw new DomainException("El resultado no puede ser negativo.");

        return new(Monto * factor);
    }

    public Money Dividir(decimal divisor)
    {
        if (divisor == 0)
            throw new DomainException("No se puede dividir por cero.");
        if (divisor < 0)
            throw new DomainException("El resultado no puede ser negativo.");

        return new(Monto / divisor);
    }

    public bool EsMayorQue(Money otro) => Monto > otro.Monto;

    public bool EsMenorQue(Money otro) => Monto < otro.Monto;

    public bool EsMayorOIgualQue(Money otro) => Monto >= otro.Monto;

    public bool EsCero => Monto == 0m;

    public bool EsPositivo => Monto > 0m;

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Monto;
        yield return Moneda;
    }

    public int CompareTo(Money? other)
    {
        if (other is null) return 1;
        return Monto.CompareTo(other.Monto);
    }

    public override bool Equals(object? obj) => base.Equals(obj);

    public override int GetHashCode() => base.GetHashCode();

    public static bool operator ==(Money? left, Money? right) => Equals(left, right);

    public static bool operator !=(Money? left, Money? right) => !Equals(left, right);

    public static bool operator <(Money? left, Money? right) =>
        left is null ? right is not null : left.CompareTo(right) < 0;

    public static bool operator <=(Money? left, Money? right) =>
        left is null || left.CompareTo(right) <= 0;

    public static bool operator >(Money? left, Money? right) =>
        left is not null && left.CompareTo(right) > 0;

    public static bool operator >=(Money? left, Money? right) =>
        left is null ? right is null : left.CompareTo(right) >= 0;

    public override string ToString() => $"{Moneda} {Monto:N2}";
}
