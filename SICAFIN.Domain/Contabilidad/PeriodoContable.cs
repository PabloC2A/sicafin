using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

public sealed class PeriodoContable : AgregadoRaiz
{
    public int Anio { get; private set; }
    public int Mes { get; private set; }
    public bool Abierto { get; private set; }
    public DateTime? FechaCierre { get; private set; }
    public string? CerradoPor { get; private set; }

    private PeriodoContable() { }

    public static PeriodoContable Crear(int anio, int mes)
    {
        if (anio < 2000 || anio > 2100)
            throw new DomainException("El año del período no es válido.");

        if (mes is < 1 or > 12)
            throw new DomainException("El mes del período no es válido.");

        return new PeriodoContable { Anio = anio, Mes = mes, Abierto = true };
    }

    public bool Contiene(DateOnly fecha) => fecha.Year == Anio && fecha.Month == Mes;

    public void Cerrar(string usuario)
    {
        if (!Abierto)
            throw new DomainException($"El período {Anio}-{Mes:D2} ya está cerrado.");

        if (string.IsNullOrWhiteSpace(usuario))
            throw new DomainException("El usuario que cierra es obligatorio.");

        Abierto = false;
        FechaCierre = DateTime.UtcNow;
        CerradoPor = usuario.Trim();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.PeriodoCerrado(Id, Anio, Mes, CerradoPor));
    }

    /// <summary>
    /// Reabre un período cerrado por un cierre erróneo. Queda auditado
    /// por evento igual que el cierre.
    /// </summary>
    public void Reabrir(string usuario)
    {
        if (Abierto)
            throw new DomainException($"El período {Anio}-{Mes:D2} ya está abierto.");

        if (string.IsNullOrWhiteSpace(usuario))
            throw new DomainException("El usuario que reabre es obligatorio.");

        Abierto = true;
        FechaCierre = null;
        CerradoPor = null;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.PeriodoReabierto(Id, Anio, Mes, usuario.Trim()));
    }
}
