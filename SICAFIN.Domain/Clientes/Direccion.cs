using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

public sealed class Direccion : ValueObject
{
    public string Calle { get; }
    public string? Numero { get; }
    public string Ciudad { get; }
    public string Provincia { get; }

    public Direccion(string calle, string? numero, string ciudad, string provincia)
    {
        if (string.IsNullOrWhiteSpace(calle))
            throw new DomainException("La calle es obligatoria.");

        if (string.IsNullOrWhiteSpace(ciudad))
            throw new DomainException("La ciudad es obligatoria.");

        if (string.IsNullOrWhiteSpace(provincia))
            throw new DomainException("La provincia es obligatoria.");

        Calle = calle.Trim();
        Numero = numero?.Trim();
        Ciudad = ciudad.Trim();
        Provincia = provincia.Trim();
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Calle;
        yield return Numero;
        yield return Ciudad;
        yield return Provincia;
    }

    public override string ToString()
    {
        var partes = new List<string> { Calle };
        if (!string.IsNullOrEmpty(Numero))
            partes.Add(Numero);
        partes.Add(Ciudad);
        partes.Add(Provincia);
        return string.Join(", ", partes);
    }
}
