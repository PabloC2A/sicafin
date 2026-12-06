using System.Globalization;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.RegulacionYLimites;

/// <summary>Estado de vigencia de un artículo dentro de <c>reg_articulo_norma</c>.</summary>
public enum EstadoVigenciaArticulo
{
    Vigente,
    Derogado,
    Reformado,
}

/// <summary>Sentido de comparación jerárquica de un parámetro respecto a una norma superior.</summary>
public enum SentidoValidacionJerarquica
{
    Maximo,
    Minimo,
}

/// <summary>Resultado de validar jerárquicamente un parámetro inferior frente a uno superior.</summary>
public enum ResultadoValidacionJerarquica
{
    Conforme,
    MasEstricto,
    Contradice,
}

/// <summary>Resultado de versionar un parámetro normativo: nueva versión y versión previa cerrada si existía.</summary>
public sealed record ResultadoVersionParametro(
    ParametroNormativo NuevaVersion,
    ParametroNormativo? VersionAnteriorCerrada);

/// <summary>
/// Versión inmutable de un parámetro normativo parametrizado en <c>reg_parametro_normativo</c>
/// (<c>CU-D12.5</c>, <c>SCRUM-63</c>, <c>DEC-44</c>, <c>DEC-65</c>).
/// </summary>
public sealed class ParametroNormativo
{
    public const int LongitudMaximaCodigo = 200;
    public const int LongitudMaximaUnidad = 200;
    public const string CodigoPlazoSuplenciaOc = "PLAZO_SUPLENCIA_OC";
    public const long TopeLegalSuplenciaOcDias = 30;

    private ParametroNormativo(
        Guid parametroId,
        Guid articuloId,
        string codigo,
        long valor,
        string unidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn)
    {
        ParametroId = parametroId;
        ArticuloId = articuloId;
        Codigo = codigo;
        Valor = valor;
        Unidad = unidad;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        RegistradoEn = registradoEn;
    }

    public Guid ParametroId { get; }
    public Guid ArticuloId { get; }
    public string Codigo { get; }
    public long Valor { get; }
    public string Unidad { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; private set; }
    public DateTimeOffset RegistradoEn { get; }

    /// <summary>Crea una versión inicial o nueva de parámetro normativo validando fundamento y fechas.</summary>
    public static Resultado<ParametroNormativo> Crear(
        Guid parametroId,
        Guid articuloId,
        string codigo,
        long valor,
        string unidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn,
        EstadoVigenciaArticulo estadoArticulo = EstadoVigenciaArticulo.Vigente,
        DateOnly? normaVigenteDesde = null)
    {
        if (parametroId == Guid.Empty || articuloId == Guid.Empty)
        {
            return Error.Funcional(
                "E-REG-IDENTIFICADOR",
                "El parámetro normativo y su artículo de respaldo requieren identificadores válidos.");
        }

        if (estadoArticulo == EstadoVigenciaArticulo.Derogado)
        {
            return Error.Funcional(
                CodigosError.Reg003,
                "El artículo que respalda el parámetro está derogado. Seleccione un fundamento vigente.");
        }

        if (string.IsNullOrWhiteSpace(codigo))
        {
            return Error.Funcional("E-REG-CODIGO", "El código del parámetro normativo es obligatorio.");
        }

        var codigoNormalizado = codigo.Trim().ToUpper(CultureInfo.InvariantCulture);
        if (codigoNormalizado.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional(
                "E-REG-CODIGO",
                $"El código del parámetro normativo no supera {LongitudMaximaCodigo} caracteres.");
        }

        if (valor < 0)
        {
            return Error.Funcional(
                "E-REG-VALOR-INVALIDO",
                "El valor del parámetro normativo debe ser mayor o igual a cero.");
        }

        if (string.Equals(codigoNormalizado, CodigoPlazoSuplenciaOc, StringComparison.Ordinal) &&
            valor > TopeLegalSuplenciaOcDias)
        {
            return Error.Funcional(
                CodigosError.Reg007,
                $"El plazo de suplencia supera el límite legal permitido de {TopeLegalSuplenciaOcDias} días término.");
        }

        if (string.IsNullOrWhiteSpace(unidad))
        {
            return Error.Funcional("E-REG-UNIDAD-PARAMETRO", "La unidad del parámetro normativo es obligatoria.");
        }

        var unidadNormalizada = unidad.Trim().ToUpper(CultureInfo.InvariantCulture);
        if (unidadNormalizada.Length > LongitudMaximaUnidad)
        {
            return Error.Funcional(
                "E-REG-UNIDAD-PARAMETRO",
                $"La unidad del parámetro normativo no supera {LongitudMaximaUnidad} caracteres.");
        }

        if (vigenteDesde == default)
        {
            return Error.Funcional("E-REG-VIGENCIA", "La fecha de inicio de vigencia del parámetro es obligatoria.");
        }

        if (normaVigenteDesde is { } inicioNorma && vigenteDesde < inicioNorma)
        {
            return Error.Funcional(
                CodigosError.Reg010,
                "El parámetro no puede entrar en vigor antes que su norma. Ajuste la fecha de inicio.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA",
                "La fecha de fin de vigencia no puede ser anterior a la fecha de inicio.");
        }

        return new ParametroNormativo(
            parametroId,
            articuloId,
            codigoNormalizado,
            valor,
            unidadNormalizada,
            vigenteDesde,
            vigenteHasta,
            registradoEn.ToUniversalTime());
    }

