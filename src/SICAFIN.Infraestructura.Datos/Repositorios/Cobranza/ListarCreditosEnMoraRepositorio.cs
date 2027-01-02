using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Cobranza;

public sealed class ListarCreditosEnMoraRepositorio(FabricaConexiones fabrica) : IListarCreditosEnMoraRepositorio
{
    private const string Datos = """
        WITH datos AS (
          SELECT CAST(c.credito_id AS TEXT) AS CreditoId, c.numero_operacion AS NumeroOperacion,
                 CAST(c.socio_id AS TEXT) AS SocioId, s.numero_socio AS NumeroSocio,
                 CAST(CASE WHEN p.tipo_persona = 'J' AND p.razon_social IS NOT NULL THEN p.razon_social
                      ELSE trim(p.nombres || ' ' || coalesce(p.apellidos, '')) END AS TEXT) AS NombreSocio,
                 c.saldo_capital AS SaldoCapitalCentavos,
                 SUM(CASE WHEN q.capital > q.capital_pagado THEN q.capital - q.capital_pagado ELSE 0 END) AS CapitalVencidoCentavos,
                 CAST(julianday(@fechaCorte) - julianday(MIN(q.vencimiento)) AS INTEGER) AS DiasMora,
                 COUNT(q.cuota_id) AS CuotasVencidas, c.estado_cartera AS EstadoCartera,
                 CAST(MIN(q.vencimiento) AS TEXT) AS FechaVencimientoMasAntigua
          FROM cre_credito c
          JOIN per_socio s ON s.socio_id = c.socio_id
          JOIN per_persona p ON p.persona_id = s.persona_id
          JOIN cre_cuota_credito q ON q.credito_id = c.credito_id
          WHERE c.estado = 'VIGENTE' AND q.estado <> 'PAGADA' AND q.vencimiento < @fechaCorte
            AND (q.capital > q.capital_pagado OR q.interes > q.interes_pagado)
          GROUP BY c.credito_id, c.numero_operacion, c.socio_id, s.numero_socio, p.tipo_persona,
                   p.razon_social, p.nombres, p.apellidos, c.saldo_capital, c.estado_cartera
        ), filtrados AS (
          SELECT * FROM datos
          WHERE @busqueda = '' OR instr(lower(NumeroOperacion), @busqueda) > 0
            OR instr(lower(NumeroSocio), @busqueda) > 0
            OR instr(lower(replace(replace(replace(replace(replace(replace(replace(
                NombreSocio, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), @busqueda) > 0
        )
        """;

    public async Task<DateOnly?> ObtenerFechaOperativaAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        var fecha = await conexion.QuerySingleOrDefaultAsync<string>(new CommandDefinition("""
            SELECT fecha_negocio FROM reg_fecha_operativa
            WHERE estado = 'ABIERTA' ORDER BY fecha_negocio DESC LIMIT 1;
            """, cancellationToken: ct)).ConfigureAwait(false);
        return fecha is null ? null : DateOnly.ParseExact(fecha, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public async Task<PaginaListadoMora> ListarAsync(FiltroListadoMora filtro, DateOnly fechaCorte, int diasJudicial, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var transaccion = conexion.BeginTransaction(deferred: true);
        var parametros = new
        {
            busqueda = NormalizacionBusquedaSqlite.Normalizar(filtro.Busqueda),
            fechaCorte = fechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            diasJudicial,
            limite = filtro.TamanoPagina,
            salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina,
        };
        var resumen = await conexion.QuerySingleAsync<ResumenDb>(new CommandDefinition(Datos + """
             SELECT count(*) AS TotalRegistros, coalesce(sum(DiasMora >= @diasJudicial), 0) AS TotalEtapaJudicial,
                    coalesce(max(DiasMora), 0) AS MaximoDiasMora FROM filtrados;
            """, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        if (resumen.TotalRegistros == 0)
        {
            return new PaginaListadoMora(0, resumen.TotalEtapaJudicial, resumen.MaximoDiasMora, []);
        }

        if (parametros.salto >= resumen.TotalRegistros)
        {
            var ultimaPagina = (int)Math.Max(1L, Math.Min(int.MaxValue, ((resumen.TotalRegistros - 1) / filtro.TamanoPagina) + 1));
            parametros = parametros with { salto = (long)(ultimaPagina - 1) * filtro.TamanoPagina };
        }
        var filas = await conexion.QueryAsync<FilaDb>(new CommandDefinition(Datos + """
             SELECT * FROM filtrados ORDER BY DiasMora DESC, NumeroOperacion, CreditoId
             LIMIT @limite OFFSET @salto;
            """, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return new PaginaListadoMora(resumen.TotalRegistros, resumen.TotalEtapaJudicial, resumen.MaximoDiasMora,
            [.. filas.Select(f => f.AModelo())]);
    }

    private sealed class ResumenDb
    {
        public long TotalRegistros { get; init; }
        public long TotalEtapaJudicial { get; init; }
        public int MaximoDiasMora { get; init; }
    }

    private sealed class FilaDb
    {
        public string CreditoId { get; init; } = string.Empty;
        public string NumeroOperacion { get; init; } = string.Empty;
        public string SocioId { get; init; } = string.Empty;
        public string NumeroSocio { get; init; } = string.Empty;
        public string NombreSocio { get; init; } = string.Empty;
        public long SaldoCapitalCentavos { get; init; }
        public long CapitalVencidoCentavos { get; init; }
        public int DiasMora { get; init; }
        public int CuotasVencidas { get; init; }
        public string EstadoCartera { get; init; } = string.Empty;
        public string FechaVencimientoMasAntigua { get; init; } = string.Empty;

        public CreditoEnMoraDatos AModelo() => new(Guid.Parse(CreditoId), NumeroOperacion, Guid.Parse(SocioId), NumeroSocio,
            NombreSocio, SaldoCapitalCentavos, CapitalVencidoCentavos, DiasMora, CuotasVencidas, EstadoCartera,
            DateOnly.ParseExact(FechaVencimientoMasAntigua, "yyyy-MM-dd", CultureInfo.InvariantCulture));
    }
}
