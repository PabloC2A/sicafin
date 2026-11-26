using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos;

/// <summary>
/// Lectura directa de parámetros normativos vigentes desde <c>reg_parametro_normativo</c> a una
/// fecha operativa dada (U-01 CA-8, DEC-44, ADR-036). No almacena caché estático ni devuelve
/// valores por defecto escritos en código.
/// </summary>
public sealed class ParametrosVigentes : IParametrosVigentes
{
    /// <summary>Código estable devuelto cuando un parámetro normativo registra una unidad incompatible con su lector tipado.</summary>
    public const string CodigoErrorUnidadIncompatible = "E-REG-UNIDAD-PARAMETRO";

    private const string UnidadDinero = "USD_CENTAVOS";
    private const string UnidadTasaCentesimas = "PORCENTAJE_CENTESIMAS";
    private const string UnidadTasaMillonesimas = "MILLONESIMAS";
    private const string UnidadLogico = "LOGICO";

    private const string SqlVigente = """
        SELECT parametro_id AS ParametroId,
               codigo AS Codigo,
               valor AS Valor,
               unidad AS Unidad,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta
        FROM reg_parametro_normativo
        WHERE codigo = @codigo
          AND vigente_desde <= @fecha
          AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)
        ORDER BY vigente_desde DESC
        LIMIT 1;
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el lector de parámetros normativos.</summary>
    public ParametrosVigentes(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        _consultas = consultas;
    }

    /// <inheritdoc />
    public Task<ParametroVigente?> ObtenerVigente(string codigo, DateOnly fecha, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        return _consultas.ConsultarUno<ParametroVigente>(SqlVigente, new { codigo, fecha }, ct);
    }

    /// <inheritdoc />
    public Task<Resultado<Dinero?>> TopeActivos(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("TOPE_ACTIVOS", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> PctMaxCreditoSocio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("PCT_CRED_SOCIO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> PctMaxAhorroSocio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("PCT_AHO_SOCIO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Dinero?>> UmbralResu(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("UMBRAL_RESU", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Dinero?>> UmbralLicitud(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("UMBRAL_LICITUD", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Dinero?>> EfectivoMaximo(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("EFECTIVO_MAXIMO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> DiasAcumuladoUmbral(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("DIAS_ACUMULADO_UMBRAL", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<bool?>> TopeResuInclusivo(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerLogico("TOPE_RESU_INCLUSIVO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> BaseDiasAnio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("BASE_DIAS_ANIO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> MesesInactividad(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("MESES_INACTIVIDAD_CUENTA", fecha, ct);

    private async Task<Resultado<Dinero?>> ObtenerDinero(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<Dinero?>.Exito(null);
        }

        if (!string.Equals(parametro.Unidad, UnidadDinero, StringComparison.Ordinal))
        {
            return ErrorUnidadIncompatible(codigo, UnidadDinero, parametro.Unidad);
        }

        return Resultado<Dinero?>.Exito(Dinero.DeCentavos(parametro.Valor));
    }

    private async Task<Resultado<Tasa?>> ObtenerTasa(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<Tasa?>.Exito(null);
        }

        return parametro.Unidad switch
        {
            UnidadTasaCentesimas => Resultado<Tasa?>.Exito(Tasa.DeCentesimasDePorcentaje(parametro.Valor)),
            UnidadTasaMillonesimas => Resultado<Tasa?>.Exito(Tasa.DeMillonesimas(parametro.Valor)),
            _ => ErrorUnidadIncompatible(codigo, $"{UnidadTasaCentesimas} o {UnidadTasaMillonesimas}", parametro.Unidad),
        };
    }

    private async Task<Resultado<int?>> ObtenerEntero(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<int?>.Exito(null);
        }

        var unidadEsperada = UnidadEsperadaEntero(codigo);
        if (unidadEsperada is null || !string.Equals(parametro.Unidad, unidadEsperada, StringComparison.Ordinal))
        {
            return ErrorUnidadIncompatible(codigo, unidadEsperada ?? "unidad entera declarada", parametro.Unidad);
        }

        if (parametro.Valor is < int.MinValue or > int.MaxValue)
        {
            return Error.Tecnico(
                CodigoErrorUnidadIncompatible,
                $"El parámetro normativo «{codigo}» contiene un valor fuera del rango entero admitido.");
        }

        return Resultado<int?>.Exito((int)parametro.Valor);
    }

    private async Task<Resultado<bool?>> ObtenerLogico(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<bool?>.Exito(null);
        }

        if (!string.Equals(parametro.Unidad, UnidadLogico, StringComparison.Ordinal))
        {
            return ErrorUnidadIncompatible(codigo, UnidadLogico, parametro.Unidad);
        }

        return Resultado<bool?>.Exito(parametro.Valor != 0);
    }

    /// <summary>
    /// Unidad declarada en <c>05_semilla.sql</c> para cada código entero de <c>reg_parametro_normativo</c>.
    /// Cualquier código sin unidad entera declarada o con unidad discrepante falla cerrado.
    /// </summary>
    private static string? UnidadEsperadaEntero(string codigo) => codigo switch
    {
        "DIAS_ACUMULADO_UMBRAL"
            or "BASE_DIAS_ANIO"
            or "DIAS_ALERTA_CASTIGO"
            or "PLAZO_VIGENCIA_INMOVILIZACION_UAFE"
            or "PLAZO_DERECHOS_TITULAR" => "DIAS",
        "PLAZO_ROS"
            or "PLAZO_TRANSFERENCIA_FONDOS_RETENIDOS"
            or "PLAZO_CORRECCION_VALIDACION_UAFE"
            or "DIA_LIMITE_NO_REPORTE"
            or "PLAZO_NOTIFICACION_VULNERACION"
            or "PLAZO_SUPLENCIA_OC"
            or "PLAZO_DESIGNACION_OC"
            or "PLAZO_AVISO_SALIDA_OC"
            or "PLAZO_NOTIFICACION_TITULAR"
            or "PLAZO_NOTIFICACION_ENCARGADO" => "DIAS_TERMINO",
        "PLAZO_EJECUCION_INMOVILIZACION_UAFE" => "HORAS",
        "DIA_LIMITE_RESU" => "DIA_DEL_MES",
        "MESES_INACTIVIDAD_CUENTA"
            or "VIGENCIA_CALIFICACION_OC"
            or "MESES_REVISION_MANUAL"
            or "MAX_MESES_ACTUALIZACION_CONTRAPARTE"
            or "MESES_TENENCIA_BIEN" => "MESES",
        "MINIMO_SOCIOS"
            or "LIM5_MIN_SOCIOS_CON_SALDO" => "SOCIOS",
        _ => null,
    };

    private static Error ErrorUnidadIncompatible(string codigo, string unidadEsperada, string unidadEncontrada) =>
        Error.Tecnico(
            CodigoErrorUnidadIncompatible,
            $"El parámetro normativo «{codigo}» registra la unidad «{unidadEncontrada}», incompatible con la unidad esperada ({unidadEsperada}).");
}
