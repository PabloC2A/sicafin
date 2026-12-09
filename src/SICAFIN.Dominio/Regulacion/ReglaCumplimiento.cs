using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Regulacion;

/// <summary>Tipo de control de una regla de cumplimiento (<c>reg_regla_cumplimiento.tipo_control</c>).</summary>
public enum TipoControlCumplimiento
{
    Preventivo = 1,
    Detectivo = 2,
}

/// <summary>Momento de evaluación de una regla de cumplimiento (<c>reg_regla_cumplimiento.momento</c>).</summary>
public enum MomentoControlCumplimiento
{
    Transaccion = 1,
    CierreDiario = 2,
    CierreMensual = 3,
}

/// <summary>Severidad de una regla de cumplimiento (<c>reg_regla_cumplimiento.severidad</c>).</summary>
public enum SeveridadReglaCumplimiento
{
    Bloqueo = 1,
    Alerta = 2,
}

/// <summary>
/// Regla normativa de cumplimiento parametrizada por artículo y parámetro vigente
/// (<c>reg_regla_cumplimiento</c>; <c>CU-D12.6</c>, <c>SCRUM-96</c>).
/// </summary>
public sealed class ReglaCumplimiento
{
    public const int LongitudMaximaCodigo = 200;
    public const int LongitudMaximaDescripcion = 2000;
    public const int LongitudMaximaExpresion = 200;

    private ReglaCumplimiento(
        Guid reglaId,
        Guid articuloId,
        Guid parametroId,
        Guid? grupoId,
        string codigo,
        string descripcion,
        TipoControlCumplimiento tipoControl,
        MomentoControlCumplimiento momento,
        string expresion,
        SeveridadReglaCumplimiento severidad)
    {
        ReglaId = reglaId;
        ArticuloId = articuloId;
        ParametroId = parametroId;
        GrupoId = grupoId;
        Codigo = codigo;
        Descripcion = descripcion;
        TipoControl = tipoControl;
        Momento = momento;
        Expresion = expresion;
        Severidad = severidad;
    }

    public Guid ReglaId { get; }
    public Guid ArticuloId { get; }
    public Guid ParametroId { get; }
    public Guid? GrupoId { get; }
    public string Codigo { get; }
    public string Descripcion { get; }
    public TipoControlCumplimiento TipoControl { get; }
    public MomentoControlCumplimiento Momento { get; }
    public string Expresion { get; }
    public SeveridadReglaCumplimiento Severidad { get; }

    /// <summary>Crea y valida una regla de cumplimiento.</summary>
    public static Resultado<ReglaCumplimiento> Crear(
        Guid reglaId,
        Guid articuloId,
        Guid parametroId,
        Guid? grupoId,
        string codigo,
        string descripcion,
        TipoControlCumplimiento tipoControl,
        MomentoControlCumplimiento momento,
        string expresion,
        SeveridadReglaCumplimiento severidad)
    {
        if (reglaId == Guid.Empty)
        {
            return Error.Funcional("E-REG-REGLA-ID", "El identificador de la regla de cumplimiento es obligatorio.");
        }

        if (articuloId == Guid.Empty)
        {
            return Error.Funcional("E-REG-REGLA-ARTICULO", "El artículo normativo de la regla de cumplimiento es obligatorio.");
        }

        if (parametroId == Guid.Empty)
        {
            return Error.Funcional("E-REG-REGLA-PARAMETRO", "El parámetro normativo asociado a la regla es obligatorio.");
        }

        if (grupoId is { } g && g == Guid.Empty)
        {
            return Error.Funcional("E-REG-REGLA-GRUPO", "El identificador del grupo de caja no puede ser vacío.");
        }

        var codigoLimpio = codigo?.Trim() ?? string.Empty;
        if (codigoLimpio.Length == 0 || codigoLimpio.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional(
                "E-REG-REGLA-CODIGO",
                "El código de la regla de cumplimiento es obligatorio y no puede superar 200 caracteres.");
        }

        var descripcionLimpia = descripcion?.Trim() ?? string.Empty;
        if (descripcionLimpia.Length == 0 || descripcionLimpia.Length > LongitudMaximaDescripcion)
        {
            return Error.Funcional(
                "E-REG-REGLA-DESCRIPCION",
                "La descripción de la regla de cumplimiento es obligatoria y no puede superar 2000 caracteres.");
        }

        if (!Enum.IsDefined(tipoControl))
        {
            return Error.Funcional("E-REG-REGLA-TIPO-CONTROL", "El tipo de control debe ser PREVENTIVO o DETECTIVO.");
        }

        if (!Enum.IsDefined(momento))
        {
            return Error.Funcional("E-REG-REGLA-MOMENTO", "El momento debe ser TRANSACCION, CIERRE_DIARIO o CIERRE_MENSUAL.");
        }

        if (!Enum.IsDefined(severidad))
        {
            return Error.Funcional("E-REG-REGLA-SEVERIDAD", "La severidad debe ser BLOQUEO o ALERTA.");
        }

        var expresionLimpia = expresion?.Trim() ?? string.Empty;
        if (expresionLimpia.Length == 0 || expresionLimpia.Length > LongitudMaximaExpresion)
        {
            return Error.Funcional(
                "E-REG-REGLA-EXPRESION",
                "La expresión de control de la regla de cumplimiento es obligatoria y no puede superar 200 caracteres.");
        }

        if (ResolverOperador(expresionLimpia) is null)
        {
            return Error.Funcional(
                "E-REG-REGLA-EXPRESION",
                "La expresión de control debe incluir un operador relacional explícito (<=, >=, !=, <>, <, > o =).");
        }

        return new ReglaCumplimiento(
            reglaId,
            articuloId,
            parametroId,
            grupoId,
            codigoLimpio,
            descripcionLimpia,
            tipoControl,
            momento,
            expresionLimpia,
            severidad);
    }

