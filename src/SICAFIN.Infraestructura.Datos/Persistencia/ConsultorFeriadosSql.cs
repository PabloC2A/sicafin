using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Infraestructura.Datos.Persistencia;

/// <summary>
/// Fuente única de verdad (SSOT) para consultar feriados vigentes en <c>reg_feriado</c>,
/// garantizando la misma semántica de vigencia en todos los plazos normativos (UAFE, LOPDP,
/// bloqueos de ahorro, gobierno y suplencias).
/// </summary>
internal static class ConsultorFeriadosSql
{
    private const string SqlFeriadosVigentesEnRango = """
        SELECT DISTINCT fecha
        FROM reg_feriado
        WHERE fecha BETWEEN @desde AND @hasta
          AND vigente_desde <= @hasta
          AND (vigente_hasta IS NULL OR vigente_hasta >= @desde)
        ORDER BY fecha;
        """;

    public static async Task<IReadOnlyCollection<DateOnly>> ListarVigentesEnTransaccion(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<DateOnly>(
            transaccion,
            SqlFeriadosVigentesEnRango,
            new { desde, hasta },
            ct).ConfigureAwait(false);

        return filas;
    }

    public static async Task<IReadOnlyCollection<DateOnly>> ListarVigentes(
        ConsultaSql consultas,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consultas);

        var filas = await consultas.Consultar<DateOnly>(
            SqlFeriadosVigentesEnRango,
            new { desde, hasta },
            ct).ConfigureAwait(false);

        return filas;
    }
}
