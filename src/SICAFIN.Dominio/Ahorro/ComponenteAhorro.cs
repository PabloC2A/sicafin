using System.Globalization;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Productos;


namespace SICAFIN.Dominio.Ahorro;

/// <summary>
/// Versión inmutable de tasa pasiva nominal anual para un componente de ahorro (<c>aho_tasa_ahorro</c>).
/// </summary>
public sealed record TasaAhorro
{
    private const long TasaMaximaMillonesimas = Tasa.MaximoMillonesimas;

    private TasaAhorro(
        Guid tasaId,
        Guid componenteId,
        Tasa tasaNominalAnual,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? resolucionId)
    {
        TasaId = tasaId;
        ComponenteId = componenteId;
        TasaNominalAnual = tasaNominalAnual;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        ResolucionId = resolucionId;
    }

    public Guid TasaId { get; }
    public Guid ComponenteId { get; }
    public Tasa TasaNominalAnual { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private init; }
    public Guid? ResolucionId { get; }

    /// <summary>Crea una versión de tasa pasiva nominal anual (<c>&gt;= 0</c>).</summary>
    public static Resultado<TasaAhorro> Crear(
        Guid tasaId,
        Guid componenteId,
        Tasa tasaNominalAnual,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? resolucionId)
    {
        if (tasaId == Guid.Empty || componenteId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "La tasa de ahorro requiere identificadores válidos.");
        }

        if (resolucionId is { } resId && resId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "El identificador de la resolución de tasa no es válido.");
        }

        if (tasaNominalAnual.Millonesimas < 0 || tasaNominalAnual.Millonesimas > TasaMaximaMillonesimas)
        {
            return Error.Funcional("E-AHO-TASA-INVALIDA",
                "La tasa pasiva nominal anual debe ser mayor o igual a cero.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "Ingrese la fecha de inicio de vigencia de la tasa.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "La fecha fin de vigencia de la tasa no puede ser anterior al inicio.");
        }

        return new TasaAhorro(tasaId, componenteId, tasaNominalAnual, vigenteDesde, vigenteHasta, resolucionId);
    }

    /// <summary>Rehidrata una tasa histórica o vigente desde persistencia.</summary>
    public static TasaAhorro Rehidratar(
        Guid tasaId,
        Guid componenteId,
        long tasaNominalAnualMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        Guid? resolucionId) =>
        new(
            tasaId,
            componenteId,
            Tasa.DeMillonesimas(tasaNominalAnualMillonesimas),
            vigenteDesde,
            vigenteHasta,
            resolucionId);

    internal Resultado<TasaAhorro> CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la tasa ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA",
                "La fecha de cierre de la tasa anterior no puede preceder a su inicio de vigencia.");
        }

        return this with { VigenteHasta = fechaCierre };
    }

    internal bool CubreFecha(DateOnly fecha) =>
        VigenteDesde <= fecha && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    internal bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finNuevo = hasta ?? DateOnly.MaxValue;
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }
}

/// <summary>Resultado de fijar una nueva tasa pasiva: incluye la tasa previa cerrada si existía.</summary>
public sealed record ResultadoFijarTasa(TasaAhorro NuevaTasa, TasaAhorro? TasaAnteriorCerrada);

/// <summary>
/// Configuración técnica de ahorro a la vista asociada al producto (<c>aho_componente_ahorro</c>,
/// ). Rechaza componentes fuera de alcance (<c>FONDO_SOLIDARIO</c>) y
/// componentes eliminados en V1 (<c>ENCAJE</c>, <c>OBLIGATORIO</c>).
/// </summary>
public sealed class ComponenteAhorro
{
    public const string CodigoVistaPorDefecto = "AHORRO_VISTA";

    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;
    private const int LongitudMaximaCodigo = 200;

    private static readonly HashSet<string> CodigosProhibidosV1 = new(StringComparer.Ordinal)
    {
        "ENCAJE",
        "OBLIGATORIO",
    };

