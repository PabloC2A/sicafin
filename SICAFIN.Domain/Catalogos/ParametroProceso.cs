using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de job_parameters: los ingredientes de la tarea nocturna.
/// El proceso dice qué; el parámetro dice cómo
/// (ej. MORA-DIARIA + tolerancia=0 + moneda=USD).
/// Hijo del proceso (OwnsMany), único por nombre.
/// </summary>
public sealed class ParametroProceso
{
    public string Nombre { get; private set; } = null!;
    public string Valor { get; private set; } = null!;
    public string? Descripcion { get; private set; }

    private ParametroProceso() { }

    internal static ParametroProceso Crear(string nombre, string valor, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del parámetro es obligatorio.");
        if (string.IsNullOrWhiteSpace(valor))
            throw new DomainException("El valor del parámetro es obligatorio.");

        return new ParametroProceso
        {
            Nombre = nombre.Trim().ToUpperInvariant(),
            Valor = valor.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim()
        };
    }

    internal void Actualizar(string valor, string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(valor))
            throw new DomainException("El valor del parámetro es obligatorio.");

        Valor = valor.Trim();
        if (descripcion is not null)
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
    }
}
