using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

/// <summary>
/// Partida de débito o crédito. Exactamente uno de los dos importes es
/// positivo (mejor que el MONTO signado del legacy: el sentido es explícito).
/// </summary>
public sealed class Partida : ValueObject
{
    public string CuentaCodigo { get; private set; } = null!;
    public decimal Debe { get; private set; }
    public decimal Haber { get; private set; }
    public string? Descripcion { get; private set; }

    private Partida() { }

    public Partida(string cuentaCodigo, decimal debe, decimal haber, string? descripcion = null)
    {
        if (string.IsNullOrWhiteSpace(cuentaCodigo))
            throw new DomainException("La cuenta de la partida es obligatoria.");

        if (debe < 0 || haber < 0)
            throw new DomainException("Los importes no pueden ser negativos.");

        if (Math.Round(debe, 2) != debe || Math.Round(haber, 2) != haber)
            throw new DomainException("Los importes admiten máximo 2 decimales (USD).");

        if (!((debe > 0) ^ (haber > 0)))
            throw new DomainException("Cada partida debe ser solo debe o solo haber.");

        CuentaCodigo = CuentaContable.Normalizar(cuentaCodigo);
        Debe = debe;
        Haber = haber;
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
    }

    public Partida Invertida() => new(CuentaCodigo, Haber, Debe, Descripcion);

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return CuentaCodigo;
        yield return Debe;
        yield return Haber;
        yield return Descripcion;
    }
}
