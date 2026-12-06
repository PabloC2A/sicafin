using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.OriginacionDeCredito;

/// <summary>
/// Versión inmutable e histórica del manual de crédito (<c>pla_version_manual</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>).
/// </summary>
public sealed class VersionManualCredito
{
    private readonly List<NivelAprobacion> _nivelesAprobacion;

    private VersionManualCredito(
        Guid versionManualId,
        Guid manualId,
        int version,
        Guid resolucionAprobacionId,
        DateOnly vigenteDesde,
        DateOnly? fechaUltimaRevision,
        DateOnly? fechaEnvioSeps,
        Guid? archivoId,
        List<NivelAprobacion> nivelesAprobacion)
    {
        VersionManualId = versionManualId;
        ManualId = manualId;
        Version = version;
        ResolucionAprobacionId = resolucionAprobacionId;
        VigenteDesde = vigenteDesde;
        FechaUltimaRevision = fechaUltimaRevision;
        FechaEnvioSeps = fechaEnvioSeps;
        ArchivoId = archivoId;
        _nivelesAprobacion = nivelesAprobacion;
    }

    public Guid VersionManualId { get; }
    public Guid ManualId { get; }
    public int Version { get; }
    public Guid ResolucionAprobacionId { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? FechaUltimaRevision { get; }
    public DateOnly? FechaEnvioSeps { get; }
    public Guid? ArchivoId { get; }
    public IReadOnlyList<NivelAprobacion> NivelesAprobacion => _nivelesAprobacion;

    /// <summary>Crea y valida una versión del manual de crédito con sus niveles de aprobación.</summary>
    public static Resultado<VersionManualCredito> Crear(
        Guid versionManualId,
        Guid manualId,
        int version,
        Guid resolucionAprobacionId,
        DateOnly vigenteDesde,
        IReadOnlyList<NivelAprobacion> nivelesAprobacion,
        DateOnly? fechaUltimaRevision = null,
        DateOnly? fechaEnvioSeps = null,
        Guid? archivoId = null)
    {
        if (versionManualId == Guid.Empty || manualId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-ID",
                "La versión del manual de crédito requiere identificadores válidos de versión y manual.");
        }

        if (version < 1)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-VERSION",
                "El número de versión del manual de crédito debe ser mayor o igual a 1.");
        }

        if (resolucionAprobacionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-RESOLUCION-COMPETENTE",
                "Toda versión del manual de crédito requiere una resolución de aprobación del órgano directivo.");
        }

        if (archivoId is { } idArchivo && idArchivo == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-ID",
                "El identificador del archivo digital del manual no es válido.");
        }

        if (fechaEnvioSeps is { } envio && envio < vigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-FECHAS",
                "La fecha de envío a la SEPS no puede ser anterior a la fecha de vigencia del manual.");
        }

        if (nivelesAprobacion is null || nivelesAprobacion.Count == 0)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-NIVELES",
                "La versión del manual de crédito debe definir al menos un nivel de aprobación.");
        }

        foreach (var nivel in nivelesAprobacion)
        {
            if (nivel.VersionManualId != versionManualId)
            {
                return Error.Funcional(
                    "E-CRE-NIVEL-IDENTIFICADOR",
                    "Todos los niveles de aprobación deben pertenecer a la versión del manual que se registra.");
            }
        }

        return new VersionManualCredito(
            versionManualId,
            manualId,
            version,
            resolucionAprobacionId,
            vigenteDesde,
            fechaUltimaRevision,
            fechaEnvioSeps,
            archivoId,
            [.. nivelesAprobacion]);
    }

    /// <summary>Rehidrata una versión del manual desde persistencia confiable.</summary>
    public static VersionManualCredito Rehidratar(
        Guid versionManualId,
        Guid manualId,
        int version,
        Guid resolucionAprobacionId,
        DateOnly vigenteDesde,
        DateOnly? fechaUltimaRevision,
        DateOnly? fechaEnvioSeps,
        Guid? archivoId,
        IEnumerable<NivelAprobacion> nivelesAprobacion) =>
        new(
            versionManualId,
            manualId,
            version,
            resolucionAprobacionId,
            vigenteDesde,
            fechaUltimaRevision,
            fechaEnvioSeps,
            archivoId,
            [.. nivelesAprobacion]);
}

/// <summary>
/// Raíz de agregado del manual interno de crédito (<c>pla_manual_interno</c> tipo <c>CREDITO</c>
/// y sus versiones <c>pla_version_manual</c>; <c>CU-D12.4</c>, <c>SCRUM-66</c>).
/// El manual se versiona y nunca sobrescribe versiones anteriores.
/// </summary>
public sealed class ManualCredito
{
    public const string TipoCredito = "CREDITO";

    private readonly List<VersionManualCredito> _versiones;

    private ManualCredito(Guid manualId, string tipo, List<VersionManualCredito> versiones)
    {
        ManualId = manualId;
        Tipo = tipo;
        _versiones = versiones;
    }

