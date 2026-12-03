using System.Globalization;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ProductosYAhorro;

/// <summary>Tipos válidos de producto financiero en <c>cmp_producto_financiero</c>.</summary>
public enum TipoProductoFinanciero
{
    Ahorro,
    Credito,
}

/// <summary>Estados de ciclo de vida del producto financiero según la máquina de estados <c>ES-14</c>.</summary>
public enum EstadoProductoFinanciero
{
    EnEvaluacion,
    Activo,
    Suspendido,
    Retirado,
}

/// <summary>Niveles válidos en <c>pla_evaluacion_riesgo_producto</c>.</summary>
public enum NivelRiesgoProducto
{
    Bajo,
    Medio,
    Alto,
}

/// <summary>
/// Evaluación previa de riesgos PLA/FT asociada al producto financiero (<c>pla_evaluacion_riesgo_producto</c>, SEPS-2025-0174).
/// </summary>
public sealed record EvaluacionRiesgoProducto
{
    private const int LongitudMaximaTexto = 2000;

    private EvaluacionRiesgoProducto(
        Guid evaluacionRiesgoId,
        Guid productoId,
        string riesgosIdentificados,
        NivelRiesgoProducto nivelRiesgo,
        string controles,
        Guid? resolucionId,
        DateOnly fecha)
    {
        EvaluacionRiesgoId = evaluacionRiesgoId;
        ProductoId = productoId;
        RiesgosIdentificados = riesgosIdentificados;
        NivelRiesgo = nivelRiesgo;
        Controles = controles;
        ResolucionId = resolucionId;
        Fecha = fecha;
    }

    public Guid EvaluacionRiesgoId { get; }
    public Guid ProductoId { get; }
    public string RiesgosIdentificados { get; }
    public NivelRiesgoProducto NivelRiesgo { get; }
    public string Controles { get; }
    public Guid? ResolucionId { get; }
    public DateOnly Fecha { get; }

    /// <summary>Crea una evaluación de riesgo de producto validando sus invariantes.</summary>
    public static Resultado<EvaluacionRiesgoProducto> Crear(
        Guid evaluacionRiesgoId,
        Guid productoId,
        string riesgosIdentificados,
        string nivelRiesgo,
        string controles,
        DateOnly fecha,
        Guid? resolucionId = null)
    {
        if (evaluacionRiesgoId == Guid.Empty || productoId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "La evaluación de riesgo requiere identificadores válidos.");
        }

        if (resolucionId is { } resId && resId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "El identificador de resolución de la evaluación no es válido.");
        }

        var riesgosLimpios = (riesgosIdentificados ?? string.Empty).Trim();
        if (riesgosLimpios.Length == 0 || riesgosLimpios.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-AHO-RIESGO-DATOS", "Describa los riesgos identificados en hasta 2000 caracteres.");
        }

        var controlesLimpios = (controles ?? string.Empty).Trim();
        if (controlesLimpios.Length == 0 || controlesLimpios.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-AHO-RIESGO-DATOS", "Describa los controles mitigantes en hasta 2000 caracteres.");
        }

        if (!TryParsearNivel(nivelRiesgo, out var nivel))
        {
            return Error.Funcional("E-AHO-RIESGO-DATOS", "El nivel de riesgo debe ser BAJO, MEDIO o ALTO.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "Ingrese la fecha de evaluación de riesgo del producto.");
        }

        return new EvaluacionRiesgoProducto(
            evaluacionRiesgoId,
            productoId,
            riesgosLimpios,
            nivel,
            controlesLimpios,
            resolucionId,
            fecha);
    }

    /// <summary>Rehidrata una evaluación de riesgo leída desde persistencia.</summary>
    public static EvaluacionRiesgoProducto Rehidratar(
        Guid evaluacionRiesgoId,
        Guid productoId,
        string riesgosIdentificados,
        string nivelRiesgo,
        string controles,
        DateOnly fecha,
        Guid? resolucionId)
    {
        if (!TryParsearNivel(nivelRiesgo, out var nivel))
        {
            throw new InvalidOperationException($"Nivel de riesgo desconocido en base: '{nivelRiesgo}'.");
        }

        return new EvaluacionRiesgoProducto(
            evaluacionRiesgoId,
            productoId,
            riesgosIdentificados,
            nivel,
            controles,
            resolucionId,
            fecha);
    }

    public string NivelComoTexto() => NivelRiesgo switch
    {
        NivelRiesgoProducto.Bajo => "BAJO",
        NivelRiesgoProducto.Medio => "MEDIO",
        NivelRiesgoProducto.Alto => "ALTO",
        _ => throw new InvalidOperationException("Nivel de riesgo no soportado."),
    };

    private static bool TryParsearNivel(string? texto, out NivelRiesgoProducto nivel)
    {
        switch ((texto ?? string.Empty).Trim().ToUpperInvariant())
        {
            case "BAJO":
                nivel = NivelRiesgoProducto.Bajo;
                return true;
            case "MEDIO":
                nivel = NivelRiesgoProducto.Medio;
                return true;
            case "ALTO":
                nivel = NivelRiesgoProducto.Alto;
                return true;
            default:
                nivel = default;
                return false;
        }
    }
}

