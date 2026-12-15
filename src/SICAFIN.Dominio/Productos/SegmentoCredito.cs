using System.Globalization;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Productos;

/// <summary>
/// Versión inmutable de tasa efectiva máxima para un segmento de crédito (<c>cre_tasa_maxima</c>,
/// ).
/// </summary>
public sealed class TasaMaxima
{
    public const long TasaMaximaMillonesimas = Tasa.MaximoMillonesimas;

    private TasaMaxima(
        Guid tasaMaximaId,
        Guid segmentoId,
        Guid normaId,
        Tasa tasaEfectivaMaxima,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn)
    {
        TasaMaximaId = tasaMaximaId;
        SegmentoId = segmentoId;
        NormaId = normaId;
        TasaEfectivaMaxima = tasaEfectivaMaxima;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        RegistradoEn = registradoEn;
    }

    public Guid TasaMaximaId { get; }
    public Guid SegmentoId { get; }
    public Guid NormaId { get; }
    public Tasa TasaEfectivaMaxima { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public DateTimeOffset RegistradoEn { get; }

    /// <summary>Crea una versión de tasa efectiva máxima validando rango y fechas.</summary>
    public static Resultado<TasaMaxima> Crear(
        Guid tasaMaximaId,
        Guid segmentoId,
        Guid normaId,
        Tasa tasaEfectivaMaxima,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn,
        DateOnly? normaVigenteDesde = null)
    {
        if (tasaMaximaId == Guid.Empty || segmentoId == Guid.Empty || normaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "La tasa máxima requiere identificadores válidos de tasa, segmento y norma.");
        }

        if (tasaEfectivaMaxima.Millonesimas < 0 || tasaEfectivaMaxima.Millonesimas > TasaMaximaMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-TASA-MAXIMA-INVALIDA",
                "La tasa efectiva máxima debe ser mayor o igual a cero y no superar el límite permitido.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional(
                "E-CRE-TASA-VIGENCIA",
                "La fecha de inicio de vigencia de la tasa máxima es obligatoria.");
        }

        if (normaVigenteDesde is { } inicioNorma && vigenteDesde < inicioNorma)
        {
            return Error.Funcional(
                CodigosError.Reg010,
                "La tasa máxima no puede entrar en vigor antes que su norma. Ajuste la fecha de inicio.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-TASA-VIGENCIA",
                "La fecha de fin de vigencia no puede preceder al inicio de la tasa máxima.");
        }

        return new TasaMaxima(
            tasaMaximaId,
            segmentoId,
            normaId,
            tasaEfectivaMaxima,
            vigenteDesde,
            vigenteHasta,
            registradoEn.ToUniversalTime());
    }

    /// <summary>Rehidrata una tasa máxima existente desde <c>cre_tasa_maxima</c>.</summary>
    public static TasaMaxima Rehidratar(
        Guid tasaMaximaId,
        Guid segmentoId,
        Guid normaId,
        long tasaEfectivaMaximaMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn) =>
        new(
            tasaMaximaId,
            segmentoId,
            normaId,
            Tasa.DeMillonesimas(tasaEfectivaMaximaMillonesimas),
            vigenteDesde,
            vigenteHasta,
            registradoEn.ToUniversalTime());

    internal TasaMaxima Copiar() =>
        new(TasaMaximaId, SegmentoId, NormaId, TasaEfectivaMaxima, VigenteDesde, VigenteHasta, RegistradoEn);

    internal Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia de la tasa máxima ya está cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-TASA-VIGENCIA",
                "La fecha de cierre no puede preceder al inicio de vigencia de la tasa máxima.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    internal bool CubreFecha(DateOnly fecha) =>
        VigenteDesde <= fecha && (VigenteHasta is null || VigenteHasta.Value >= fecha);

    internal bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finNuevo = hasta ?? DateOnly.MaxValue;
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }
}

/// <summary>Resultado de fijar una nueva tasa máxima en un segmento de crédito.</summary>
public sealed record ResultadoFijarTasaMaxima(
    TasaMaxima NuevaTasa,
    TasaMaxima? TasaAnteriorCerrada);

