using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de acc_gl_journal_entry_annual_summary: la foto al 31 de diciembre
/// por cuenta + oficina + moneda. Inmutable: genera utilidad retenida y el
/// saldo de apertura del 1 de enero. De aquí sale el Balance para la SEPS.
/// </summary>
public sealed class ResumenAnual : EntidadBase
{
    public int Anio { get; private set; }
    public string CuentaCodigo { get; private set; } = null!;
    public string OficinaCodigo { get; private set; } = null!;
    public string MonedaCodigo { get; private set; } = null!;
    public decimal Debe { get; private set; }
    public decimal Haber { get; private set; }
    public decimal SaldoCierre { get; private set; }

    private ResumenAnual() { }

    public static ResumenAnual Crear(
        int anio,
        string cuentaCodigo,
        string oficinaCodigo,
        string monedaCodigo,
        decimal debe,
        decimal haber)
    {
        if (anio < 2000 || anio > 2100)
            throw new DomainException("El año del resumen debe estar entre 2000 y 2100.");
        if (string.IsNullOrWhiteSpace(cuentaCodigo))
            throw new DomainException("El código de cuenta es obligatorio.");
        if (string.IsNullOrWhiteSpace(oficinaCodigo))
            throw new DomainException("El código de oficina es obligatorio.");
        if (string.IsNullOrWhiteSpace(monedaCodigo))
            throw new DomainException("El código de moneda es obligatorio.");
        if (debe < 0 || haber < 0)
            throw new DomainException("Debe y haber no pueden ser negativos.");
        if (Math.Round(debe, 2) != debe || Math.Round(haber, 2) != haber)
            throw new DomainException("Debe y haber admiten máximo 2 decimales (USD).");

        return new ResumenAnual
        {
            Anio = anio,
            CuentaCodigo = cuentaCodigo.Trim(),
            OficinaCodigo = oficinaCodigo.Trim(),
            MonedaCodigo = monedaCodigo.Trim().ToUpperInvariant(),
            Debe = debe,
            Haber = haber,
            SaldoCierre = debe - haber
        };
    }
}