/// <summary>
/// Raíz de agregado de producto financiero (<c>cmp_producto_financiero</c>) que controla el ciclo
/// de vida <c>ES-14</c>, la evaluación previa de riesgo (<c>CA-3</c>) y la unicidad del producto
/// de ahorro activo en V1 (<c>CA-9</c>, <c>DEC-99</c>).
/// </summary>
public sealed class ProductoFinanciero
{
    private const long MontoMaximoCentavos = 999_999_999_999_999L;
    private const int LongitudMaximaTexto = 200;

    private static readonly string[] TerminosFueraDeAlcance =
    [
        "FONDO_SOLIDARIO",
        "FONDO SOLIDARIO",
        "FONDO_MORTUORIO",
        "FONDO MORTUORIO",
        "RUEDA",
        "GRUPO_SOLIDARIO",
        "GRUPO SOLIDARIO",
    ];

    private ProductoFinanciero(
        Guid productoId,
        TipoProductoFinanciero tipo,
        string codigo,
        string nombre,
        EstadoProductoFinanciero estado,
        Dinero montoMinimoApertura,
        Guid? resolucionId,
        Guid? evaluacionRiesgoId,
        EvaluacionRiesgoProducto? evaluacionRiesgo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        ProductoId = productoId;
        Tipo = tipo;
        Codigo = codigo;
        Nombre = nombre;
        Estado = estado;
        MontoMinimoApertura = montoMinimoApertura;
        ResolucionId = resolucionId;
        EvaluacionRiesgoId = evaluacionRiesgoId;
        EvaluacionRiesgo = evaluacionRiesgo;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    public Guid ProductoId { get; }
    public TipoProductoFinanciero Tipo { get; }
    public string Codigo { get; }
    public string Nombre { get; }
    public EstadoProductoFinanciero Estado { get; private set; }
    public Dinero MontoMinimoApertura { get; }
    public Guid? ResolucionId { get; private set; }
    public Guid? EvaluacionRiesgoId { get; private set; }
    public EvaluacionRiesgoProducto? EvaluacionRiesgo { get; private set; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea un nuevo producto financiero de ahorro a la vista en estado inicial <c>EN_EVALUACION</c>.</summary>
    public static Resultado<ProductoFinanciero> CrearAhorro(
        Guid productoId,
        string codigo,
        string nombre,
        Dinero montoMinimoApertura,
        DateOnly vigenteDesde,
        Guid resolucionId)
    {
        if (productoId == Guid.Empty || resolucionId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "El producto de ahorro y su resolución requieren identificadores válidos.");
        }

        var codigoLimpio = (codigo ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture);
        if (codigoLimpio.Length == 0 || codigoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-AHO-CODIGO-INVALIDO", "Ingrese un código de producto válido de hasta 200 caracteres.");
        }

        var nombreLimpio = (nombre ?? string.Empty).Trim();
        if (nombreLimpio.Length == 0 || nombreLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-AHO-NOMBRE-INVALIDO", "Ingrese un nombre de producto válido de hasta 200 caracteres.");
        }

        if (EsFueraDeAlcance(codigoLimpio) || EsFueraDeAlcance(nombreLimpio))
        {
            return Error.Funcional("E-AHO-FUERA-ALCANCE",
                "Los fondos mortuorios, ruedas y grupos solidarios quedan fuera del alcance V1 de ahorro a la vista.");
        }

        if (montoMinimoApertura.Centavos < 0 || montoMinimoApertura.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-AHO-MONTO-APERTURA",
                "El monto mínimo de apertura debe ser mayor o igual a cero.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA", "Ingrese la fecha de inicio de vigencia del producto.");
        }

        return new ProductoFinanciero(
            productoId,
            TipoProductoFinanciero.Ahorro,
            codigoLimpio,
            nombreLimpio,
            EstadoProductoFinanciero.EnEvaluacion,
            montoMinimoApertura,
            resolucionId,
            null,
            null,
            vigenteDesde,
            null);
    }

