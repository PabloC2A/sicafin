namespace SICAFIN.Domain.Common;

public class DomainException : Exception
{
    public string Codigo { get; }

    public DomainException(string mensaje, string codigo = "DOMINIO")
        : base(mensaje)
    {
        Codigo = codigo;
    }

    public DomainException(string mensaje, Exception innerException, string codigo = "DOMINIO")
        : base(mensaje, innerException)
    {
        Codigo = codigo;
    }
}