    /// <summary>Rehidrata un parámetro existente desde <c>reg_parametro_normativo</c>.</summary>
    public static ParametroNormativo Rehidratar(
        Guid parametroId,
        Guid articuloId,
        string codigo,
        long valor,
        string unidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        DateTimeOffset registradoEn) =>
        new(
            parametroId,
            articuloId,
            codigo,
            valor,
            unidad,
            vigenteDesde,
            vigenteHasta,
            registradoEn.ToUniversalTime());

    /// <summary>
    /// Crea una nueva versión del parámetro sin sobrescribir ni solapar las versiones previas,
    /// cerrando la versión abierta anterior en <c>desde - 1 día</c>.
    /// </summary>
    public static Resultado<ResultadoVersionParametro> NuevaVersion(
        Guid nuevoParametroId,
        Guid articuloId,
        string codigo,
        long valor,
        string unidad,
        DateOnly desde,
        DateTimeOffset registradoEn,
        EstadoVigenciaArticulo estadoArticulo,
        DateOnly normaVigenteDesde,
        IEnumerable<ParametroNormativo> versionesExistentes)
    {
        ArgumentNullException.ThrowIfNull(versionesExistentes);

        var creacion = Crear(
            nuevoParametroId,
            articuloId,
            codigo,
            valor,
            unidad,
            desde,
            vigenteHasta: null,
            registradoEn,
            estadoArticulo,
            normaVigenteDesde);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nueva = creacion.Valor;
        var delMismoCodigo = versionesExistentes
            .Where(p => string.Equals(p.Codigo, nueva.Codigo, StringComparison.Ordinal))
            .OrderBy(static p => p.VigenteDesde)
            .ToArray();

        ParametroNormativo? abiertaParaCerrar = null;
        foreach (var existente in delMismoCodigo)
        {
            if (existente.VigenteHasta is null && desde > existente.VigenteDesde && abiertaParaCerrar is null)
            {
                abiertaParaCerrar = existente;
                continue;
            }

            if (existente.SeSolapaCon(desde, null))
            {
                return Error.Funcional(
                    CodigosError.Dat006,
                    "La vigencia del nuevo parámetro se superpone con una versión existente. Ajuste las fechas.");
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

        return new ResultadoVersionParametro(nueva, abiertaParaCerrar);
    }

    /// <summary>
    /// Genera una nueva versión sucesora a partir de esta instancia actual sin sobrescribir su valor original.
    /// </summary>
    public Resultado<ResultadoVersionParametro> NuevaVersion(
        Guid nuevoParametroId,
        Guid articuloId,
        long nuevoValor,
        DateOnly desde,
        DateTimeOffset registradoEn,
        EstadoVigenciaArticulo estadoArticulo,
        DateOnly normaVigenteDesde) =>
        NuevaVersion(
            nuevoParametroId,
            articuloId,
            Codigo,
            nuevoValor,
            Unidad,
            desde,
            registradoEn,
            estadoArticulo,
            normaVigenteDesde,
            [this]);

    /// <summary>Cierra la vigencia de una versión abierta fijando <c>vigente_hasta</c>.</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(
                CodigosError.Dat004,
                "La vigencia del parámetro normativo ya está cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional(
                "E-REG-VIGENCIA",
                "La fecha de cierre no puede preceder al inicio de vigencia del parámetro.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Indica si este parámetro cubre la fecha operativa indicada.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        VigenteDesde <= fecha && (VigenteHasta is null || VigenteHasta.Value >= fecha);

    /// <summary>Indica si el rango de vigencia de esta versión se solapa con [<paramref name="desde"/>, <paramref name="hasta"/>].</summary>
    public bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finNuevo = hasta ?? DateOnly.MaxValue;
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }

    /// <summary>Convierte texto de estado de <c>reg_articulo_norma.estado_vigencia</c> a enum.</summary>
    public static Resultado<EstadoVigenciaArticulo> ParsearEstadoArticulo(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "VIGENTE" => EstadoVigenciaArticulo.Vigente,
            "DEROGADO" => EstadoVigenciaArticulo.Derogado,
            "REFORMADO" => EstadoVigenciaArticulo.Reformado,
            _ => Error.Funcional("E-REG-ESTADO-ARTICULO", "El estado de vigencia del artículo no es válido."),
        };
}

/// <summary>
/// Validación jerárquica conforme al Art. 425 de la Constitución entre un parámetro de norma
/// inferior y otro de norma superior (<c>reg_validacion_jerarquica</c>, <c>CU-D12.5</c> Flujo 2a).
/// </summary>
public sealed class ValidacionJerarquica
{
    private ValidacionJerarquica(
        Guid validacionId,
        Guid parametroInferiorId,
        Guid parametroSuperiorId,
        SentidoValidacionJerarquica sentido,
        ResultadoValidacionJerarquica resultado,
        DateTimeOffset fecha)
    {
        ValidacionId = validacionId;
        ParametroInferiorId = parametroInferiorId;
        ParametroSuperiorId = parametroSuperiorId;
        Sentido = sentido;
        ResultadoEvaluacion = resultado;
        Fecha = fecha;
    }

