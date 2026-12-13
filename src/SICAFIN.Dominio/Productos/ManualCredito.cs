using System.Globalization;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Productos;

/// <summary>
/// Criterio de tasa nominal anual parametrizado dentro de una versión del manual de crédito
/// (<c>cre_criterio_tasa</c>).
/// </summary>
public sealed class CriterioTasa
{
    private CriterioTasa(
        Guid criterioId,
        Guid productoId,
        Guid versionManualId,
        Dinero montoDesde,
        Dinero? montoHasta,
        int plazoDesde,
        int? plazoHasta,
        string tipoGarantia,
        string destino,
        Tasa tasaNominalAnual,
        DateTimeOffset registradoEnUtc)
    {
        CriterioId = criterioId;
        ProductoId = productoId;
        VersionManualId = versionManualId;
        MontoDesde = montoDesde;
        MontoHasta = montoHasta;
        PlazoDesde = plazoDesde;
        PlazoHasta = plazoHasta;
        TipoGarantia = tipoGarantia;
        Destino = destino;
        TasaNominalAnual = tasaNominalAnual;
        RegistradoEnUtc = registradoEnUtc;
    }

    public Guid CriterioId { get; }
    public Guid ProductoId { get; }
    public Guid VersionManualId { get; }
    public Dinero MontoDesde { get; }
    public Dinero? MontoHasta { get; }
    public int PlazoDesde { get; }
    public int? PlazoHasta { get; }
    public string TipoGarantia { get; }
    public string Destino { get; }
    public Tasa TasaNominalAnual { get; }
    public DateTimeOffset RegistradoEnUtc { get; }

    /// <summary>Rehidrata un criterio de tasa desde <c>cre_criterio_tasa</c>.</summary>
    public static CriterioTasa Rehidratar(
        Guid criterioId,
        Guid productoId,
        Guid versionManualId,
        long montoDesdeCentavos,
        long? montoHastaCentavos,
        int plazoDesde,
        int? plazoHasta,
        string tipoGarantia,
        string destino,
        long tasaNominalAnualMillonesimas,
        DateTimeOffset registradoEnUtc) =>
        new(
            criterioId,
            productoId,
            versionManualId,
            Dinero.DeCentavos(montoDesdeCentavos),
            montoHastaCentavos is { } h ? Dinero.DeCentavos(h) : null,
            plazoDesde,
            plazoHasta,
            tipoGarantia,
            destino,
            Tasa.DeMillonesimas(tasaNominalAnualMillonesimas),
            registradoEnUtc.ToUniversalTime());

    internal bool EsValido() =>
        CriterioId != Guid.Empty && ProductoId != Guid.Empty && VersionManualId != Guid.Empty
        && MontoDesde.Centavos is >= 0 and <= Dinero.MaximoCentavos
        && (MontoHasta is null || (MontoHasta >= MontoDesde && MontoHasta.Value.Centavos <= Dinero.MaximoCentavos))
        && PlazoDesde >= 0 && (PlazoHasta is null || PlazoHasta >= PlazoDesde)
        && TipoGarantia is "GQ" or "GR" && !string.IsNullOrWhiteSpace(Destino) && Destino.Length <= 200
        && TasaNominalAnual.Millonesimas is >= 0 and <= Tasa.MaximoMillonesimas && RegistradoEnUtc != default;

