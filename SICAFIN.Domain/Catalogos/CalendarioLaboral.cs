using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Catalogos;

/// <summary>
/// Traducción de m_working_days: qué días atiende la caja.
/// Fila única (singleton lógico). Los feriados Sierra/Costa viven en Feriado;
/// aquí solo el patrón semanal + si el vencimiento se corre al día siguiente.
/// </summary>
public sealed class CalendarioLaboral : EntidadBase
{
    public bool Lunes { get; private set; } = true;
    public bool Martes { get; private set; } = true;
    public bool Miercoles { get; private set; } = true;
    public bool Jueves { get; private set; } = true;
    public bool Viernes { get; private set; } = true;
    public bool Sabado { get; private set; }
    public bool Domingo { get; private set; }
    public bool TrasladaVencimiento { get; private set; } = true;

    private CalendarioLaboral() { }

    public static CalendarioLaboral Crear(
        bool lunes = true,
        bool martes = true,
        bool miercoles = true,
        bool jueves = true,
        bool viernes = true,
        bool sabado = false,
        bool domingo = false,
        bool trasladaVencimiento = true)
    {
        var calendario = new CalendarioLaboral();
        calendario.Actualizar(lunes, martes, miercoles, jueves, viernes, sabado, domingo, trasladaVencimiento);
        return calendario;
    }

    public void Actualizar(
        bool lunes,
        bool martes,
        bool miercoles,
        bool jueves,
        bool viernes,
        bool sabado,
        bool domingo,
        bool trasladaVencimiento)
    {
        if (!lunes && !martes && !miercoles && !jueves && !viernes && !sabado && !domingo)
            throw new DomainException("El calendario debe tener al menos un día laborable.");

        Lunes = lunes;
        Martes = martes;
        Miercoles = miercoles;
        Jueves = jueves;
        Viernes = viernes;
        Sabado = sabado;
        Domingo = domingo;
        TrasladaVencimiento = trasladaVencimiento;
        ModificadoEn = DateTime.UtcNow;
    }

    public bool EsLaborable(DayOfWeek dia)
    {
        return dia switch
        {
            DayOfWeek.Monday => Lunes,
            DayOfWeek.Tuesday => Martes,
            DayOfWeek.Wednesday => Miercoles,
            DayOfWeek.Thursday => Jueves,
            DayOfWeek.Friday => Viernes,
            DayOfWeek.Saturday => Sabado,
            DayOfWeek.Sunday => Domingo,
            _ => false
        };
    }

    /// <summary>Día inhábil de caja: no laborable por patrón semanal o
    /// feriado activo que lo contenga.</summary>
    public bool EsInhabil(DateOnly fecha, IEnumerable<Feriado>? feriados = null) =>
        !EsLaborable(fecha.DayOfWeek) || (feriados?.Any(f => f.Contiene(fecha)) ?? false);
}