/// <summary>
/// Segmento de crédito regulado con sus versiones históricas y vigentes de tasa efectiva máxima
/// (<c>cre_segmento_credito</c>, <c>cre_tasa_maxima</c>).
/// </summary>
public sealed class SegmentoCredito
{
    public const int LongitudMaximaTexto = 200;

    private readonly List<TasaMaxima> _tasasMaximas;

    private SegmentoCredito(
        Guid segmentoId,
        string codigo,
        string nombre,
        IEnumerable<TasaMaxima> tasasMaximas)
    {
        SegmentoId = segmentoId;
        Codigo = codigo;
        Nombre = nombre;
        _tasasMaximas = [.. tasasMaximas.OrderBy(static t => t.VigenteDesde).Select(static t => t.Copiar())];
    }

    public Guid SegmentoId { get; }
    public string Codigo { get; }
    public string Nombre { get; }
    public IReadOnlyList<TasaMaxima> TasasMaximas => _tasasMaximas.AsReadOnly();

    /// <summary>Crea un segmento de crédito con validaciones de código y nombre.</summary>
    public static Resultado<SegmentoCredito> Crear(
        Guid segmentoId,
        string codigo,
        string nombre,
        IEnumerable<TasaMaxima>? tasasMaximas = null)
    {
        if (segmentoId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-IDENTIFICADOR", "El identificador del segmento de crédito es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(codigo))
        {
            return Error.Funcional("E-CRE-SEGMENTO-CODIGO", "El código del segmento de crédito es obligatorio.");
        }

        var codigoLimpio = codigo.Trim().ToUpper(CultureInfo.InvariantCulture);
        if (codigoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-CODIGO",
                $"El código del segmento no supera {LongitudMaximaTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(nombre))
        {
            return Error.Funcional("E-CRE-SEGMENTO-NOMBRE", "El nombre del segmento de crédito es obligatorio.");
        }

        var nombreLimpio = nombre.Trim();
        if (nombreLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-NOMBRE",
                $"El nombre del segmento no supera {LongitudMaximaTexto} caracteres.");
        }

        var historial = (tasasMaximas ?? []).OrderBy(static t => t?.VigenteDesde).ToArray();
        var ids = new HashSet<Guid>();
        TasaMaxima? anterior = null;
        foreach (var tasa in historial)
        {
            if (tasa is null || tasa.SegmentoId != segmentoId || tasa.TasaMaximaId == Guid.Empty
                || !ids.Add(tasa.TasaMaximaId) || !new RangoVigencia(tasa.VigenteDesde, tasa.VigenteHasta).EsValido
                || tasa.TasaEfectivaMaxima.Millonesimas is < 0 or > Tasa.MaximoMillonesimas
                || anterior?.SeSolapaCon(tasa.VigenteDesde, tasa.VigenteHasta) == true)
            {
                return Error.Funcional(CodigosError.Dat006, "El historial del segmento contiene tasas inválidas o solapadas.");
            }

            anterior = tasa;
        }

        return new SegmentoCredito(segmentoId, codigoLimpio, nombreLimpio, historial);
    }

    /// <summary>Rehidrata un segmento de crédito y sus tasas máximas desde persistencia.</summary>
    public static SegmentoCredito Rehidratar(
        Guid segmentoId,
        string codigo,
        string nombre,
        IEnumerable<TasaMaxima> tasasMaximas) =>
        new(segmentoId, codigo, nombre, tasasMaximas);

    /// <summary>Devuelve la tasa efectiva máxima vigente en <paramref name="fecha"/>, o <c>null</c>.</summary>
    public Tasa? TasaMaximaVigente(DateOnly fecha) =>
        _tasasMaximas.LastOrDefault(t => t.CubreFecha(fecha))?.TasaEfectivaMaxima;