    /// <summary>Indica si el criterio aplica al producto, monto, plazo, garantía y destino indicados.</summary>
    public bool Cubre(
        Guid productoId,
        Dinero monto,
        int plazoMeses,
        string tipoGarantia,
        string? destino)
    {
        if (ProductoId != productoId)
        {
            return false;
        }

        if (monto < MontoDesde || (MontoHasta is { } maxMonto && monto > maxMonto))
        {
            return false;
        }

        if (plazoMeses < PlazoDesde || (PlazoHasta is { } maxPlazo && plazoMeses > maxPlazo))
        {
            return false;
        }

        if (!string.Equals(TipoGarantia, tipoGarantia, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var destinoCriterio = Destino.Trim();
        if (string.Equals(destinoCriterio, "TODOS", StringComparison.OrdinalIgnoreCase)
            || string.Equals(destinoCriterio, "*", StringComparison.Ordinal))
        {
            return true;
        }

        return string.Equals(destinoCriterio, destino?.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Versión inmutable e histórica del manual de crédito (<c>pla_version_manual</c>).
/// </summary>
public sealed class VersionManualCredito
{
    private readonly List<NivelAprobacion> _nivelesAprobacion;
    private readonly List<CriterioTasa> _criteriosTasa;

    private VersionManualCredito(
        Guid versionManualId,
        Guid manualId,
        int version,
        Guid resolucionAprobacionId,
        DateOnly vigenteDesde,
        DateOnly? fechaUltimaRevision,
        DateOnly? fechaEnvioSeps,
        Guid? archivoId,
        List<NivelAprobacion> nivelesAprobacion,
        List<CriterioTasa> criteriosTasa)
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
        _criteriosTasa = criteriosTasa;
    }

    public Guid VersionManualId { get; }
    public Guid ManualId { get; }
    public int Version { get; }
    public Guid ResolucionAprobacionId { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? FechaUltimaRevision { get; }
    public DateOnly? FechaEnvioSeps { get; }
    public Guid? ArchivoId { get; }
    public IReadOnlyList<NivelAprobacion> NivelesAprobacion => _nivelesAprobacion.AsReadOnly();
    public IReadOnlyList<CriterioTasa> CriteriosTasa => _criteriosTasa.AsReadOnly();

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
        Guid? archivoId = null,
        IEnumerable<CriterioTasa>? criteriosTasa = null)
    {
        if (versionManualId == Guid.Empty || manualId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-MANUAL-ID",
                "La versión del manual de crédito requiere identificadores válidos de versión y manual.");
        }

        if (version < 1 || vigenteDesde == default)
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

        var niveles = new HashSet<Guid>();
        foreach (var nivel in nivelesAprobacion)
        {
            if (nivel is null || nivel.VersionManualId != versionManualId || nivel.NivelId == Guid.Empty || !niveles.Add(nivel.NivelId))
            {
                return Error.Funcional(
                    "E-CRE-NIVEL-IDENTIFICADOR",
                    "Todos los niveles de aprobación deben pertenecer a la versión del manual que se registra.");
            }
        }

        var criterios = criteriosTasa?.ToList() ?? [];
        var identidades = new HashSet<Guid>();
        foreach (var criterio in criterios)
        {
            if (criterio is null || criterio.VersionManualId != versionManualId || !identidades.Add(criterio.CriterioId)
                || !criterio.EsValido())
            {
                return Error.Funcional("E-CRE-CRITERIO-TASA", "Revise la versión, identidad y límites de los criterios de tasa.");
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
            [.. nivelesAprobacion],
            criterios);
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
        IEnumerable<NivelAprobacion> nivelesAprobacion,
        IEnumerable<CriterioTasa>? criteriosTasa = null) =>
        new(
            versionManualId,
            manualId,
            version,
            resolucionAprobacionId,
            vigenteDesde,
            fechaUltimaRevision,
            fechaEnvioSeps,
            archivoId,
            [.. nivelesAprobacion],
            [.. criteriosTasa ?? []]);
}

/// <summary>
/// Raíz de agregado del manual interno de crédito (<c>pla_manual_interno</c> tipo <c>CREDITO</c>
/// y sus versiones <c>pla_version_manual</c>).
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
    public IReadOnlyList<VersionManualCredito> Versiones => _versiones.AsReadOnly();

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
    /// (<c>ManualCredito.nuevaVersion</c>).
    /// </summary>
    public Resultado<VersionManualCredito> NuevaVersion(
        Guid versionManualId,
        Guid resolucionAprobacionId,
        DateOnly vigenteDesde,
        IReadOnlyList<NivelAprobacion> nivelesAprobacion,
        DateOnly? fechaUltimaRevision = null,
        DateOnly? fechaEnvioSeps = null,
        Guid? archivoId = null,
        IEnumerable<CriterioTasa>? criteriosTasa = null)
    {
        if (_versiones.Any(v => v.VersionManualId == versionManualId) || UltimaVersion?.Version == int.MaxValue)
        {
            return Error.Funcional("E-CRE-MANUAL-VERSION", "La identidad de versión ya existe o se agotó el correlativo.");
        }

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
            archivoId,
            criteriosTasa);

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
    /// indicada o vigente del manual de crédito (<c>ManualCredito.nivelPara</c>).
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

    /// <summary>
    /// Determina la tasa nominal anual que fija el manual aprobado para las condiciones de la operación
    /// y verifica que no supere la máxima vigente del segmento (<c>ManualCredito.tasaPara</c>).
    /// </summary>
    public Resultado<Tasa> TasaPara(
        ProductoCredito producto,
        Dinero monto,
        int plazoMeses,
        string? claseGarantia = null,
        string? destino = null,
        DateOnly? fechaReferencia = null,
        Guid? versionManualId = null,
        SegmentoCredito? segmento = null)
    {
        ArgumentNullException.ThrowIfNull(producto);

        if (monto.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CRE-MONTO-INVALIDO",
                "El monto a evaluar para determinar la tasa del manual debe ser mayor que cero.");
        }

        if (plazoMeses <= 0)
        {
            return Error.Funcional(
                "E-CRE-PLAZO-INVALIDO",
                "El plazo en meses debe ser mayor que cero.");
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
                "No existe una versión aprobada del manual de crédito para determinar la tasa aplicable.");
        }

        var criteriosProducto = version.CriteriosTasa
            .Where(c => c.ProductoId == producto.ProductoId)
            .ToArray();

        Tasa tasaNominal;
        if (criteriosProducto.Length > 0)
        {
            var tipoGarantia = string.IsNullOrWhiteSpace(claseGarantia)
                ? "GQ"
                : claseGarantia.Trim().ToUpper(CultureInfo.InvariantCulture);

            var criterio = criteriosProducto
                .Where(c => c.Cubre(producto.ProductoId, monto, plazoMeses, tipoGarantia, destino))
                .OrderBy(static c => string.Equals(c.Destino.Trim(), "TODOS", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(c.Destino.Trim(), "*", StringComparison.Ordinal) ? 1 : 0)
                .ThenBy(static c => c.MontoHasta?.Centavos ?? long.MaxValue)
                .ThenBy(static c => c.PlazoHasta ?? int.MaxValue)
                .ThenByDescending(static c => c.RegistradoEnUtc)
                .FirstOrDefault();

            if (criterio is null)
            {
                return Error.Funcional(
                    "E-CRE-TASA-CRITERIO-NO-ENCONTRADO",
                    "El manual de crédito vigente no define una tasa para el monto, plazo y garantía solicitados.");
            }

            tasaNominal = criterio.TasaNominalAnual;
        }
        else
        {
            tasaNominal = producto.TasaNominalAnual;
        }

        if (tasaNominal.Millonesimas <= 0)
        {
            return Error.Funcional(
                "E-CRE-TASA-INVALIDA",
                "La tasa nominal anual fijada en el manual de crédito debe ser mayor que cero.");
        }

        if (segmento is not null && fechaReferencia is { } fechaRef)
        {
            var verificacion = segmento.VerificarTasaNominalPermitida(tasaNominal, fechaRef);
            if (verificacion.EsFallo)
            {
                return verificacion.Error;
            }
        }

        return tasaNominal;
    }
}