    public Guid ManualId { get; }
    public string Tipo { get; }
    public IReadOnlyList<VersionManualCredito> Versiones => _versiones;

    /// <summary>Última versión registrada por número de versión, o <c>null</c> si aún no tiene versiones.</summary>
    public VersionManualCredito? UltimaVersion =>
        _versiones.Count == 0
            ? null
            : _versiones.OrderByDescending(static v => v.Version).First();

    /// <summary>Crea la raíz del manual interno de crédito cuando la caja aún no lo posee.</summary>
    public static Resultado<ManualCredito> Crear(Guid manualId)
    {
        if (manualId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-ID",
                "El identificador del manual de crédito es obligatorio.");
        }

        return new ManualCredito(manualId, TipoCredito, []);
    }

    /// <summary>Rehidrata un manual de crédito con su historial completo de versiones.</summary>
    public static ManualCredito Rehidratar(
        Guid manualId,
        string tipo,
        IEnumerable<VersionManualCredito> versiones) =>
        new(manualId, tipo, [.. versiones.OrderBy(static v => v.Version)]);

    /// <summary>
    /// Registra una nueva versión del manual de crédito preservando las versiones previas en el historial
    /// (<c>ManualCredito.nuevaVersion</c>, <c>CU-D12.4</c>).
    /// </summary>
    public Resultado<VersionManualCredito> NuevaVersion(
        Guid versionManualId,
        Guid resolucionAprobacionId,
        DateOnly vigenteDesde,
        IReadOnlyList<NivelAprobacion> nivelesAprobacion,
        DateOnly? fechaUltimaRevision = null,
        DateOnly? fechaEnvioSeps = null,
        Guid? archivoId = null)
    {
        if (UltimaVersion is { } anterior && vigenteDesde < anterior.VigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-VIGENCIA",
                "La fecha de vigencia de la nueva versión no puede ser anterior a la vigencia de la versión previa.");
        }

        var siguienteNumero = UltimaVersion is { } previa ? previa.Version + 1 : 1;
        var nueva = VersionManualCredito.Crear(
            versionManualId,
            ManualId,
            siguienteNumero,
            resolucionAprobacionId,
            vigenteDesde,
            nivelesAprobacion,
            fechaUltimaRevision,
            fechaEnvioSeps,
            archivoId);

        if (nueva.EsFallo)
        {
            return nueva.Error;
        }

        _versiones.Add(nueva.Valor);
        return nueva.Valor;
    }

    /// <summary>Obtiene la versión vigente a una fecha de referencia dada, o <c>null</c> si ninguna rige aún.</summary>
    public VersionManualCredito? VersionVigente(DateOnly fecha) =>
        _versiones
            .Where(v => v.VigenteDesde <= fecha)
            .OrderByDescending(static v => v.VigenteDesde)
            .ThenByDescending(static v => v.Version)
            .FirstOrDefault();

    /// <summary>
    /// Determina el nivel de aprobación aplicable al monto y riesgo solicitados en la versión
    /// indicada o vigente del manual de crédito (<c>ManualCredito.nivelPara</c>; <c>SCRUM-70 / CU-D5.4</c>).
    /// </summary>
    public Resultado<NivelAprobacion> NivelPara(
        Dinero monto,
        NivelRiesgoAprobacion riesgo,
        DateOnly? fechaReferencia = null,
        Guid? versionManualId = null)
    {
        if (monto.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-MONTO-INVALIDO",
                "El monto a evaluar para determinar el nivel de aprobación debe ser mayor que cero.");
        }

        if (!Enum.IsDefined(riesgo))
        {
            return Error.Funcional(
                "E-CRE-NIVEL-RIESGO",
                "El nivel de riesgo indicado para consultar atribuciones de crédito no es válido.");
        }

        VersionManualCredito? version = versionManualId is { } idVersion && idVersion != Guid.Empty
            ? _versiones.FirstOrDefault(v => v.VersionManualId == idVersion)
            : fechaReferencia is { } fecha
                ? VersionVigente(fecha)
                : UltimaVersion;

        if (version is null)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-NO-VIGENTE",
                "No existe una versión aprobada del manual de crédito aplicable para determinar el nivel de aprobación.");
        }

        var nivel = version.NivelesAprobacion
            .Where(n => n.Cubre(monto, riesgo))
            .OrderBy(static n => n.MontoDesde.Centavos)
            .ThenBy(static n => n.MontoHasta?.Centavos ?? long.MaxValue)
            .ThenBy(static n => n.RiesgoMax)
            .ThenBy(static n => n.FirmasRequeridas)
            .FirstOrDefault();

        if (nivel is null)
        {
            return Error.Funcional(
                "E-CRE-NIVEL-NO-ENCONTRADO",
                "El manual de crédito vigente no contempla un nivel de aprobación para el monto y riesgo de la solicitud.");
        }

        return nivel;
    }
}
