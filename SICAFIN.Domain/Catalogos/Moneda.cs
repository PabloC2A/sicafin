using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de m_currency: con qué plata opera la caja.
/// Ecuador = USD fijo. Todo producto, cuenta y cargo rebota si usa otra moneda.
/// </summary>
public sealed class Moneda : EntidadBase
{
    public string Codigo { get; private set; } = null!;
    public string Nombre { get; private set; } = null!;
    public int Decimales { get; private set; }
    public decimal Multiplo { get; private set; }
    public bool Activa { get; private set; } = true;

    private Moneda() { }

    public static Moneda Crear(string codigo, string nombre, int decimales = 2, decimal multiplo = 0.01m)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Trim().Length != 3)
            throw new DomainException("El código de moneda debe tener 3 letras (ej. USD).");
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la moneda es obligatorio.");
        if (decimales < 0 || decimales > 4)
            throw new DomainException("Los decimales de la moneda deben estar entre 0 y 4.");
        if (multiplo <= 0)
            throw new DomainException("El múltiplo de la moneda debe ser mayor a cero.");

        return new Moneda
        {
            Codigo = codigo.Trim().ToUpperInvariant(),
            Nombre = nombre.Trim(),
            Decimales = decimales,
            Multiplo = multiplo,
            Activa = true
        };
    }

    public void Desactivar()
    {
        Activa = false;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Activar()
    {
        Activa = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
