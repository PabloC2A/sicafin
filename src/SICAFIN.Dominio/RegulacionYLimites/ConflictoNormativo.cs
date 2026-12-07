using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Criterio jurídico para resolver un conflicto normativo (<c>reg_conflicto_normativo.criterio</c>).</summary>
public enum CriterioConflictoNormativo
{
    Jerarquia,
    Competencia,
    Especialidad,
    Posterioridad,
}

/// <summary>
/// Registro inmutable de contradicción entre dos normas y la regla que prevalece
/// (<c>reg_conflicto_normativo</c>; <c>CU-D12.7</c>, <c>SCRUM-116</c>, <c>N-01</c>).
/// </summary>
public sealed class ConflictoNormativo
{
    public const int LongitudMaximaMateria = 200;
    public const int LongitudMaximaFundamento = 2000;

    private ConflictoNormativo(
        Guid conflictoId,
        Guid normaAId,
        Guid normaBId,
        string materia,
        CriterioConflictoNormativo criterio,
        Guid normaPrevaleceId,
        string fundamento,
        DateOnly fechaAnalisis,
        Guid analizadoPor)
    {
        ConflictoId = conflictoId;
        NormaAId = normaAId;
        NormaBId = normaBId;
        Materia = materia;
        Criterio = criterio;
        NormaPrevaleceId = normaPrevaleceId;
        Fundamento = fundamento;
        FechaAnalisis = fechaAnalisis;
        AnalizadoPor = analizadoPor;
    }

    public Guid ConflictoId { get; }

    public Guid NormaAId { get; }

    public Guid NormaBId { get; }

    public string Materia { get; }

    public CriterioConflictoNormativo Criterio { get; }

    public Guid NormaPrevaleceId { get; }

    public string Fundamento { get; }

    public DateOnly FechaAnalisis { get; }

    public Guid AnalizadoPor { get; }

    /// <summary>
    /// Crea un conflicto normativo validando la propuesta de jerarquía (Constitución Art. 425):
    /// cuando <paramref name="normaA"/> y <paramref name="normaB"/> tienen distinto nivel y el criterio es
    /// <see cref="CriterioConflictoNormativo.Jerarquia"/>, la norma que prevalece debe coincidir con la de mayor jerarquía;
    /// cuando tienen el mismo nivel, decide una persona usando <c>COMPETENCIA</c>, <c>ESPECIALIDAD</c> o <c>POSTERIORIDAD</c>.
    /// </summary>
    public static Resultado<ConflictoNormativo> Crear(
        Norma normaA,
        Norma normaB,
        string materia,
        CriterioConflictoNormativo criterio,
        Guid? normaPrevaleceId,
        string fundamento,
        DateOnly fechaAnalisis,
        Guid analizadoPor,
        Guid? conflictoId = null)
    {
        ArgumentNullException.ThrowIfNull(normaA);
        ArgumentNullException.ThrowIfNull(normaB);

        var id = conflictoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional("E-REG-CONF-ID", "El identificador del conflicto normativo no puede estar vacío.");
        }

        if (normaA.NormaId == normaB.NormaId)
        {
            return Error.Funcional("E-REG-CONF-NORMAS", "Un conflicto normativo debe involucrar dos normas distintas.");
        }

        var materiaLimpia = materia?.Trim() ?? string.Empty;
        if (materiaLimpia.Length == 0 || materiaLimpia.Length > LongitudMaximaMateria)
        {
            return Error.Funcional("E-REG-CONF-MATERIA", $"La materia del conflicto es obligatoria y admite hasta {LongitudMaximaMateria} caracteres.");
        }

        var fundamentoLimpio = fundamento?.Trim() ?? string.Empty;
        if (fundamentoLimpio.Length == 0 || fundamentoLimpio.Length > LongitudMaximaFundamento)
        {
            return Error.Funcional("E-REG-CONF-FUNDAMENTO", $"El fundamento del análisis es obligatorio y admite hasta {LongitudMaximaFundamento} caracteres.");
        }