    /// <summary>
    /// Verifica que exista una tasa efectiva máxima vigente en <paramref name="fecha"/> y que
    /// <paramref name="tasaEfectivaPropuesta"/> no la supere.
    /// </summary>
    public Resultado<Tasa> VerificarTasaPermitida(Tasa tasaEfectivaPropuesta, DateOnly fecha)
    {
        if (fecha == default)
        {
            return Error.Funcional(
                "E-CRE-TASA-VIGENCIA",
                "La fecha operativa para verificar la tasa máxima del segmento es obligatoria.");
        }

        if (tasaEfectivaPropuesta.Millonesimas is < 0 or > Tasa.MaximoMillonesimas)
        {
            return Error.Funcional("E-CRE-TASA-MAXIMA-INVALIDA", "La tasa propuesta está fuera del rango permitido.");
        }

        if (TasaMaximaVigente(fecha) is not { } tasaMaxima)
        {
            return Error.Funcional(
                "E-CRE-TASA-MAXIMA-NO-VIGENTE",
                $"El segmento de crédito '{Codigo}' no registra una tasa efectiva máxima vigente en la fecha {fecha:yyyy-MM-dd}.");
        }

        if (tasaEfectivaPropuesta > tasaMaxima)
        {
            return Error.Funcional(
                "E-CRE-TASA-SUPERA-MAXIMA",
                $"La tasa efectiva anual ({tasaEfectivaPropuesta}) supera la tasa efectiva máxima vigente ({tasaMaxima}) del segmento '{Codigo}'.");
        }

        return tasaMaxima;
    }

    /// <summary>
    /// Convierte una tasa nominal anual (TNA) a tasa efectiva anual (TEA) según la frecuencia de
    /// capitalización y verifica que no supere la tasa efectiva máxima vigente del segmento.
    /// </summary>
    public Resultado<Tasa> VerificarTasaNominalPermitida(
        Tasa tasaNominalAnual,
        DateOnly fecha,
        int periodosPorAnio = 12)
    {
        var teaRes = tasaNominalAnual.ATasaEfectivaAnual(periodosPorAnio);
        if (teaRes.EsFallo)
        {
            return teaRes.Error;
        }

        return VerificarTasaPermitida(teaRes.Valor, fecha);
    }

    /// <summary>
    /// Fija una nueva versión de tasa efectiva máxima sin sobrescribir ni solapar las anteriores
    /// (<c>SegmentoCredito.fijarTasaMaxima</c>, <c>E-DAT-006</c>).
    /// </summary>
    public Resultado<ResultadoFijarTasaMaxima> FijarTasaMaxima(
        Guid tasaMaximaId,
        Tasa tasa,
        DateOnly desde,
        Guid normaId,
        DateTimeOffset registradoEn,
        DateOnly? normaVigenteDesde = null)
    {
        var creacion = TasaMaxima.Crear(
            tasaMaximaId,
            SegmentoId,
            normaId,
            tasa,
            desde,
            vigenteHasta: null,
            registradoEn,
            normaVigenteDesde);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nueva = creacion.Valor;
        TasaMaxima? abiertaParaCerrar = null;

        foreach (var existente in _tasasMaximas)
        {
            if (existente.TasaMaximaId == tasaMaximaId)
            {
                return Error.Funcional(CodigosError.Dat006, "La tasa máxima ya está registrada en este segmento.");
            }

            if (existente.VigenteHasta is null && desde > existente.VigenteDesde && abiertaParaCerrar is null)
            {
                abiertaParaCerrar = existente;
                continue;
            }

            if (existente.SeSolapaCon(desde, null))
            {
                return Error.Funcional(
                    CodigosError.Dat006,
                    "La vigencia de la nueva tasa máxima se superpone con otra versión del segmento.");
            }
        }

        if (abiertaParaCerrar is not null)
        {
            var cierre = abiertaParaCerrar.CerrarVigencia(desde.AddDays(-1));
            if (cierre.EsFallo)
            {
                return cierre.Error;
            }
        }

        _tasasMaximas.Add(nueva);
        _tasasMaximas.Sort(static (a, b) => a.VigenteDesde.CompareTo(b.VigenteDesde));
        return new ResultadoFijarTasaMaxima(nueva, abiertaParaCerrar);
    }
}
