using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de m_fund: de quién es la plata que se presta.
/// Contablemente el préstamo es el mismo; el fondo separa reportes
/// (ej. Aportes Socios vs CONAFIPS, al que se le rinde mora aparte).
/// </summary>
public sealed class Fondo : EntidadBase
{
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public bool Activo { get; private set; } = true;

    private Fondo() { }

    public static Fondo Crear(string nombre, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del fondo es obligatorio.");

        return new Fondo
        {
            Nombre = nombre.Trim(),
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
            Activo = true
        };
    }

    public void Actualizar(string? descripcion)
    {
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar()
    {
        Activo = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