    /// <summary>Rehidrata una regla de cumplimiento persistida desde SQLite.</summary>
    public static ReglaCumplimiento Rehidratar(
        Guid reglaId,
        Guid articuloId,
        Guid parametroId,
        Guid? grupoId,
        string codigo,
        string descripcion,
        TipoControlCumplimiento tipoControl,
        MomentoControlCumplimiento momento,
        string expresion,
        SeveridadReglaCumplimiento severidad) =>
        new(
            reglaId,
            articuloId,
            parametroId,
            grupoId,
            codigo,
            descripcion,
            tipoControl,
            momento,
            expresion,
            severidad);

    public string TipoControlComoTexto() => TipoControl switch
    {
        TipoControlCumplimiento.Preventivo => "PREVENTIVO",
        TipoControlCumplimiento.Detectivo => "DETECTIVO",
        _ => throw new InvalidOperationException($"Tipo de control no reconocido: {TipoControl}."),
    };

    public string MomentoComoTexto() => Momento switch
    {
        MomentoControlCumplimiento.Transaccion => "TRANSACCION",
        MomentoControlCumplimiento.CierreDiario => "CIERRE_DIARIO",
        MomentoControlCumplimiento.CierreMensual => "CIERRE_MENSUAL",
        _ => throw new InvalidOperationException($"Momento de control no reconocido: {Momento}."),
    };

    public string SeveridadComoTexto() => Severidad switch
    {
        SeveridadReglaCumplimiento.Bloqueo => "BLOQUEO",
        SeveridadReglaCumplimiento.Alerta => "ALERTA",
        _ => throw new InvalidOperationException($"Severidad de regla no reconocida: {Severidad}."),
    };

    public static Resultado<TipoControlCumplimiento> ParsearTipoControl(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "PREVENTIVO" => TipoControlCumplimiento.Preventivo,
            "DETECTIVO" => TipoControlCumplimiento.Detectivo,
            _ => Error.Funcional("E-REG-REGLA-TIPO-CONTROL", "El tipo de control debe ser PREVENTIVO o DETECTIVO."),
        };

    public static Resultado<MomentoControlCumplimiento> ParsearMomento(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "TRANSACCION" => MomentoControlCumplimiento.Transaccion,
            "CIERRE_DIARIO" => MomentoControlCumplimiento.CierreDiario,
            "CIERRE_MENSUAL" => MomentoControlCumplimiento.CierreMensual,
            _ => Error.Funcional("E-REG-REGLA-MOMENTO", "El momento debe ser TRANSACCION, CIERRE_DIARIO o CIERRE_MENSUAL."),
        };

    public static Resultado<SeveridadReglaCumplimiento> ParsearSeveridad(string? texto) =>
        (texto?.Trim().ToUpperInvariant()) switch
        {
            "BLOQUEO" => SeveridadReglaCumplimiento.Bloqueo,
            "ALERTA" => SeveridadReglaCumplimiento.Alerta,
            _ => Error.Funcional("E-REG-REGLA-SEVERIDAD", "La severidad debe ser BLOQUEO o ALERTA."),
        };

    /// <summary>
    /// Evalúa un valor medido contra el límite vigente según el operador de <see cref="Expresion"/>
    /// (<c>CU-D15.6</c>, <c>SCRUM-117</c>).
    /// </summary>
    public Resultado<ResultadoEvaluacionRegla> Evaluar(long valorMedido, long valorLimite)
    {
        if (valorMedido < 0 || valorLimite < 0)
        {
            return Error.Funcional(
                "E-REG-EVALUACION-DATOS",
                "Los valores medido y límite para evaluar una regla de cumplimiento no pueden ser negativos.");
        }

        var operador = ResolverOperador(Expresion);
        if (operador is null)
        {
            return Error.Funcional(
                "E-REG-REGLA-EXPRESION",
                "La expresión de la regla de cumplimiento no contiene un operador relacional válido.");
        }

        var cumple = operador switch
        {
            "<=" => valorMedido <= valorLimite,
            ">=" => valorMedido >= valorLimite,
            "!=" => valorMedido != valorLimite,
            "<" => valorMedido < valorLimite,
            ">" => valorMedido > valorLimite,
            "=" => valorMedido == valorLimite,
            _ => throw new InvalidOperationException($"Operador no soportado: {operador}."),
        };

        return new ResultadoEvaluacionRegla(
            cumple,
            cumple ? "CUMPLE" : "INCUMPLE",
            valorMedido,
            valorLimite);
    }

    private static string? ResolverOperador(string? expresion)
    {
        var expr = expresion?.Trim();
        if (string.IsNullOrEmpty(expr))
        {
            return null;
        }

        if (expr.Contains("<=", StringComparison.Ordinal))
        {
            return "<=";
        }

        if (expr.Contains(">=", StringComparison.Ordinal))
        {
            return ">=";
        }

        if (expr.Contains("!=", StringComparison.Ordinal) || expr.Contains("<>", StringComparison.Ordinal))
        {
            return "!=";
        }

        if (expr.Contains('<', StringComparison.Ordinal))
        {
            return "<";
        }

        if (expr.Contains('>', StringComparison.Ordinal))
        {
            return ">";
        }

        if (expr.Contains('=', StringComparison.Ordinal))
        {
            return "=";
        }

        return null;
    }
}

/// <summary>Resultado de evaluar una <see cref="ReglaCumplimiento"/> contra un límite vigente (<c>SCRUM-117</c>).</summary>
public sealed record ResultadoEvaluacionRegla(
    bool Cumple,
    string ResultadoTexto,
    long ValorMedido,
    long ValorLimite);
