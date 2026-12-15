using System.Globalization;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Productos;

/// <summary>Nivel máximo de riesgo crediticio autorizado en <c>cre_nivel_aprobacion.riesgo_max</c>.</summary>
public enum NivelRiesgoAprobacion
{
    Bajo,
    Medio,
    Alto,
}

/// <summary>
/// Nivel de aprobación y atribuciones de crédito vinculado a una versión del manual de crédito
/// (<c>cre_nivel_aprobacion</c>).
/// </summary>
public sealed class NivelAprobacion
{
    public const long MontoMaximoPermitidoCentavos = Dinero.MaximoCentavos;

    private NivelAprobacion(
        Guid nivelId,
        Guid versionManualId,
        Dinero montoDesde,
        Dinero? montoHasta,
        NivelRiesgoAprobacion riesgoMax,
        Guid organoId,
        int firmasRequeridas,
        DateTimeOffset registradoEnUtc)
    {
        NivelId = nivelId;
        VersionManualId = versionManualId;
        MontoDesde = montoDesde;
        MontoHasta = montoHasta;
        RiesgoMax = riesgoMax;
        OrganoId = organoId;
        FirmasRequeridas = firmasRequeridas;
        RegistradoEnUtc = registradoEnUtc;
    }

    public Guid NivelId { get; }
    public Guid VersionManualId { get; }
    public Dinero MontoDesde { get; }
    public Dinero? MontoHasta { get; }
    public NivelRiesgoAprobacion RiesgoMax { get; }
    public Guid OrganoId { get; }
    public int FirmasRequeridas { get; }
    public DateTimeOffset RegistradoEnUtc { get; }

    /// <summary>Crea y valida un nivel de aprobación del manual de crédito.</summary>
    public static Resultado<NivelAprobacion> Crear(
        Guid nivelId,
        Guid versionManualId,
        Dinero montoDesde,
        Dinero? montoHasta,
        NivelRiesgoAprobacion riesgoMax,
        Guid organoId,
        int firmasRequeridas,
        DateTimeOffset registradoEnUtc)
    {
        if (nivelId == Guid.Empty || versionManualId == Guid.Empty || organoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-NIVEL-IDENTIFICADOR",
                "El nivel de aprobación requiere identificadores válidos de nivel, versión de manual y órgano.");
        }

        if (!Enum.IsDefined(riesgoMax) || registradoEnUtc == default)
        {
            return Error.Funcional("E-CRE-NIVEL-DATOS", "El riesgo máximo y la fecha de registro deben ser válidos.");
        }

        if (montoDesde.Centavos < 0 || montoDesde.Centavos > MontoMaximoPermitidoCentavos)
        {
            return Error.Funcional(
                "E-CRE-NIVEL-MONTO",
                "El monto desde del nivel de aprobación debe ser mayor o igual a cero.");
        }

        if (montoHasta is { } hasta)
        {
            if (hasta.Centavos < 0 || hasta.Centavos > MontoMaximoPermitidoCentavos || hasta < montoDesde)
            {
                return Error.Funcional(
                    "E-CRE-NIVEL-MONTO",
                    "El monto hasta del nivel de aprobación debe ser mayor o igual al monto desde.");
            }
        }

        if (firmasRequeridas < 1)
        {
            return Error.Funcional(
                "E-CRE-NIVEL-FIRMAS",
                "El nivel de aprobación debe exigir al menos una firma.");
        }

        return new NivelAprobacion(
            nivelId,
            versionManualId,
            montoDesde,
            montoHasta,
            riesgoMax,
            organoId,
            firmasRequeridas,
            registradoEnUtc.ToUniversalTime());
    }

    /// <summary>Rehidrata un nivel de aprobación desde <c>cre_nivel_aprobacion</c>.</summary>
    public static NivelAprobacion Rehidratar(
        Guid nivelId,
        Guid versionManualId,
        long montoDesdeCentavos,
        long? montoHastaCentavos,
        NivelRiesgoAprobacion riesgoMax,
        Guid organoId,
        int firmasRequeridas,
        DateTimeOffset registradoEnUtc) =>
        new(
            nivelId,
            versionManualId,
            Dinero.DeCentavos(montoDesdeCentavos),
            montoHastaCentavos is { } h ? Dinero.DeCentavos(h) : null,
            riesgoMax,
            organoId,
            firmasRequeridas,
            registradoEnUtc.ToUniversalTime());

    /// <summary>Convierte un literal de base de datos o contrato a <see cref="NivelRiesgoAprobacion"/>.</summary>
    public static Resultado<NivelRiesgoAprobacion> ParsearRiesgo(string? valor) =>
        (valor ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "BAJO" => NivelRiesgoAprobacion.Bajo,
            "MEDIO" => NivelRiesgoAprobacion.Medio,
            "ALTO" => NivelRiesgoAprobacion.Alto,
            _ => Error.Funcional(
                "E-CRE-NIVEL-RIESGO",
                "El riesgo máximo del nivel de aprobación debe ser BAJO, MEDIO o ALTO."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>cre_nivel_aprobacion.riesgo_max</c>.</summary>
    public string RiesgoComoTexto() => RiesgoMax switch
    {
        NivelRiesgoAprobacion.Bajo => "BAJO",
        NivelRiesgoAprobacion.Medio => "MEDIO",
        NivelRiesgoAprobacion.Alto => "ALTO",
        _ => throw new InvalidOperationException("Nivel de riesgo de aprobación no soportado."),
    };

    /// <summary>Indica si el monto y nivel de riesgo están cubiertos por este nivel de aprobación.</summary>
    public bool Cubre(Dinero monto, NivelRiesgoAprobacion riesgoSolicitado)
    {
        if (monto < MontoDesde)
        {
            return false;
        }

        if (MontoHasta is { } hasta && monto > hasta)
        {
            return false;
        }

        return riesgoSolicitado <= RiesgoMax;
    }
}
