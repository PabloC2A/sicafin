using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de c_external_service_properties: la clave y valor de cada
/// conexión (host, puerto, usuario...). Hija del servicio (OwnsMany).
/// Regla bancaria: el secreto se enmascara ("****"); mandar "****" conserva
/// el valor anterior para no romper el correo por error.
/// </summary>
public sealed class PropiedadServicioExterno
{
    public const string ValorEnmascarado = "****";

    public string Clave { get; private set; } = null!;
    public string Valor { get; private set; } = null!;
    public bool EsSecreto { get; private set; }

    private PropiedadServicioExterno() { }

    internal static PropiedadServicioExterno Crear(string clave, string valor, bool esSecreto)
    {
        if (string.IsNullOrWhiteSpace(clave))
            throw new DomainException("La clave de la propiedad es obligatoria.");
        if (string.IsNullOrWhiteSpace(valor) || valor.Trim() == ValorEnmascarado)
            throw new DomainException("El valor de la propiedad es obligatorio.");

        return new PropiedadServicioExterno
        {
            Clave = clave.Trim().ToUpperInvariant(),
            Valor = valor.Trim(),
            EsSecreto = esSecreto
        };
    }

    /// <summary>
    /// Actualiza el valor; null conserva el anterior (caso "****").
    /// </summary>
    internal void Actualizar(string? nuevoValor, bool esSecreto)
    {
        if (nuevoValor is not null)
        {
            if (string.IsNullOrWhiteSpace(nuevoValor))
                throw new DomainException("El valor de la propiedad es obligatorio.");
            Valor = nuevoValor.Trim();
        }

        EsSecreto = esSecreto;
    }

    public string ValorVisible => EsSecreto ? ValorEnmascarado : Valor;
}