    /// <summary>Rehidrata un producto financiero persistido.</summary>
    public static ProductoFinanciero Rehidratar(
        Guid productoId,
        string tipo,
        string codigo,
        string nombre,
        string estado,
        long montoMinimoAperturaCentavos,
        Guid? resolucionId,
        Guid? evaluacionRiesgoId,
        EvaluacionRiesgoProducto? evaluacionRiesgo,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        var tipoEnum = tipo switch
        {
            "AHORRO" => TipoProductoFinanciero.Ahorro,
            "CREDITO" => TipoProductoFinanciero.Credito,
            _ => throw new InvalidOperationException($"Tipo de producto financiero desconocido: '{tipo}'."),
        };

        var estadoEnum = estado switch
        {
            "EN_EVALUACION" => EstadoProductoFinanciero.EnEvaluacion,
            "ACTIVO" => EstadoProductoFinanciero.Activo,
            "SUSPENDIDO" => EstadoProductoFinanciero.Suspendido,
            "RETIRADO" => EstadoProductoFinanciero.Retirado,
            _ => throw new InvalidOperationException($"Estado de producto financiero desconocido: '{estado}'."),
        };

        return new ProductoFinanciero(
            productoId,
            tipoEnum,
            codigo,
            nombre,
            estadoEnum,
            Dinero.DeCentavos(montoMinimoAperturaCentavos),
            resolucionId,
            evaluacionRiesgoId,
            evaluacionRiesgo,
            vigenteDesde,
            vigenteHasta);
    }

