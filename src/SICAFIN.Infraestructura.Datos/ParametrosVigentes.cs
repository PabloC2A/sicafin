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
    public Task<Dinero?> TopeActivos(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("TOPE_ACTIVOS", fecha, ct);

    /// <inheritdoc />
    public Task<Tasa?> PctMaxCreditoSocio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("PCT_CRED_SOCIO", fecha, ct);

    /// <inheritdoc />
    public Task<Tasa?> PctMaxAhorroSocio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerTasa("PCT_AHO_SOCIO", fecha, ct);

    /// <inheritdoc />
    public Task<Dinero?> UmbralResu(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("UMBRAL_RESU", fecha, ct);

    /// <inheritdoc />
    public Task<Dinero?> UmbralLicitud(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("UMBRAL_LICITUD", fecha, ct);

    /// <inheritdoc />
    public Task<Dinero?> EfectivoMaximo(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerDinero("EFECTIVO_MAXIMO", fecha, ct);

    /// <inheritdoc />
    public Task<int?> DiasAcumuladoUmbral(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("DIAS_ACUMULADO_UMBRAL", fecha, ct);

    /// <inheritdoc />
    public async Task<bool?> TopeResuInclusivo(DateOnly fecha, CancellationToken ct = default)
    {
        var parametro = await ObtenerVigente("TOPE_RESU_INCLUSIVO", fecha, ct).ConfigureAwait(false);
        return parametro is null ? null : parametro.Valor != 0;
    }

    /// <inheritdoc />
    public Task<int?> BaseDiasAnio(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("BASE_DIAS_ANIO", fecha, ct);

    /// <inheritdoc />
    public Task<int?> MesesInactividad(DateOnly fecha, CancellationToken ct = default) =>
        ObtenerEntero("MESES_INACTIVIDAD_CUENTA", fecha, ct);

    private async Task<Dinero?> ObtenerDinero(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        return parametro is null ? null : Dinero.DeCentavos(parametro.Valor);
    }

    private async Task<Tasa?> ObtenerTasa(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        if (parametro is null)
        {
            return null;
        }

        return string.Equals(parametro.Unidad, "PORCENTAJE_CENTESIMAS", StringComparison.Ordinal)
            ? Tasa.DeCentesimasDePorcentaje(parametro.Valor)
            : Tasa.DeMillonesimas(parametro.Valor);
    }

    private async Task<int?> ObtenerEntero(string codigo, DateOnly fecha, CancellationToken ct)
    {
        var parametro = await ObtenerVigente(codigo, fecha, ct).ConfigureAwait(false);
        return parametro is null ? null : checked((int)parametro.Valor);
    }
}