    private static readonly HashSet<string> PeriodicidadesPermitidas = new(StringComparer.Ordinal)
    {
        "MENSUAL",
        "QUINCENAL",
        "POR_REUNION",
    };

    private readonly List<TasaAhorro> _tasas;

    private ComponenteAhorro(
        Guid componenteId,
        Guid productoId,
        string codigo,
        bool activo,
        bool retirable,
        Dinero saldoMinimo,
        Dinero? aportePeriodico,
        string? periodicidad,
        Guid? resolucionId,
        IEnumerable<TasaAhorro> tasas)
    {
        ComponenteId = componenteId;
        ProductoId = productoId;
        Codigo = codigo;
        Activo = activo;
        Retirable = retirable;
        SaldoMinimo = saldoMinimo;
        AportePeriodico = aportePeriodico;
        Periodicidad = periodicidad;
        ResolucionId = resolucionId;
        _tasas = [.. tasas.OrderBy(t => t.VigenteDesde)];
    }

    public Guid ComponenteId { get; }
    public Guid ProductoId { get; }
    public string Codigo { get; }
    public bool Activo { get; private set; }
    public bool Retirable { get; }
    public Dinero SaldoMinimo { get; }
    public Dinero? AportePeriodico { get; }
    public string? Periodicidad { get; }
    public Guid? ResolucionId { get; private set; }
    public IReadOnlyList<TasaAhorro> Tasas => _tasas.AsReadOnly();

    /// <summary>Crea el componente técnico único de ahorro a la vista validando y.</summary>
    public static Resultado<ComponenteAhorro> Crear(
        Guid componenteId,
        Guid productoId,
        string codigo,
        bool activo,
        bool retirable,
        Dinero saldoMinimo,
        Dinero? aportePeriodico,
        string? periodicidad,
        Guid? resolucionId)
    {
        if (componenteId == Guid.Empty || productoId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "El componente de ahorro requiere identificadores válidos.");
        }

