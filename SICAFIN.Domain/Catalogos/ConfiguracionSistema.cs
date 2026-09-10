using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción mínima de c_configuration (GlobalConfigurationProperty).
/// Parámetro global Clave → Valor texto. Sin trap-door ni tipos múltiples:
/// todo es string y cada consumidor lo interpreta.
/// </summary>
public sealed class ConfiguracionSistema : EntidadBase
{
    public string Clave { get; private set; } = null!;
    public string Valor { get; private set; } = string.Empty;
    public string? Descripcion { get; private set; }
    public bool Habilitada { get; private set; } = true;

    private ConfiguracionSistema() { }

    public static ConfiguracionSistema Crear(string clave, string valor, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(clave))
            throw new DomainException("La clave de configuración es obligatoria.");

        return new ConfiguracionSistema
        {
            Clave = clave.Trim().ToUpperInvariant(),
            Valor = (valor ?? string.Empty).Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Habilitada = true
        };
    }

    public void Actualizar(string valor, string? descripcion = null)
    {
        Valor = (valor ?? string.Empty).Trim();
        if (descripcion is not null)
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    public void Deshabilitar()
    {
        Habilitada = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Habilitar()
    {
        Habilitada = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
