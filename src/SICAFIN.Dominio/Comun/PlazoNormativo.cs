namespace SICAFIN.Dominio.Comun;

/// <summary>Calcula el vencimiento de un plazo normativo en días calendario o días término.</summary>
internal static class PlazoNormativo
{
    private const string CodigoPlazo = "E-REG-PARAMETRO-PLAZO";

    public static Resultado<DateOnly> Calcular(
        DateOnly fechaBase,
        long valorPlazo,
        string? unidadPlazo,
        IReadOnlyCollection<DateOnly>? feriadosVigentes)
    {
        if (valorPlazo is <= 0 or > 3650)
        {
            return Error.Funcional(CodigoPlazo, "El plazo normativo debe estar entre 1 y 3650 días.");
        }

        var dias = (int)valorPlazo;
        return unidadPlazo?.Trim().ToUpperInvariant() switch
        {
            "DIAS" when dias > DateOnly.MaxValue.DayNumber - fechaBase.DayNumber =>
                Error.Funcional(CodigoPlazo, "El plazo excede la fecha calendario máxima admitida."),
            "DIAS" => fechaBase.AddDays(dias),
            "DIAS_TERMINO" => CalendarioHabil.SumarDiasTermino(
                fechaBase, dias, feriadosVigentes, codigoErrorPlazo: CodigoPlazo),
            _ => Error.Tecnico(
                "E-REG-UNIDAD-PARAMETRO",
                $"La unidad normativa '{unidadPlazo}' debe ser DIAS o DIAS_TERMINO."),
        };
    }
}