        if (resolucionId is { } resId && resId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "El identificador de la resolución del componente no es válido.");
        }

        var codigoLimpio = string.IsNullOrWhiteSpace(codigo)
            ? CodigoVistaPorDefecto
            : codigo.Trim().ToUpper(CultureInfo.InvariantCulture);

        if (codigoLimpio.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional("E-AHO-COMPONENTE-INVALIDO", "El código del componente supera los 200 caracteres.");
        }

        if (ProductoFinanciero.EsFueraDeAlcance(codigoLimpio))
        {
            return Error.Funcional("E-AHO-FUERA-ALCANCE",
                "El componente FONDO_SOLIDARIO no se implementa en la V1; todo ahorro del socio ingresa a su cuenta única.");
        }

        if (CodigosProhibidosV1.Contains(codigoLimpio))
        {
            return Error.Funcional("E-AHO-COMPONENTE-INVALIDO",
                "En V1 existe un único producto de ahorro a la vista; no se definen componentes OBLIGATORIO ni ENCAJE.");
        }

        if (saldoMinimo.Centavos < 0 || saldoMinimo.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-SALDO-MINIMO",
                "El saldo mínimo de la cuenta debe ser mayor o igual a cero.");
        }

        var periodicidadLimpia = string.IsNullOrWhiteSpace(periodicidad)
            ? null
            : periodicidad.Trim().ToUpper(CultureInfo.InvariantCulture);

        if (aportePeriodico.HasValue != (periodicidadLimpia is not null))
        {
            return Error.Funcional("E-AHO-APORTE-PERIODICO",
                "El aporte periódico y su periodicidad deben informarse juntos u omitirse ambos en ahorro a la vista.");
        }

        if (aportePeriodico is { } aporte && (aporte.Centavos < 0 || aporte.Centavos > MontoMaximoCentavos))
        {
            return Error.Funcional("E-AHO-APORTE-PERIODICO",
                "El aporte periódico debe ser mayor o igual a cero.");
        }

        if (periodicidadLimpia is not null && !PeriodicidadesPermitidas.Contains(periodicidadLimpia))
        {
            return Error.Funcional("E-AHO-APORTE-PERIODICO",
                "La periodicidad permitida es MENSUAL, QUINCENAL o POR_REUNION.");
        }

        return new ComponenteAhorro(
            componenteId,
            productoId,
            codigoLimpio,
            activo,
            retirable,
            saldoMinimo,
            aportePeriodico,
            periodicidadLimpia,
            resolucionId,
            []);
    }

    /// <summary>Rehidrata un componente de ahorro y sus tasas desde persistencia.</summary>
    public static ComponenteAhorro Rehidratar(
        Guid componenteId,
        Guid productoId,
        string codigo,
        bool activo,
        bool retirable,
        long saldoMinimoCentavos,
        long? aportePeriodicoCentavos,
        string? periodicidad,
        Guid? resolucionId,
        IEnumerable<TasaAhorro> tasas) =>
        new(
            componenteId,
            productoId,
            codigo,
            activo,
            retirable,
            Dinero.DeCentavos(saldoMinimoCentavos),
            aportePeriodicoCentavos is { } centavos ? Dinero.DeCentavos(centavos) : null,
            periodicidad,
            resolucionId,
            tasas);

    /// <summary>
    /// Fija una nueva tasa pasiva nominal anual sin solapamientos (<c>E-DAT-006</c>), cerrando la
    /// versión abierta inmediatamente anterior en <c>vigenteDesde - 1 día</c>.
    /// </summary>
    public Resultado<ResultadoFijarTasa> FijarTasa(Guid tasaId, Tasa tasaNominalAnual, DateOnly vigenteDesde, Guid resolucionId)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "Se requiere la resolución del órgano competente para fijar la tasa.");
        }

        var nuevaTasaResultado = TasaAhorro.Crear(tasaId, ComponenteId, tasaNominalAnual, vigenteDesde, null, resolucionId);
        if (nuevaTasaResultado.EsFallo)
        {
            return nuevaTasaResultado.Error;
        }

        var nuevaTasa = nuevaTasaResultado.Valor;
        TasaAhorro? abierta = null;

        foreach (var existente in _tasas)
        {
            if (existente.VigenteHasta is null && vigenteDesde > existente.VigenteDesde && abierta is null)
            {
                abierta = existente;
                continue;
            }

            if (existente.SeSolapaCon(vigenteDesde, null))
            {
                return Error.Funcional(CodigosError.Dat006,
                    "La vigencia de la nueva tasa se solapa con otra tasa ya registrada.");
            }
        }

        if (abierta is not null)
        {
            var cierre = abierta.CerrarVigencia(vigenteDesde.AddDays(-1));
            if (cierre.EsFallo)
            {
                return cierre.Error;
            }

            _tasas[_tasas.IndexOf(abierta)] = cierre.Valor;
            abierta = cierre.Valor;
        }

        _tasas.Add(nuevaTasa);
        _tasas.Sort((a, b) => a.VigenteDesde.CompareTo(b.VigenteDesde));
        return new ResultadoFijarTasa(nuevaTasa, abierta);
    }

    /// <summary>Actualiza el indicador operativo del componente cuando el producto cambia de estado.</summary>
    public void ActualizarEstadoActivo(bool activo, Guid? resolucionId = null)
    {
        Activo = activo;
        if (resolucionId is { } nuevaResolucion && nuevaResolucion != Guid.Empty)
        {
            ResolucionId = nuevaResolucion;
        }
    }

    /// <summary>Obtiene la tasa pasiva nominal anual vigente en <paramref name="fecha"/>.</summary>
    public TasaAhorro? TasaVigente(DateOnly fecha) =>
        _tasas.LastOrDefault(t => t.CubreFecha(fecha));
}
