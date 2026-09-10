namespace SICAFIN.Domain.Common;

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
        var codigos = ObtenerPropiedades().Select(p => p?.GetHashCode() ?? 0);
        return codigos.Any() ? codigos.Aggregate((x, y) => x ^ y) : GetType().GetHashCode();
    }

    public static bool operator ==(ValueObject? left, ValueObject? right)
    {
        if (left is null && right is null) return true;
        if (left is null || right is null) return false;
        return left.Equals(right);
    }

    public static bool operator !=(ValueObject? left, ValueObject? right) => !(left == right);
}