    /// <summary>Asocia la evaluación de riesgo del producto antes de su activación.</summary>
    public Resultado AsociarEvaluacionRiesgo(EvaluacionRiesgoProducto evaluacion)
    {
        ArgumentNullException.ThrowIfNull(evaluacion);

        if (evaluacion.ProductoId != ProductoId)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "La evaluación de riesgo no corresponde a este producto.");
        }

        EvaluacionRiesgo = evaluacion;
        EvaluacionRiesgoId = evaluacion.EvaluacionRiesgoId;
        return Resultado.Exito();
    }

    /// <summary>
    /// Activa el producto desde <c>EN_EVALUACION</c> o <c>SUSPENDIDO</c> (<c>ES-14</c>) verificando
    /// vigencia en la fecha operativa (<c>CA-1</c>), evaluación de riesgo previa o coetánea (<c>CA-3</c>)
    /// y unicidad de ahorro activo (<c>CA-9</c>).
    /// </summary>
    public Resultado Activar(
        bool existeOtroProductoAhorroActivo,
        DateOnly fechaEfectivaActivacion,
        Guid? resolucionId = null)
    {
        if (resolucionId is { } resId && resId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "El identificador de la resolución de activación no es válido.");
        }

        if (fechaEfectivaActivacion == default)
        {
            return Error.Funcional(CodigosError.Reg013,
                "No existe fecha operativa abierta para validar la activación del producto.");
        }

        if (Estado is not (EstadoProductoFinanciero.EnEvaluacion or EstadoProductoFinanciero.Suspendido))
        {
            return Error.Funcional(CodigosError.Cmp001,
                "Solo un producto en evaluación o suspendido puede activarse.");
        }

        if (EvaluacionRiesgoId is null || EvaluacionRiesgo is null)
        {
            return Error.Funcional("E-AHO-EVALUACION-RIESGO",
                "Falta la evaluación de riesgo del producto antes de activarlo.");
        }

        if (EvaluacionRiesgo.Fecha > fechaEfectivaActivacion)
        {
            return Error.Funcional("E-AHO-EVALUACION-RIESGO",
                "La evaluación de riesgo debe haberse emitido con fecha igual o anterior a la activación efectiva.");
        }

        if (VigenteDesde > fechaEfectivaActivacion || (VigenteHasta is { } hasta && hasta < fechaEfectivaActivacion))
        {
            return Error.Funcional("E-AHO-VIGENCIA-INVALIDA",
                "El producto solo puede activarse cuando su vigencia cubre la fecha operativa abierta.");
        }

        if (Tipo == TipoProductoFinanciero.Ahorro && existeOtroProductoAhorroActivo)
        {
            return Error.Funcional("E-AHO-UNICO-ACTIVO",
                "Ya existe un producto de ahorro activo en la caja; retírelo o suspéndalo antes de activar otro.");
        }

        Estado = EstadoProductoFinanciero.Activo;
        if (resolucionId is { } nuevaResolucion)
        {
            ResolucionId = nuevaResolucion;
        }

        return Resultado.Exito();
    }

    /// <summary>Suspende un producto <c>ACTIVO</c> (<c>CA-2</c>, <c>ES-14</c>).</summary>
    public Resultado Suspender(Guid resolucionId)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "Se requiere la resolución del órgano competente para suspender el producto.");
        }

        if (Estado != EstadoProductoFinanciero.Activo)
        {
            return Error.Funcional(CodigosError.Cmp001,
                "Solo un producto activo puede suspenderse.");
        }

        Estado = EstadoProductoFinanciero.Suspendido;
        ResolucionId = resolucionId;
        return Resultado.Exito();
    }

    /// <summary>Retira definitivamente un producto <c>ACTIVO</c> o <c>SUSPENDIDO</c> (<c>CA-4</c>, <c>ES-14</c>, <c>ADR-036</c>).</summary>
    public Resultado Retirar(Guid resolucionId, DateOnly fechaRetiro, DateOnly fechaOperativa)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional("E-AHO-IDENTIFICADOR", "Se requiere la resolución del órgano competente para retirar el producto.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional(CodigosError.Reg013,
                "No existe fecha operativa abierta para validar el retiro del producto.");
        }

        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004,
                "La vigencia del producto ya se encuentra cerrada.");
        }

        if (Estado is not (EstadoProductoFinanciero.Activo or EstadoProductoFinanciero.Suspendido))
        {
            return Error.Funcional(CodigosError.Cmp001,
                "Solo un producto activo o suspendido puede retirarse.");
        }

        if (fechaRetiro == default || fechaRetiro < VigenteDesde)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA",
                "La fecha de retiro no puede ser anterior al inicio de vigencia del producto.");
        }

        if (fechaRetiro < fechaOperativa)
        {
            return Error.Funcional("E-AHO-FECHA-INVALIDA",
                "La fecha de retiro no puede ser anterior a la fecha operativa abierta (ADR-036).");
        }

        Estado = EstadoProductoFinanciero.Retirado;
        ResolucionId = resolucionId;
        VigenteHasta = fechaRetiro;
        return Resultado.Exito();
    }

    public string TipoComoTexto() => Tipo switch
    {
        TipoProductoFinanciero.Ahorro => "AHORRO",
        TipoProductoFinanciero.Credito => "CREDITO",
        _ => throw new InvalidOperationException("Tipo de producto no soportado."),
    };

    public string EstadoComoTexto() => Estado switch
    {
        EstadoProductoFinanciero.EnEvaluacion => "EN_EVALUACION",
        EstadoProductoFinanciero.Activo => "ACTIVO",
        EstadoProductoFinanciero.Suspendido => "SUSPENDIDO",
        EstadoProductoFinanciero.Retirado => "RETIRADO",
        _ => throw new InvalidOperationException("Estado de producto no soportado."),
    };

    internal static bool EsFueraDeAlcance(string texto)
    {
        var normalizado = texto.Trim().ToUpperInvariant();
        return TerminosFueraDeAlcance.Any(termino => normalizado.Contains(termino, StringComparison.Ordinal));
    }
}
