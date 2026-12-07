using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

/// <summary>Debida diligencia aplicada a una contraparte (<c>pla_debida_diligencia</c>; <c>SCRUM-44</c>, <c>SEPS-2025-0174</c>).</summary>
public sealed class DebidaDiligencia
{
    public const int DiasTerminoVerificacionBase = 5;
    public const int MaximoDiasProrrogaUafe = 3;
    public const int LongitudMaximaDisparador = 200;
    public const int LongitudMaximaMedidas = 2000;

    private DebidaDiligencia(
        Guid ddId,
        Guid contraparteId,
        string tipo,
        string etapa,
        DateOnly fechaLimiteVerificacion,
        bool bloqueaOperaciones,
        string disparador,
        string medidas,
        DateOnly fecha,
        string? resultado,
        Guid analistaId)
    {
        DdId = ddId;
        ContraparteId = contraparteId;
        Tipo = tipo;
        Etapa = etapa;
        FechaLimiteVerificacion = fechaLimiteVerificacion;
        BloqueaOperaciones = bloqueaOperaciones;
        Disparador = disparador;
        Medidas = medidas;
        Fecha = fecha;
        Resultado = resultado;
        AnalistaId = analistaId;
    }

    public Guid DdId { get; }

    public Guid ContraparteId { get; }

    public string Tipo { get; }

    public string Etapa { get; private set; }

    public DateOnly FechaLimiteVerificacion { get; }

    public bool BloqueaOperaciones { get; }

    public string Disparador { get; }

    public string Medidas { get; }

    public DateOnly Fecha { get; }

    public string? Resultado { get; private set; }

    public Guid AnalistaId { get; }

    public static Resultado<string> ValidarTipo(string? tipo)
    {
        var normalizado = tipo?.Trim().ToUpperInvariant() ?? string.Empty;
        return normalizado is "SIMPLIFICADA" or "REFORZADA"
            ? normalizado
            : Error.Funcional(
                "E-PLA-DILIGENCIA-TIPO",
                "El tipo de debida diligencia debe ser SIMPLIFICADA o REFORZADA.");
    }

    /// <summary>
    /// Calcula la fecha límite de verificación contando 5 días término desde <paramref name="fecha"/>,
    /// ampliables hasta +3 días término por prórroga motivada de la UAFE (Ley de Lavado Art. 45).
    /// </summary>
    public static Resultado<DateOnly> CalcularFechaLimiteVerificacion(
        DateOnly fecha,
        int diasProrrogaUafe,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (fecha == default)
        {
            return Error.Funcional("E-PLA-DILIGENCIA-FECHA", "La fecha operativa de la diligencia es obligatoria.");
        }

        if (diasProrrogaUafe is < 0 or > MaximoDiasProrrogaUafe)
        {
            return Error.Funcional(
                "E-PLA-PRORROGA-UAFE",
                "La prórroga motivada de la UAFE debe estar entre 0 y 3 días término adicionales.");
        }

        var diasObjetivo = DiasTerminoVerificacionBase + diasProrrogaUafe;
        var contados = 0;
        var cursor = fecha;
        while (contados < diasObjetivo)
        {
            cursor = cursor.AddDays(1);
            if (cursor.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                continue;
            }

            if (feriadosVigentes is not null && feriadosVigentes.Contains(cursor))
            {
                continue;
            }

            contados++;
        }

        return cursor;
    }

    internal static Resultado<DebidaDiligencia> Crear(
        Guid ddId,
        Guid contraparteId,
        string? tipo,
        DateOnly fecha,
        int diasProrrogaUafe,
        bool bloqueaOperaciones,
        string? disparador,
        string? medidas,
        string? resultado,
        Guid analistaId,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (ddId == Guid.Empty || contraparteId == Guid.Empty || analistaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-DATOS",
                "Los identificadores de la debida diligencia son obligatorios.");
        }

        var tipoValido = ValidarTipo(tipo);
        if (tipoValido.EsFallo)
        {
            return tipoValido.Error;
        }

        var disparadorValido = TextoObligatorio.Validar(
            disparador, LongitudMaximaDisparador, "E-PLA-DILIGENCIA-DISPARADOR", "el disparador de la diligencia");
        if (disparadorValido.EsFallo)
        {
            return disparadorValido.Error;
        }

        var medidasValidas = TextoObligatorio.Validar(
            medidas, LongitudMaximaMedidas, "E-PLA-DILIGENCIA-MEDIDAS", "las medidas de la diligencia");
        if (medidasValidas.EsFallo)
        {
            return medidasValidas.Error;
        }

        var fechaLimite = CalcularFechaLimiteVerificacion(fecha, diasProrrogaUafe, feriadosVigentes);
        if (fechaLimite.EsFallo)
        {
            return fechaLimite.Error;
        }

        if (resultado is not null && resultado is not ("CONFORME" or "CON_OBSERVACIONES" or "NO_CONFORME"))
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-RESULTADO",
                "El resultado de la debida diligencia no es válido.");
        }

        return new DebidaDiligencia(
            ddId,
            contraparteId,
            tipoValido.Valor,
            "IDENTIFICACION",
            fechaLimite.Valor,
            bloqueaOperaciones,
            disparadorValido.Valor,
            medidasValidas.Valor,
            fecha,
            resultado,
            analistaId);
    }

    public static DebidaDiligencia Reconstituir(
        Guid ddId,
        Guid contraparteId,
        string tipo,
        string etapa,
        DateOnly fechaLimiteVerificacion,
        bool bloqueaOperaciones,
        string disparador,
        string medidas,
        DateOnly fecha,
        string? resultado,
        Guid analistaId) =>
        new(
            ddId,
            contraparteId,
            tipo,
            etapa,
            fechaLimiteVerificacion,
            bloqueaOperaciones,
            disparador,
            medidas,
            fecha,
            resultado,
            analistaId);

    public Resultado Concluir(bool conObservaciones)
    {
        if (BloqueaOperaciones || string.Equals(Resultado, "NO_CONFORME", StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-BLOQUEADA",
                "La debida diligencia está suspendida por coincidencia en listas de control.");
        }

        if (Resultado is not null)
        {
            return Error.Funcional(
                "E-PLA-DILIGENCIA-COMPLETADA",
                "La debida diligencia ya fue concluida.");
        }

        Etapa = "VERIFICACION";
        Resultado = conObservaciones ? "CON_OBSERVACIONES" : "CONFORME";
        return Comun.Resultado.Exito();
    }
}