        if (analizadoPor == Guid.Empty)
        {
            return Error.Funcional("E-REG-CONF-ACTOR", "El usuario que analiza el conflicto normativo es obligatorio.");
        }

        var propuestaJerarquia = normaA.ProponerPrevalenciaSobre(normaB);
        Guid prevaleceResuelta;

        if (propuestaJerarquia is null)
        {
            if (criterio == CriterioConflictoNormativo.Jerarquia)
            {
                return Error.Funcional(
                    "E-REG-CONF-MISMO-NIVEL",
                    "Entre normas del mismo nivel jerárquico debe decidir una persona con criterio COMPETENCIA, ESPECIALIDAD o POSTERIORIDAD.");
            }

            if (normaPrevaleceId is not { } elegida || elegida == Guid.Empty)
            {
                return Error.Funcional(
                    "E-REG-CONF-DECISION",
                    "Entre normas del mismo nivel jerárquico debe indicar expresamente qué norma prevalece.");
            }

            prevaleceResuelta = elegida;
        }
        else if (criterio == CriterioConflictoNormativo.Jerarquia)
        {
            if (normaPrevaleceId is { } indicada && indicada != Guid.Empty && indicada != propuestaJerarquia.Value)
            {
                return Error.Funcional(
                    "E-REG-CONF-JERARQUIA",
                    "Bajo criterio JERARQUIA debe prevalecer la norma de mayor jerarquía normativa.");
            }

            prevaleceResuelta = propuestaJerarquia.Value;
        }
        else
        {
            prevaleceResuelta = normaPrevaleceId is { } elegida && elegida != Guid.Empty
                ? elegida
                : propuestaJerarquia.Value;
        }

        if (prevaleceResuelta != normaA.NormaId && prevaleceResuelta != normaB.NormaId)
        {
            return Error.Funcional(
                "E-REG-CONF-PREVALECE",
                "La norma que prevalece debe ser una de las dos normas en conflicto.");
        }

        return new ConflictoNormativo(
            id,
            normaA.NormaId,
            normaB.NormaId,
            materiaLimpia,
            criterio,
            prevaleceResuelta,
            fundamentoLimpio,
            fechaAnalisis,
            analizadoPor);
    }

    /// <summary>Reconstruye un conflicto normativo desde <c>reg_conflicto_normativo</c>.</summary>
    public static ConflictoNormativo Reconstruir(
        Guid conflictoId,
        Guid normaAId,
        Guid normaBId,
        string materia,
        CriterioConflictoNormativo criterio,
        Guid normaPrevaleceId,
        string fundamento,
        DateOnly fechaAnalisis,
        Guid analizadoPor) =>
        new(
            conflictoId,
            normaAId,
            normaBId,
            materia,
            criterio,
            normaPrevaleceId,
            fundamento,
            fechaAnalisis,
            analizadoPor);

    public string CriterioComoTexto() => Criterio switch
    {
        CriterioConflictoNormativo.Jerarquia => "JERARQUIA",
        CriterioConflictoNormativo.Competencia => "COMPETENCIA",
        CriterioConflictoNormativo.Especialidad => "ESPECIALIDAD",
        CriterioConflictoNormativo.Posterioridad => "POSTERIORIDAD",
        _ => throw new InvalidOperationException($"Criterio de conflicto no soportado: {Criterio}."),
    };

    public static Resultado<CriterioConflictoNormativo> ParsearCriterio(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Error.Funcional("E-REG-CONF-CRITERIO", "El criterio de resolución del conflicto es obligatorio.");
        }

        return texto.Trim().ToUpperInvariant() switch
        {
            "JERARQUIA" => CriterioConflictoNormativo.Jerarquia,
            "COMPETENCIA" => CriterioConflictoNormativo.Competencia,
            "ESPECIALIDAD" => CriterioConflictoNormativo.Especialidad,
            "POSTERIORIDAD" => CriterioConflictoNormativo.Posterioridad,
            _ => Error.Funcional("E-REG-CONF-CRITERIO", "El criterio debe ser JERARQUIA, COMPETENCIA, ESPECIALIDAD o POSTERIORIDAD."),
        };
    }
}
