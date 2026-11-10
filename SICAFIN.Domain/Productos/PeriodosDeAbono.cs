using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Productos;

/// <summary>
/// Cortes de los periodos de abono de interés. Un periodo
/// termina en su corte y el abono se asienta el día siguiente (<c>endDate + 1</c>). Los de calendario terminan en el último
/// día del mes, del trimestre, del semestre o del año, con año fiscal que empieza en enero. Los de aniversario tienen su
/// abono el día de aniversario de la apertura, ajustado al último día de los meses que no lo tienen, y su corte es el día
/// anterior.
/// </summary>
public static class PeriodosDeAbono
{
    /// <summary>Primer corte posterior a <paramref name="despuesDe"/> para el abono indicado.</summary>
    public static DateOnly ProximoCorte(PeriodoAbono abono, DateOnly despuesDe, DateOnly apertura) => abono switch
    {
        PeriodoAbono.Diario => despuesDe.AddDays(1),
        PeriodoAbono.Mensual => ProximoDeCalendario(despuesDe, 1),
        PeriodoAbono.Trimestral => ProximoDeCalendario(despuesDe, 3),
        PeriodoAbono.Semestral => ProximoDeCalendario(despuesDe, 6),
        PeriodoAbono.Anual => ProximoDeCalendario(despuesDe, 12),
        PeriodoAbono.AniversarioMensual => ProximoDeAniversario(apertura, despuesDe, 1),
        PeriodoAbono.AniversarioTrimestral => ProximoDeAniversario(apertura, despuesDe, 3),
        PeriodoAbono.AniversarioSemestral => ProximoDeAniversario(apertura, despuesDe, 6),
        PeriodoAbono.AniversarioAnual => ProximoDeAniversario(apertura, despuesDe, 12),
        _ => throw new DomainException("Periodo de abono desconocido.")
    };

    /// <summary>Último día del bloque de <paramref name="meses"/> meses que contiene a <paramref name="despuesDe"/>, o el del siguiente si ese ya corta.</summary>
    private static DateOnly ProximoDeCalendario(DateOnly despuesDe, int meses)
    {
        var mesFin = ((despuesDe.Month - 1) / meses + 1) * meses;
        var fin = FinDeMes(new DateOnly(despuesDe.Year, mesFin, 1));
        return fin > despuesDe ? fin : FinDeMes(new DateOnly(despuesDe.Year, mesFin, 1).AddMonths(meses));
    }

    private static DateOnly ProximoDeAniversario(DateOnly apertura, DateOnly despuesDe, int meses)
    {
        // Ancla en el aniversario anterior al tramo de meses transcurridos, así el ciclo no recorre todo el historial.
        var transcurridos = (despuesDe.Year - apertura.Year) * 12 + despuesDe.Month - apertura.Month;
        var k = Math.Max(1, transcurridos / meses - 1);
        while (true)
        {
            var corte = Aniversario(apertura, k * meses).AddDays(-1);
            if (corte > despuesDe)
                return corte;
            k++;
        }
    }

    /// <summary>Día de aniversario del mes que está <paramref name="meses"/> después de la apertura.</summary>
    private static DateOnly Aniversario(DateOnly apertura, int meses)
    {
        var mes = new DateOnly(apertura.Year, apertura.Month, 1).AddMonths(meses);
        var dia = Math.Min(apertura.Day, DateTime.DaysInMonth(mes.Year, mes.Month));
        return new DateOnly(mes.Year, mes.Month, dia);
    }

    private static DateOnly FinDeMes(DateOnly fecha) =>
        new(fecha.Year, fecha.Month, DateTime.DaysInMonth(fecha.Year, fecha.Month));
}