    public Guid ValidacionId { get; }
    public Guid ParametroInferiorId { get; }
    public Guid ParametroSuperiorId { get; }
    public SentidoValidacionJerarquica Sentido { get; }
    public ResultadoValidacionJerarquica ResultadoEvaluacion { get; }
    public DateTimeOffset Fecha { get; }

    /// <summary>
    /// Evalúa si el valor inferior cumple, restringe o contradice al valor superior según el
    /// <paramref name="sentido"/> normativo y la jerarquía (<c>nivelSuperior &lt; nivelInferior</c>).
    /// </summary>
    public static Resultado<ValidacionJerarquica> Evaluar(
        Guid validacionId,
        ParametroNormativo inferior,
        ParametroNormativo superior,
        int nivelJerarquicoInferior,
        int nivelJerarquicoSuperior,
        SentidoValidacionJerarquica sentido,
        DateTimeOffset fecha)
    {
        ArgumentNullException.ThrowIfNull(inferior);
        ArgumentNullException.ThrowIfNull(superior);

        if (validacionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-REG-IDENTIFICADOR",
                "El identificador de la validación jerárquica es obligatorio.");
        }

        if (inferior.ParametroId == superior.ParametroId)
        {
            return Error.Funcional(
                "E-REG-JERARQUIA-INVALIDA",
                "No se puede validar jerárquicamente un parámetro contra sí mismo.");
        }

