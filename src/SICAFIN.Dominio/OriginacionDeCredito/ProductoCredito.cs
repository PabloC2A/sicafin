using System.Globalization;
using SICAFIN.Dominio.Ahorro;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.CreditoYCobranza;

namespace SICAFIN.Dominio.OriginacionDeCredito;

/// <summary>Métodos de amortización admitidos para productos de crédito en <c>cre_producto_credito</c>.</summary>
public enum MetodoAmortizacion
{
    Frances,
    Aleman,
}

/// <summary>
/// Perfil elegible del sujeto de crédito para un producto (<c>cre_perfil_sujeto_credito</c>, <c>CU-D12.2</c>).
/// </summary>
public sealed record PerfilSujetoCredito
{
    public const int LongitudMaximaActividades = 2000;
    public const int LongitudMaximaGenero = 30;
    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private PerfilSujetoCredito(
        Guid perfilSujetoId,
        Guid productoId,
        int edadMin,
        int edadMax,
        string actividades,
        string genero,
        Dinero ingresoMinimo)
    {
        PerfilSujetoId = perfilSujetoId;
        ProductoId = productoId;
        EdadMin = edadMin;
        EdadMax = edadMax;
        Actividades = actividades;
        Genero = genero;
        IngresoMinimo = ingresoMinimo;
    }

    public Guid PerfilSujetoId { get; }
    public Guid ProductoId { get; }
    public int EdadMin { get; }
    public int EdadMax { get; }
    public string Actividades { get; }
    public string Genero { get; }
    public Dinero IngresoMinimo { get; }

    /// <summary>Crea y valida un perfil de sujeto de crédito.</summary>
    public static Resultado<PerfilSujetoCredito> Crear(
        Guid perfilSujetoId,
        Guid productoId,
        int edadMin,
        int edadMax,
        string actividades,
        string? genero,
        Dinero ingresoMinimo)
    {
        if (perfilSujetoId == Guid.Empty || productoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "El perfil de sujeto de crédito requiere identificadores válidos de perfil y producto.");
        }

        if (edadMin < 0 || edadMax < edadMin)
        {
            return Error.Funcional(
                "E-CRE-PERFIL-EDAD",
                "El rango de edad del perfil de sujeto de crédito no es válido.");
        }

        var actividadesLimpias = (actividades ?? string.Empty).Trim();
        if (actividadesLimpias.Length == 0 || actividadesLimpias.Length > LongitudMaximaActividades)
        {
            return Error.Funcional(
                "E-CRE-PERFIL-DATOS",
                $"Las actividades del perfil son obligatorias y no superan {LongitudMaximaActividades} caracteres.");
        }

        var generoLimpio = string.IsNullOrWhiteSpace(genero)
            ? "TODOS"
            : genero.Trim().ToUpper(CultureInfo.InvariantCulture);
        if (generoLimpio.Length > LongitudMaximaGenero)
        {
            return Error.Funcional(
                "E-CRE-PERFIL-DATOS",
                $"El género del perfil no puede superar {LongitudMaximaGenero} caracteres.");
        }

