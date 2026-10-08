namespace SICAFIN.Domain.Common;

public class DomainException : Exception
{
    public DomainException(string mensaje)
        : base(mensaje)
    {
    }

    public DomainException(string mensaje, Exception innerException)
        : base(mensaje, innerException)
    {
    }
}
