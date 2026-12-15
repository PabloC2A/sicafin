using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.Comun;

using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos;

/// <summary>
/// Lectura directa de parámetros normativos vigentes desde <c>reg_parametro_normativo</c> a una
/// fecha operativa dada. No almacena caché estático ni devuelve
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
    private const string UnidadDias = "DIAS";
    private const string UnidadDiasTermino = "DIAS_TERMINO";
    private const string UnidadMeses = "MESES";
    private const string UnidadSocios = "SOCIOS";

    private const string SqlVigente = """
        SELECT ParametroId, Codigo, Valor, Unidad, VigenteDesde, VigenteHasta
        FROM (
            SELECT 1 AS Prioridad,
                   parametro_institucional_id AS ParametroId,
                   codigo AS Codigo,
                   valor AS Valor,
                   unidad AS Unidad,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM cfg_parametro_institucional
            WHERE codigo = @codigo
              AND vigente_desde <= @fecha
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)
            UNION ALL
            SELECT 2 AS Prioridad,
                   parametro_id AS ParametroId,
                   codigo AS Codigo,
                   valor AS Valor,
                   unidad AS Unidad,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM reg_parametro_normativo
            WHERE codigo = @codigo
              AND vigente_desde <= @fecha
              AND (vigente_hasta IS NULL OR vigente_hasta >= @fecha)
        )
        ORDER BY Prioridad ASC, VigenteDesde DESC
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
        ObtenerEntero("DIAS_ACUMULADO_UMBRAL", UnidadDias, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<bool?>> TopeResuInclusivo(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerLogico("TOPE_RESU_INCLUSIVO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> BaseDiasAnio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("BASE_DIAS_ANIO", UnidadDias, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> MesesInactividad(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("MESES_INACTIVIDAD_CUENTA", UnidadMeses, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<bool?>> Lim5RegimenArranque(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerLogico("LIM5_REGIMEN_ARRANQUE", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> Lim5MinSociosConSaldo(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("LIM5_MIN_SOCIOS_CON_SALDO", UnidadSocios, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Dinero?>> Lim5MinTotalDepositos(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("LIM5_MIN_TOTAL_DEPOSITOS", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> DiasMoraJudicial(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("DIAS_MORA_JUDICIAL", UnidadDias, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> PlazoSuspensionDatos(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("PLAZO_SUSPENSION_DATOS", UnidadDiasTermino, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> ReservaExcedentesPct(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("RESERVA_EXCEDENTES_PCT", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> IessAportePersonalPct(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("IESS_APORTE_PERSONAL_PCT", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> IessAportePatronalPct(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("IESS_APORTE_PATRONAL_PCT", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Dinero?>> SalarioBasicoUnificado(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("SALARIO_BASICO_UNIFICADO", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> DecimoTerceroPct(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("DECIMO_TERCERO_PCT", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> FondoReservaPct(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("FONDO_RESERVA_PCT", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<int?>> MesesCarenciaFondoReserva(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("MESES_CARENCIA_FONDO_RESERVA", UnidadMeses, fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> ProvisionVacacionesPct(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("PROVISION_VACACIONES_PCT", fecha, ct);

    /// <inheritdoc />
    public Task<Resultado<Tasa?>> PctMaxDescuentoRol(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("PCT_MAX_DESCUENTO_ROL", fecha, ct);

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

    private async Task<Resultado<int?>> ObtenerEntero(string codigo, string unidadEsperada, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return Resultado<int?>.Exito(null);
        }

        if (!string.Equals(parametro.Unidad, unidadEsperada, StringComparison.Ordinal))
        {
            return ErrorUnidadIncompatible(codigo, unidadEsperada, parametro.Unidad);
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

    private static Error ErrorUnidadIncompatible(string codigo, string unidadEsperada, string unidadEncontrada) =>
        Error.Tecnico(
            CodigoErrorUnidadIncompatible,
            $"El parámetro normativo «{codigo}» registra la unidad «{unidadEncontrada}», incompatible con la unidad esperada ({unidadEsperada}).");
}
