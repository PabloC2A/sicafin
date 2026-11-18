namespace SICAFIN.Domain.Common;

public abstract class EntidadBase : IEquatable<EntidadBase>
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    public DateTime CreadoEn { get; protected set; } = DateTime.UtcNow;

    public string? CreadoPor { get; protected set; }

    public DateTime? ModificadoEn { get; protected set; }

    public string? ModificadoPor { get; protected set; }

    /// <summary>Auditoría por verbos (convención §2): el actor lo informa la
    /// aplicación y el reloj lo pone el dominio/infraestructura.</summary>
    public void EstablecerCreadoPor(string? usuario) => CreadoPor = usuario;

    public void EstablecerModificadoPor(string? usuario) => ModificadoPor = usuario;

    public void RegistrarCreacion() => CreadoEn = DateTime.UtcNow;

    public void RegistrarModificacion() => ModificadoEn = DateTime.UtcNow;

    public bool Equals(EntidadBase? other) => Equals((object?)other);

    public override bool Equals(object? obj)
    {
        if (obj is not EntidadBase other)
            return false;

        if (ReferenceEquals(this, other))
            return true;

        if (GetType() != other.GetType())
            return false;

        return Id == other.Id;
    }

    public override int GetHashCode() => Id.GetHashCode();

    public static bool operator ==(EntidadBase? left, EntidadBase? right)
    {
        if (left is null && right is null) return true;
        if (left is null || right is null) return false;
        return left.Equals(right);
    }

    public static bool operator !=(EntidadBase? left, EntidadBase? right) => !(left == right);
}