        if (!Enum.IsDefined(sentido))
        {
            return Error.Funcional(
                "E-REG-JERARQUIA-SENTIDO",
                "El sentido de validación jerárquica debe ser MAXIMO o MINIMO.");
        }

        if (nivelJerarquicoSuperior >= nivelJerarquicoInferior)
        {
            return Error.Funcional(
                "E-REG-JERARQUIA-INVALIDA",
                "La norma superior de referencia debe tener mayor jerarquía constitucional que la norma inferior.");
        }

        if (!string.Equals(inferior.Unidad, superior.Unidad, StringComparison.Ordinal))
        {
            return Error.Funcional(
                "E-REG-UNIDAD-PARAMETRO",
                "La unidad del parámetro inferior debe coincidir con la del parámetro superior comparado.");
        }

        var resultado = sentido switch
        {
            SentidoValidacionJerarquica.Maximo when inferior.Valor == superior.Valor => ResultadoValidacionJerarquica.Conforme,
            SentidoValidacionJerarquica.Maximo when inferior.Valor < superior.Valor => ResultadoValidacionJerarquica.MasEstricto,
            SentidoValidacionJerarquica.Maximo => ResultadoValidacionJerarquica.Contradice,
            SentidoValidacionJerarquica.Minimo when inferior.Valor == superior.Valor => ResultadoValidacionJerarquica.Conforme,
            SentidoValidacionJerarquica.Minimo when inferior.Valor > superior.Valor => ResultadoValidacionJerarquica.MasEstricto,
            SentidoValidacionJerarquica.Minimo => ResultadoValidacionJerarquica.Contradice,
            _ => throw new ArgumentOutOfRangeException(nameof(sentido), sentido, null),
        };

        return new ValidacionJerarquica(
            validacionId,
            inferior.ParametroId,
            superior.ParametroId,
            sentido,
            resultado,
            fecha.ToUniversalTime());
    }

    /// <summary>Convierte texto de sentido a <see cref="SentidoValidacionJerarquica"/>.</summary>
    public static Resultado<SentidoValidacionJerarquica> ParsearSentido(string? texto) =>
        (texto ?? string.Empty).Trim().ToUpper(CultureInfo.InvariantCulture) switch
        {
            "MAXIMO" => SentidoValidacionJerarquica.Maximo,
            "MINIMO" => SentidoValidacionJerarquica.Minimo,
            _ => Error.Funcional(
                "E-REG-JERARQUIA-SENTIDO",
                "El sentido de validación jerárquica debe ser MAXIMO o MINIMO."),
        };

    /// <summary>Serializa <see cref="SentidoValidacionJerarquica"/> al código de base de datos.</summary>
    public static string SentidoATexto(SentidoValidacionJerarquica sentido) => sentido switch
    {
        SentidoValidacionJerarquica.Maximo => "MAXIMO",
        SentidoValidacionJerarquica.Minimo => "MINIMO",
        _ => throw new ArgumentOutOfRangeException(nameof(sentido), sentido, null),
    };

    /// <summary>Serializa <see cref="ResultadoValidacionJerarquica"/> al código de base de datos.</summary>
    public static string ResultadoATexto(ResultadoValidacionJerarquica resultado) => resultado switch
    {
        ResultadoValidacionJerarquica.Conforme => "CONFORME",
        ResultadoValidacionJerarquica.MasEstricto => "MAS_ESTRICTO",
        ResultadoValidacionJerarquica.Contradice => "CONTRADICE",
        _ => throw new ArgumentOutOfRangeException(nameof(resultado), resultado, null),
    };
}