        if (ingresoMinimo.Centavos < 0 || ingresoMinimo.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-PERFIL-INGRESO",
                "El ingreso mínimo del perfil debe ser mayor o igual a cero.");
        }

        return new PerfilSujetoCredito(
            perfilSujetoId,
            productoId,
            edadMin,
            edadMax,
            actividadesLimpias,
            generoLimpio,
            ingresoMinimo);
    }

    /// <summary>Rehidrata un perfil de sujeto de crédito desde <c>cre_perfil_sujeto_credito</c>.</summary>
    public static PerfilSujetoCredito Rehidratar(
        Guid perfilSujetoId,
        Guid productoId,
        int edadMin,
        int edadMax,
        string actividades,
        string genero,
        long ingresoMinimoCentavos) =>
        new(
            perfilSujetoId,
            productoId,
            edadMin,
            edadMax,
            actividades,
            genero,
            Dinero.DeCentavos(ingresoMinimoCentavos));

    /// <summary>Indica si una persona cumple la edad e ingreso mínimo del perfil.</summary>
    public bool Admite(int edad, Dinero ingresoMensual, string? generoPersona = null)
    {
        if (edad < EdadMin || edad > EdadMax || ingresoMensual < IngresoMinimo)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(Genero) ||
            string.Equals(Genero, "TODOS", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(generoPersona))
        {
            return true;
        }

        return string.Equals(Genero, generoPersona.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Raíz de agregado de producto de crédito (<c>cmp_producto_financiero</c> + <c>cre_producto_credito</c>,
/// <c>CU-D12.2</c>, <c>SCRUM-64</c>): valida la tasa frente a la máxima vigente del segmento, montos en
/// centavos, plazos, encaje, perfiles de sujeto, orden de imputación (<c>DEC-27</c>) y ciclo de vida <c>ES-14</c>.
/// </summary>
public sealed class ProductoCredito
{
    public const long MontoMaximoCentavos = Dinero.MaximoCentavos;
    public const long TasaMaximaMillonesimas = Tasa.MaximoMillonesimas;
    public const long PorcentajeCienMillonesimas = 1_000_000L;
    public const int LongitudMaximaTexto = 200;
    public const int AntiguedadMinimaMesesDefecto = 3;
    public const int MaxCreditosSimultaneosDefecto = 2;

    private readonly List<PerfilSujetoCredito> _perfilesSujeto;
    private readonly List<OrdenImputacion> _ordenesImputacion;
    private readonly List<RequisitoDocumental> _requisitosDocumentales;

    private ProductoCredito(
        Guid productoId,
        string codigo,
        string nombre,
        EstadoProductoFinanciero estado,
        Guid segmentoId,
        MetodoAmortizacion metodo,
        Tasa tasaNominalAnual,
        Dinero montoMinimo,
        Dinero montoMaximo,
        int plazoMaxMeses,
        Tasa pctEncaje,
        int garantesRequeridos,
        Guid? resolucionId,
        Guid? evaluacionRiesgoId,
        EvaluacionRiesgoProducto? evaluacionRiesgo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        IEnumerable<PerfilSujetoCredito> perfilesSujeto,
        IEnumerable<OrdenImputacion> ordenesImputacion,
        IEnumerable<RequisitoDocumental> requisitosDocumentales)
    {
        ProductoId = productoId;
        Codigo = codigo;
        Nombre = nombre;
        Estado = estado;
        SegmentoId = segmentoId;
        Metodo = metodo;
        TasaNominalAnual = tasaNominalAnual;
        MontoMinimo = montoMinimo;
        MontoMaximo = montoMaximo;
        PlazoMaxMeses = plazoMaxMeses;
        PctEncaje = pctEncaje;
        GarantesRequeridos = garantesRequeridos;
        ResolucionId = resolucionId;
        EvaluacionRiesgoId = evaluacionRiesgoId;
        EvaluacionRiesgo = evaluacionRiesgo;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        _perfilesSujeto = [.. perfilesSujeto];
        _ordenesImputacion = [.. ordenesImputacion];
        _requisitosDocumentales = [.. requisitosDocumentales];
    }

    public Guid ProductoId { get; }
    public string Codigo { get; }
    public string Nombre { get; }
    public EstadoProductoFinanciero Estado { get; private set; }
    public Guid SegmentoId { get; }
    public MetodoAmortizacion Metodo { get; }
    public Tasa TasaNominalAnual { get; }
    public Dinero MontoMinimo { get; }
    public Dinero MontoMaximo { get; }
    public int PlazoMaxMeses { get; }
    public Tasa PctEncaje { get; }
    public int GarantesRequeridos { get; }
    public Guid? ResolucionId { get; private set; }
    public Guid? EvaluacionRiesgoId { get; private set; }
    public EvaluacionRiesgoProducto? EvaluacionRiesgo { get; private set; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public IReadOnlyList<PerfilSujetoCredito> PerfilesSujeto => _perfilesSujeto.AsReadOnly();
    public IReadOnlyList<OrdenImputacion> OrdenesImputacion => _ordenesImputacion.AsReadOnly();
    public IReadOnlyList<RequisitoDocumental> RequisitosDocumentales => _requisitosDocumentales.AsReadOnly();

    /// <summary>
    /// Crea un producto de crédito en estado inicial <c>EN_EVALUACION</c> validando todas sus invariantes
    /// y la tasa frente a la tasa máxima vigente del <paramref name="segmento"/>.
    /// </summary>
    public static Resultado<ProductoCredito> Crear(
        Guid productoId,
        string codigo,
        string nombre,
        SegmentoCredito segmento,
        MetodoAmortizacion metodo,
        Tasa tasaNominalAnual,
        Dinero montoMinimo,
        Dinero montoMaximo,
        int plazoMaxMeses,
        Tasa pctEncaje,
        int garantesRequeridos,
        DateOnly vigenteDesde,
        DateOnly fechaReferenciaTasa,
        Guid resolucionId,
        IEnumerable<PerfilSujetoCredito>? perfilesSujeto = null,
        IEnumerable<OrdenImputacion>? ordenesImputacion = null,
        IEnumerable<RequisitoDocumental>? requisitosDocumentales = null)
    {
        ArgumentNullException.ThrowIfNull(segmento);

        if (productoId == Guid.Empty || resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "El producto de crédito y su resolución requieren identificadores válidos.");
        }

        var codigoLimpio = (codigo ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture);
        if (codigoLimpio.Length == 0 || codigoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-CODIGO-INVALIDO",
                $"Ingrese un código de producto de crédito válido de hasta {LongitudMaximaTexto} caracteres.");
        }

        var nombreLimpio = (nombre ?? string.Empty).Trim();
        if (nombreLimpio.Length == 0 || nombreLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CRE-NOMBRE-INVALIDO",
                $"Ingrese un nombre de producto de crédito válido de hasta {LongitudMaximaTexto} caracteres.");
        }

        if (ProductoFinanciero.EsFueraDeAlcance(codigoLimpio) || ProductoFinanciero.EsFueraDeAlcance(nombreLimpio))
        {
            return Error.Funcional(
                "E-CRE-FUERA-ALCANCE",
                "Los fondos mortuorios, ruedas y grupos solidarios quedan fuera del alcance V1 de productos de crédito.");
        }

        if (!Enum.IsDefined(metodo))
        {
            return Error.Funcional(
                "E-CRE-METODO-INVALIDO",
                "El método de amortización debe ser FRANCES o ALEMAN.");
        }

        if (montoMinimo.Centavos < 0 || montoMinimo.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-MONTO-INVALIDO",
                "El monto mínimo del producto de crédito debe ser mayor o igual a cero.");
        }

        if (montoMaximo.Centavos <= 0 || montoMaximo.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional(
                "E-CRE-MONTO-INVALIDO",
                "El monto máximo del producto de crédito debe ser mayor a cero.");
        }

        if (montoMaximo < montoMinimo)
        {
            return Error.Funcional(
                "E-CRE-MONTO-INVALIDO",
                "El monto máximo del producto de crédito no puede ser menor que el monto mínimo.");
        }

        if (plazoMaxMeses <= 0)
        {
            return Error.Funcional(
                "E-CRE-PLAZO-INVALIDO",
                "El plazo máximo en meses debe ser mayor a cero.");
        }

        if (tasaNominalAnual.Millonesimas < 0 || tasaNominalAnual.Millonesimas > TasaMaximaMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-TASA-INVALIDA",
                "La tasa nominal anual debe ser mayor o igual a cero y no superar el límite admitido.");
        }

        if (pctEncaje.Millonesimas < 0 || pctEncaje.Millonesimas > PorcentajeCienMillonesimas)
        {
            return Error.Funcional(
                "E-CRE-ENCAJE-INVALIDO",
                "El porcentaje de encaje debe estar entre 0 % y 100 %.");
        }

        if (garantesRequeridos < 0)
        {
            return Error.Funcional(
                "E-CRE-GARANTES-INVALIDO",
                "La cantidad de garantes requeridos no puede ser negativa.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional(
                "E-CRE-FECHA-INVALIDA",
                "Ingrese la fecha de inicio de vigencia del producto de crédito.");
        }

        var validacionTasa = segmento.VerificarTasaNominalPermitida(tasaNominalAnual, fechaReferenciaTasa);
        if (validacionTasa.EsFallo)
        {
            return validacionTasa.Error;
        }

        var listaPerfiles = perfilesSujeto?.ToList() ?? [];
        if (listaPerfiles.Any(p => p.ProductoId != productoId))
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "Todos los perfiles de sujeto deben corresponder al producto de crédito.");
        }

        var listaOrdenes = ordenesImputacion?.ToList() ?? [];
        if (listaOrdenes.Any(o => o.ProductoId != productoId))
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "Todas las posiciones de imputación deben corresponder al producto de crédito.");
        }

        var validacionOrdenes = ValidarOrdenesImputacion(listaOrdenes);
        if (validacionOrdenes.EsFallo)
        {
            return validacionOrdenes.Error;
        }

        var listaRequisitos = requisitosDocumentales?.ToList() ?? [];
        if (listaRequisitos.Any(r => r.ProductoId != productoId))
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "Todos los requisitos documentales deben corresponder al producto de crédito.");
        }

        return new ProductoCredito(
            productoId,
            codigoLimpio,
            nombreLimpio,
            EstadoProductoFinanciero.EnEvaluacion,
            segmento.SegmentoId,
            metodo,
            tasaNominalAnual,
            montoMinimo,
            montoMaximo,
            plazoMaxMeses,
            pctEncaje,
            garantesRequeridos,
            resolucionId,
            null,
            null,
            vigenteDesde,
            null,
            listaPerfiles,
            listaOrdenes.OrderBy(static o => o.CanalId).ThenBy(static o => o.Orden),
            listaRequisitos);
    }

    /// <summary>Rehidrata un producto de crédito persistido.</summary>
    public static ProductoCredito Rehidratar(
        Guid productoId,
        string codigo,
        string nombre,
        string estado,
        Guid segmentoId,
        string metodo,
        long tasaNominalAnualMillonesimas,
        long montoMinimoCentavos,
        long montoMaximoCentavos,
        int plazoMaxMeses,
        long pctEncajeMillonesimas,
        int garantesRequeridos,
        Guid? resolucionId,
        Guid? evaluacionRiesgoId,
        EvaluacionRiesgoProducto? evaluacionRiesgo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        IEnumerable<PerfilSujetoCredito>? perfilesSujeto = null,
        IEnumerable<OrdenImputacion>? ordenesImputacion = null,
        IEnumerable<RequisitoDocumental>? requisitosDocumentales = null)
    {
        var estadoEnum = estado switch
        {
            "EN_EVALUACION" => EstadoProductoFinanciero.EnEvaluacion,
            "ACTIVO" => EstadoProductoFinanciero.Activo,
            "SUSPENDIDO" => EstadoProductoFinanciero.Suspendido,
            "RETIRADO" => EstadoProductoFinanciero.Retirado,
            _ => throw new InvalidOperationException($"Estado de producto de crédito desconocido: '{estado}'."),
        };

        var metodoResultado = ParsearMetodo(metodo);
        if (metodoResultado.EsFallo)
        {
            throw new InvalidOperationException($"Método de amortización desconocido: '{metodo}'.");
        }

        return new ProductoCredito(
            productoId,
            codigo,
            nombre,
            estadoEnum,
            segmentoId,
            metodoResultado.Valor,
            Tasa.DeMillonesimas(tasaNominalAnualMillonesimas),
            Dinero.DeCentavos(montoMinimoCentavos),
            Dinero.DeCentavos(montoMaximoCentavos),
            plazoMaxMeses,
            Tasa.DeMillonesimas(pctEncajeMillonesimas),
            garantesRequeridos,
            resolucionId,
            evaluacionRiesgoId,
            evaluacionRiesgo,
            vigenteDesde,
            vigenteHasta,
            perfilesSujeto ?? [],
            ordenesImputacion ?? [],
            requisitosDocumentales ?? []);
    }

    /// <summary>Asocia la evaluación de riesgo del producto antes de su activación.</summary>
    public Resultado AsociarEvaluacionRiesgo(EvaluacionRiesgoProducto evaluacion)
    {
        ArgumentNullException.ThrowIfNull(evaluacion);

        if (evaluacion.ProductoId != ProductoId)
        {
            return Error.Funcional("E-CRE-IDENTIFICADOR", "La evaluación de riesgo no corresponde a este producto.");
        }

        EvaluacionRiesgo = evaluacion;
        EvaluacionRiesgoId = evaluacion.EvaluacionRiesgoId;
        return Resultado.Exito();
    }

    /// <summary>
    /// Activa el producto de crédito desde <c>EN_EVALUACION</c> o <c>SUSPENDIDO</c> (<c>ProductoCredito.activar</c>,
    /// <c>ES-14</c>) validando evaluación de riesgo, vigencia y tasa nominal frente a la máxima vigente del segmento.
    /// </summary>
    public Resultado Activar(
        SegmentoCredito segmento,
        DateOnly fechaEfectivaActivacion,
        Guid? resolucionId = null)
    {
        ArgumentNullException.ThrowIfNull(segmento);

        if (segmento.SegmentoId != SegmentoId)
        {
            return Error.Funcional(
                "E-CRE-SEGMENTO-MISMATCH",
                "El segmento suministrado no corresponde al segmento configurado en el producto de crédito.");
        }

        if (resolucionId is { } resId && resId == Guid.Empty)
        {
            return Error.Funcional("E-CRE-IDENTIFICADOR", "El identificador de la resolución de activación no es válido.");
        }

        if (fechaEfectivaActivacion == default)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe fecha operativa abierta para validar la activación del producto.");
        }

        if (Estado is not (EstadoProductoFinanciero.EnEvaluacion or EstadoProductoFinanciero.Suspendido))
        {
            return Error.Funcional(
                CodigosError.Cmp001,
                "Solo un producto de crédito en evaluación o suspendido puede activarse.");
        }

        if (EvaluacionRiesgoId is null || EvaluacionRiesgo is null)
        {
            return Error.Funcional(
                "E-CRE-EVALUACION-RIESGO",
                "Falta la evaluación de riesgo del producto antes de activarlo.");
        }

        if (EvaluacionRiesgo.Fecha > fechaEfectivaActivacion)
        {
            return Error.Funcional(
                "E-CRE-EVALUACION-RIESGO",
                "La evaluación de riesgo debe haberse emitido con fecha igual o anterior a la activación efectiva.");
        }

        if (VigenteDesde > fechaEfectivaActivacion || (VigenteHasta is { } hasta && hasta < fechaEfectivaActivacion))
        {
            return Error.Funcional(
                "E-CRE-VIGENCIA-INVALIDA",
                "El producto de crédito solo puede activarse cuando su vigencia cubre la fecha operativa abierta.");
        }

        var validacionTasa = segmento.VerificarTasaNominalPermitida(TasaNominalAnual, fechaEfectivaActivacion);
        if (validacionTasa.EsFallo)
        {
            return validacionTasa.Error;
        }

        Estado = EstadoProductoFinanciero.Activo;
        if (resolucionId is { } nuevaResolucion)
        {
            ResolucionId = nuevaResolucion;
        }

        return Resultado.Exito();
    }

    /// <summary>Suspende un producto de crédito <c>ACTIVO</c> (<c>CA-4</c>, <c>ES-14</c>).</summary>
    public Resultado Suspender(Guid resolucionId)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "Se requiere la resolución del órgano directivo competente para suspender el producto de crédito.");
        }

        if (Estado != EstadoProductoFinanciero.Activo)
        {
            return Error.Funcional(
                CodigosError.Cmp001,
                "Solo un producto de crédito activo puede suspenderse.");
        }

        Estado = EstadoProductoFinanciero.Suspendido;
        ResolucionId = resolucionId;
        return Resultado.Exito();
    }

    /// <summary>Retira definitivamente un producto de crédito <c>ACTIVO</c> o <c>SUSPENDIDO</c> (<c>CA-4</c>, <c>ES-14</c>).</summary>
    public Resultado Retirar(Guid resolucionId, DateOnly fechaRetiro, DateOnly fechaOperativa)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CRE-IDENTIFICADOR",
                "Se requiere la resolución del órgano directivo competente para retirar el producto de crédito.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional(
                CodigosError.Reg013,
                "No existe fecha operativa abierta para validar el retiro del producto.");
        }

        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia del producto ya se encuentra cerrada.");
        }

        if (Estado is not (EstadoProductoFinanciero.Activo or EstadoProductoFinanciero.Suspendido))
        {
            return Error.Funcional(
                CodigosError.Cmp001,
                "Solo un producto de crédito activo o suspendido puede retirarse.");
        }

        if (fechaRetiro == default || fechaRetiro < VigenteDesde)
        {
            return Error.Funcional(
                "E-CRE-FECHA-INVALIDA",
                "La fecha de retiro no puede ser anterior al inicio de vigencia del producto.");
        }

        if (fechaRetiro < fechaOperativa)
        {
            return Error.Funcional(
                "E-CRE-FECHA-INVALIDA",
                "La fecha de retiro no puede ser anterior a la fecha operativa abierta (ADR-036).");
        }

        Estado = EstadoProductoFinanciero.Retirado;
        ResolucionId = resolucionId;
        VigenteHasta = fechaRetiro;
        return Resultado.Exito();
    }

    /// <summary>
    /// Evalúa si el producto admite una solicitud según estado, rango de monto, plazo y perfiles de sujeto
    /// (<c>ProductoCredito.admite</c>).
    /// </summary>
    public bool Admite(
        int edadSolicitante,
        Dinero ingresoMensual,
        Dinero montoSolicitado,
        int plazoMeses,
        string? generoPersona = null)
    {
        if (Estado != EstadoProductoFinanciero.Activo)
        {
            return false;
        }

        if (montoSolicitado < MontoMinimo || montoSolicitado > MontoMaximo)
        {
            return false;
        }

        if (plazoMeses <= 0 || plazoMeses > PlazoMaxMeses)
        {
            return false;
        }

        if (_perfilesSujeto.Count == 0)
        {
            return true;
        }

        return _perfilesSujeto.Any(p => p.Admite(edadSolicitante, ingresoMensual, generoPersona));
    }

    /// <summary>
    /// Evalúa con motivo funcional detallado si el producto admite una solicitud de crédito
    /// verificando estado, vigencia, monto, plazo, garantes, antigüedad mínima del socio,
    /// créditos simultáneos y perfil de sujeto (<c>SCRUM-67 / CU-D5.1</c>).
    /// </summary>
    public Resultado EvaluarAdmision(
        int edadSolicitante,
        Dinero ingresoMensual,
        Dinero montoSolicitado,
        int plazoMeses,
        int garantesPropuestos,
        int mesesAntiguedadSocio,
        int creditosVigentesSocio,
        DateOnly fechaOperativa,
        string? generoPersona = null,
        int antiguedadMinimaMeses = AntiguedadMinimaMesesDefecto,
        int maxCreditosSimultaneos = MaxCreditosSimultaneosDefecto)
    {
        if (Estado != EstadoProductoFinanciero.Activo)
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-ACTIVO",
                $"El producto de crédito «{Nombre}» no se encuentra activo para recibir solicitudes.");
        }

        if (VigenteDesde > fechaOperativa || (VigenteHasta is { } hasta && hasta < fechaOperativa))
        {
            return Error.Funcional(
                "E-CRE-PRODUCTO-NO-VIGENTE",
                $"El producto de crédito «{Nombre}» no está vigente para la fecha operativa actual.");
        }

        if (montoSolicitado < MontoMinimo || montoSolicitado > MontoMaximo)
        {
            return Error.Funcional(
                "E-CRE-MONTO-FUERA-RANGO",
                $"El monto solicitado (USD {montoSolicitado}) debe estar entre USD {MontoMinimo} y USD {MontoMaximo} para el producto «{Nombre}».");
        }

        if (plazoMeses <= 0 || plazoMeses > PlazoMaxMeses)
        {
            return Error.Funcional(
                "E-CRE-PLAZO-FUERA-RANGO",
                $"El plazo solicitado ({plazoMeses} meses) supera el máximo permitido de {PlazoMaxMeses} meses para el producto «{Nombre}».");
        }

        if (garantesPropuestos < 0)
        {
            return Error.Funcional(
                "E-CRE-GARANTES-INVALIDO",
                "La cantidad de garantes propuestos no puede ser negativa.");
        }

        if (garantesPropuestos < GarantesRequeridos)
        {
            return Error.Funcional(
                "E-CRE-GARANTES-INSUFICIENTES",
                $"El producto «{Nombre}» exige al menos {GarantesRequeridos} garante(s) y se propusieron {garantesPropuestos}.");
        }

        if (antiguedadMinimaMeses < 0)
        {
            return Error.Funcional(
                "E-CRE-ANTIGUEDAD-PARAMETRO",
                "La antigüedad mínima configurada para el producto no puede ser negativa.");
        }

        if (mesesAntiguedadSocio < antiguedadMinimaMeses)
        {
            return Error.Funcional(
                "E-CRE-ANTIGUEDAD-INSUFICIENTE",
                $"El socio registra {mesesAntiguedadSocio} mes(es) de antigüedad y el producto exige al menos {antiguedadMinimaMeses} mes(es).");
        }

        if (maxCreditosSimultaneos <= 0)
        {
            return Error.Funcional(
                "E-CRE-MAX-CREDITOS-PARAMETRO",
                "El máximo de créditos simultáneos configurado para el producto debe ser mayor que cero.");
        }

        if (creditosVigentesSocio < 0)
        {
            return Error.Funcional(
                "E-CRE-CREDITOS-VIGENTES-INVALIDO",
                "La cantidad de créditos vigentes del socio no puede ser negativa.");
        }

        if (creditosVigentesSocio >= maxCreditosSimultaneos)
        {
            return Error.Funcional(
                "E-CRE-MAX-CREDITOS-SIMULTANEOS",
                $"El socio ya mantiene {creditosVigentesSocio} crédito(s) vigente(s) y el máximo permitido por el producto es {maxCreditosSimultaneos}.");
        }

        if (_perfilesSujeto.Count > 0 && !_perfilesSujeto.Any(p => p.Admite(edadSolicitante, ingresoMensual, generoPersona)))
        {
            return Error.Funcional(
                "E-CRE-PERFIL-NO-ADMITIDO",
                $"El socio no cumple el perfil de sujeto de crédito exigido por el producto «{Nombre}».");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Valida que el orden de imputación por canal contenga exactamente <c>MORA</c>, <c>INTERES</c> y
    /// <c>CAPITAL</c> en posiciones únicas no negativas y con los intereses antes que el capital (<c>DEC-27</c>).
    /// </summary>
    public static Resultado ValidarOrdenesImputacion(IEnumerable<OrdenImputacion> ordenes)
    {
        ArgumentNullException.ThrowIfNull(ordenes);

        foreach (var grupoCanal in ordenes.GroupBy(static o => o.CanalId))
        {
            var posiciones = grupoCanal.ToList();
            if (posiciones.Count != 3)
            {
                return Error.Funcional(
                    "E-CRE-IMPUTACION-INVALIDA",
                    "Cada canal de pago debe definir exactamente las tres posiciones: MORA, INTERES y CAPITAL.");
            }

            var mapa = new Dictionary<ComponentePago, int>(3);
            var ordenesUsados = new HashSet<int>(3);
            foreach (var pos in posiciones)
            {
                if (!mapa.TryAdd(pos.Componente, pos.Orden) || !ordenesUsados.Add(pos.Orden))
                {
                    return Error.Funcional(
                        "E-CRE-IMPUTACION-INVALIDA",
                        "Cada componente y posición dentro del orden de imputación del canal debe ser único.");
                }
            }

            if (!mapa.TryGetValue(ComponentePago.Capital, out var ordenCapital) ||
                !mapa.TryGetValue(ComponentePago.Mora, out var ordenMora) ||
                !mapa.TryGetValue(ComponentePago.Interes, out var ordenInteres) ||
                ordenCapital <= ordenMora ||
                ordenCapital <= ordenInteres)
            {
                return Error.Funcional(
                    "E-CRE-IMPUTACION-PRELACION",
                    "Conforme al Art. 1611 del Código Civil (DEC-27), los intereses (MORA e INTERES) deben imputarse antes que el CAPITAL.");
            }
        }

        return Resultado.Exito();
    }

    public static Resultado<MetodoAmortizacion> ParsearMetodo(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "FRANCES" => MetodoAmortizacion.Frances,
            "ALEMAN" => MetodoAmortizacion.Aleman,
            _ => Error.Funcional(
                "E-CRE-METODO-INVALIDO",
                "El método de amortización debe ser FRANCES o ALEMAN."),
        };

    public string MetodoComoTexto() => Metodo switch
    {
        MetodoAmortizacion.Frances => "FRANCES",
        MetodoAmortizacion.Aleman => "ALEMAN",
        _ => throw new InvalidOperationException("Método de amortización no soportado."),
    };

    public string EstadoComoTexto() => Estado switch
    {
        EstadoProductoFinanciero.EnEvaluacion => "EN_EVALUACION",
        EstadoProductoFinanciero.Activo => "ACTIVO",
        EstadoProductoFinanciero.Suspendido => "SUSPENDIDO",
        EstadoProductoFinanciero.Retirado => "RETIRADO",
        _ => throw new InvalidOperationException("Estado de producto de crédito no soportado."),
    };
}
