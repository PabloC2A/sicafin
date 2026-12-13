namespace SICAFIN.Dominio.Comun;

/// <summary>
/// Reglas puras de calendario hábil y cómputo de días término en el Ecuador (lunes a viernes,
/// excluyendo feriados nacionales o locales vigentes). Fuente única para todo el dominio.
/// </summary>
public static class CalendarioHabil
{
    /// <summary>Límite prudencial de días término admisible para evitar iteraciones desbordadas.</summary>
    public const int MaximoDiasTermino = 36_500;

    /// <summary>Determina si una fecha corresponde a un día hábil (lunes a viernes no feriado).</summary>
    public static bool EsDiaHabil(DateOnly fecha, IReadOnlyCollection<DateOnly>? feriadosVigentes = null) =>
        fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
        && (feriadosVigentes is null || !feriadosVigentes.Contains(fecha));

    /// <summary>
    /// Suma <paramref name="diasTermino"/> días hábiles a partir del día siguiente a
    /// <paramref name="fechaBase"/>, omitiendo sábados, domingos y feriados vigentes.
    /// Un plazo de cero conserva la fecha original aunque sea inhábil.
    /// </summary>
    public static Resultado<DateOnly> SumarDiasTermino(
        DateOnly fechaBase,
        int diasTermino,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null,
        string codigoErrorFecha = "E-COM-FECHA-INVALIDA",
        string codigoErrorPlazo = "E-COM-PLAZO-INVALIDO")
    {
        if (fechaBase == default)
        {
            return Error.Funcional(codigoErrorFecha, "La fecha base para calcular días término es obligatoria.");
        }

        if (diasTermino < 0 || diasTermino > MaximoDiasTermino)
        {
            return Error.Funcional(
                codigoErrorPlazo,
                $"El plazo en días término debe estar entre 0 y {MaximoDiasTermino}.");
        }

        if (diasTermino == 0)
        {
            return fechaBase;
        }

        var conjuntoFeriados = NormalizarFeriados(feriadosVigentes);
        var actual = fechaBase;
        var contados = 0;
        while (contados < diasTermino)
        {
            if (actual == DateOnly.MaxValue)
            {
                return Error.Funcional(
                    codigoErrorPlazo,
                    "El cálculo de días término excede la fecha calendario máxima admitida.");
            }

            actual = actual.AddDays(1);
            if (EsDiaHabil(actual, conjuntoFeriados))
            {
                contados++;
            }
        }

        return actual;
    }

    /// <summary>
    /// Ajusta una fecha al siguiente día hábil si cae en fin de semana o feriado vigente; si ya es
    /// hábil la retorna sin cambios.
    /// </summary>
    public static Resultado<DateOnly> AjustarSiguienteDiaHabil(
        DateOnly fecha,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null,
        string codigoErrorFecha = "E-COM-FECHA-INVALIDA")
    {
        if (fecha == default)
        {
            return Error.Funcional(codigoErrorFecha, "La fecha a ajustar al siguiente día hábil es obligatoria.");
        }

        var conjuntoFeriados = NormalizarFeriados(feriadosVigentes);
        var actual = fecha;
        while (!EsDiaHabil(actual, conjuntoFeriados))
        {
            if (actual == DateOnly.MaxValue)
            {
                return Error.Funcional(
                    codigoErrorFecha,
                    "No existe un día hábil posterior dentro del rango calendario admitido.");
            }

            actual = actual.AddDays(1);
        }

        return actual;
    }

    /// <summary>
    /// Cuenta los días hábiles en el intervalo cerrado [<paramref name="desde"/>, <paramref name="hasta"/>]
    /// excluyendo fines de semana y feriados vigentes.
    /// </summary>
    public static Resultado<int> ContarDiasHabiles(
        DateOnly desde,
        DateOnly hasta,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null,
        string codigoErrorFecha = "E-COM-FECHA-INVALIDA")
    {
        if (desde == default || hasta == default)
        {
            return Error.Funcional(codigoErrorFecha, "Las fechas de inicio y fin del período son obligatorias.");
        }

        if (hasta < desde)
        {
            return Error.Funcional(codigoErrorFecha, "La fecha final no puede ser anterior a la fecha inicial.");
        }

        var diasTotales = hasta.DayNumber - desde.DayNumber + 1;
        var semanasCompletas = diasTotales / 7;
        var diasHabiles = semanasCompletas * 5;
        var resto = diasTotales % 7;
        var diaSemanaInicio = (int)desde.DayOfWeek;
        for (var i = 0; i < resto; i++)
        {
            var diaSemana = (DayOfWeek)((diaSemanaInicio + i) % 7);
            if (diaSemana is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
            {
                diasHabiles++;
            }
        }

        if (feriadosVigentes is { Count: > 0 })
        {
            var conjuntoFeriados = NormalizarFeriados(feriadosVigentes)!;
            foreach (var feriado in conjuntoFeriados)
            {
                if (feriado >= desde
                    && feriado <= hasta
                    && feriado.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                {
                    diasHabiles--;
                }
            }
        }

        return diasHabiles;
    }

    private static IReadOnlySet<DateOnly>? NormalizarFeriados(IReadOnlyCollection<DateOnly>? feriadosVigentes) =>
        feriadosVigentes switch
        {
            null or { Count: 0 } => null,
            IReadOnlySet<DateOnly> conjunto => conjunto,
            _ => new HashSet<DateOnly>(feriadosVigentes),
        };
}
