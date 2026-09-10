using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de m_delinquency_bucket: la canasta que agrupa peldaños
/// (Normal, Riesgo, Pérdida). Estructural, sin borrado.
/// </summary>
public sealed class CanastaMora : EntidadBase
{
    public string Codigo { get; private set; } = null!;
    public string Nombre { get; private set; } = null!;
    public string? Descripcion { get; private set; }
    public int Orden { get; private set; }

    private CanastaMora() { }

    public static CanastaMora Crear(string codigo, string nombre, int orden, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("El código de la canasta es obligatorio.");
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la canasta es obligatorio.");
        if (orden < 0)
            throw new DomainException("El orden no puede ser negativo.");

        return new CanastaMora
        {
            Codigo = codigo.Trim().ToUpperInvariant(),
            Nombre = nombre.Trim(),
            Orden = orden,
            Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim()
        };
    }

    public void Actualizar(string nombre, string? descripcion)
    {
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre de la canasta es obligatorio.");

        Nombre = nombre.Trim();
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        ModificadoEn = DateTime.UtcNow;
    }
}

/// <summary>
/// Traducción de m_delinquency_range: cada peldaño de la escalera SEPS
/// (A1 0 días ... D +360, E castigada). La provisión la define la caja
/// según norma vigente; aquí queda guardada y es editable.
/// </summary>
public sealed class RangoMora : EntidadBase
{
    public string Codigo { get; private set; } = null!;
    public string Nombre { get; private set; } = null!;
    public int? DiasDesde { get; private set; }
    public int? DiasHasta { get; private set; }
    public decimal ProvisionPorcentaje { get; private set; }
    public Guid CanastaId { get; private set; }

    private RangoMora() { }

    public static RangoMora Crear(
        string codigo,
        string nombre,
        int? diasDesde,
        int? diasHasta,
        decimal provisionPorcentaje,
        Guid canastaId)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("El código del rango es obligatorio.");
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del rango es obligatorio.");
        if (diasDesde.HasValue && diasDesde.Value < 0)
            throw new DomainException("Los días desde no pueden ser negativos.");
        if (diasHasta.HasValue && diasHasta.Value < 0)
            throw new DomainException("Los días hasta no pueden ser negativos.");
        if (diasDesde.HasValue && diasHasta.HasValue && diasHasta.Value < diasDesde.Value)
            throw new DomainException("Los días hasta no pueden ser menores que los días desde.");
        if (provisionPorcentaje < 0 || provisionPorcentaje > 100)
            throw new DomainException("La provisión debe estar entre 0 y 100.");
        if (Math.Round(provisionPorcentaje, 2) != provisionPorcentaje)
            throw new DomainException("La provisión admite máximo 2 decimales.");
        if (canastaId == Guid.Empty)
            throw new DomainException("El rango debe pertenecer a una canasta.");

        return new RangoMora
        {
            Codigo = codigo.Trim().ToUpperInvariant(),
            Nombre = nombre.Trim(),
            DiasDesde = diasDesde,
            DiasHasta = diasHasta,
            ProvisionPorcentaje = provisionPorcentaje,
            CanastaId = canastaId
        };
    }

    public void ActualizarProvision(decimal provisionPorcentaje)
    {
        if (provisionPorcentaje < 0 || provisionPorcentaje > 100)
            throw new DomainException("La provisión debe estar entre 0 y 100.");
        if (Math.Round(provisionPorcentaje, 2) != provisionPorcentaje)
            throw new DomainException("La provisión admite máximo 2 decimales.");

        ProvisionPorcentaje = provisionPorcentaje;
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// ¿Este peldaño cubre los días de atraso? El rango abierto (sin techo,
    /// p. ej. E castigada) cubre desde su piso hacia arriba.
    /// </summary>
    public bool Cubre(int diasMora)
    {
        if (!DiasDesde.HasValue)
            return false;

        return diasMora >= DiasDesde.Value
            && (!DiasHasta.HasValue || diasMora <= DiasHasta.Value);
    }
}
