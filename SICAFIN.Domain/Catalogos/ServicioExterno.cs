using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de c_external_service: a dónde salen papeles y avisos
/// (S3 fotos de cédula, SMS Claro, SMTP estado de cuenta).
/// Si se cae, el crédito igual se desembolsa: esto es solo configuración.
/// Secretos (claves/tokens) en el SO, nunca aquí.
/// </summary>
public sealed class ServicioExterno : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public TipoServicioExterno Tipo { get; private set; }
    public string Endpoint { get; private set; } = null!;
    public string? Parametros { get; private set; }
    public bool Habilitado { get; private set; }

    private readonly List<PropiedadServicioExterno> _propiedades = [];
    public IReadOnlyList<PropiedadServicioExterno> Propiedades => _propiedades.AsReadOnly();

    private ServicioExterno() { }

    public static ServicioExterno Crear(
        string nombre,
        TipoServicioExterno tipo,
        string endpoint,
        string? parametros = null,
        bool habilitado = false)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del servicio externo es obligatorio.");
        if (string.IsNullOrWhiteSpace(endpoint))
            throw new DomainException("El endpoint del servicio externo es obligatorio.");

        return new ServicioExterno
        {
            Nombre = nombre.Trim(),
            Tipo = tipo,
            Endpoint = endpoint.Trim(),
            Parametros = string.IsNullOrWhiteSpace(parametros) ? null : parametros.Trim(),
            Habilitado = habilitado
        };
    }

    public void Actualizar(string endpoint, string? parametros)
    {
        if (string.IsNullOrWhiteSpace(endpoint))
            throw new DomainException("El endpoint del servicio externo es obligatorio.");

        Endpoint = endpoint.Trim();
        Parametros = string.IsNullOrWhiteSpace(parametros) ? null : parametros.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    public void Habilitar()
    {
        Habilitado = true;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Deshabilitar()
    {
        Habilitado = false;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Define o reemplaza una propiedad. Mandar "****" en una secreta
    /// conserva el valor anterior.
    /// </summary>
    public void DefinirPropiedad(string clave, string valor, bool esSecreto)
    {
        if (string.IsNullOrWhiteSpace(clave))
            throw new DomainException("La clave de la propiedad es obligatoria.");

        var normalizada = clave.Trim().ToUpperInvariant();
        var existente = _propiedades.FirstOrDefault(p => p.Clave == normalizada);
        if (existente is null)
        {
            _propiedades.Add(PropiedadServicioExterno.Crear(clave, valor, esSecreto));
        }
        else
        {
            var conserva = string.IsNullOrWhiteSpace(valor)
                || valor.Trim() == PropiedadServicioExterno.ValorEnmascarado;
            existente.Actualizar(conserva ? null : valor, esSecreto);
        }

        ModificadoEn = DateTime.UtcNow;
    }

    public void QuitarPropiedad(string clave)
    {
        var normalizada = (clave ?? string.Empty).Trim().ToUpperInvariant();
        var existente = _propiedades.FirstOrDefault(p => p.Clave == normalizada);
        if (existente is null)
            throw new DomainException($"La propiedad '{clave}' no existe en el servicio.");

        _propiedades.Remove(existente);
        ModificadoEn = DateTime.UtcNow;
    }

    public string? ValorPropiedad(string clave)
    {
        var normalizada = (clave ?? string.Empty).Trim().ToUpperInvariant();
        return _propiedades.FirstOrDefault(p => p.Clave == normalizada)?.Valor;
    }
}
