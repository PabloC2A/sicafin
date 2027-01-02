using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

public sealed class ListadoCreditoRepositorio : IListadoCreditoRepositorio
{
    private const string BaseSolicitudes = """
        SELECT '' AS CreditoId, s.solicitud_id AS SolicitudId, '' AS NumeroOperacion,
               s.socio_id AS SocioId, s.estado AS Estado, s.monto AS MontoCentavos
        FROM cre_solicitud_credito s
        """;

    private const string BaseCreditos = """
        SELECT c.credito_id AS CreditoId, c.solicitud_id AS SolicitudId, c.numero_operacion AS NumeroOperacion,
               c.socio_id AS SocioId, c.estado AS Estado, c.monto AS MontoCentavos
        FROM cre_credito c
        """;

    public async Task<PaginaListadoCredito> ListarAsync(
        ITransaccionUnidadDeTrabajo transaccion, FiltroListadoCredito filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(filtro);
        // Solo se selecciona entre dos fragmentos constantes; los valores del usuario son parámetros.
        var origen = filtro.Solicitudes ? BaseSolicitudes : BaseCreditos;
        var baseSql = "WITH origen AS (" + origen + """
            ), datos AS (
                SELECT CAST(o.CreditoId AS TEXT) AS CreditoId, CAST(o.SolicitudId AS TEXT) AS SolicitudId,
                       CAST(o.NumeroOperacion AS TEXT) AS NumeroOperacion, CAST(o.Estado AS TEXT) AS Estado,
                       CAST(o.MontoCentavos AS INTEGER) AS MontoCentavos,
                       CAST(CASE WHEN p.tipo_persona = 'J' THEN coalesce(p.razon_social, '')
                            ELSE trim(p.nombres || ' ' || coalesce(p.apellidos, '')) END AS TEXT) AS NombreSocio,
                       CAST(CASE WHEN length(p.identificacion) > 4 THEN '****' || substr(p.identificacion, -4)
                            ELSE '****' END AS TEXT) AS IdentificacionEnmascarada,
                       p.identificacion AS Identificacion, s.numero_socio AS NumeroSocio
                FROM origen o
                JOIN per_socio s ON s.socio_id = o.SocioId
                JOIN per_persona p ON p.persona_id = s.persona_id
            ), buscado AS (
                SELECT * FROM datos
                WHERE @busqueda = '' OR instr(lower(NombreSocio), lower(@busqueda)) > 0
                   OR (@buscarIdentificacion = 1 AND Identificacion = @busqueda)
                   OR instr(lower(NumeroOperacion), lower(@busqueda)) > 0
                   OR instr(lower(NumeroSocio), lower(@busqueda)) > 0
                   OR instr(lower(SolicitudId), lower(@busqueda)) > 0
                   OR instr(lower(CreditoId), lower(@busqueda)) > 0
            )
            """;
        var parametros = new
        {
            busqueda = filtro.Busqueda,
            estado = filtro.Estado,
            limite = filtro.TamanoPagina,
            buscarIdentificacion = filtro.BuscarIdentificacion,
            salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina,
        };
        var conteos = await transaccion.Conexion.QueryAsync<ConteoEstado>(
            new CommandDefinition(baseSql + " SELECT Estado, count(*) AS Cantidad FROM buscado GROUP BY Estado",
                parametros, transaccion.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        var porEstado = conteos.ToDictionary(x => x.Estado, x => x.Cantidad, StringComparer.Ordinal);
        var total = filtro.Estado.Length == 0 ? porEstado.Values.Sum() : porEstado.GetValueOrDefault(filtro.Estado);
        if (total == 0)
        {
            return new PaginaListadoCredito([], 0, porEstado);
        }

        if (parametros.salto >= total)
        {
            var ultimaPagina = (int)Math.Max(1L, Math.Min(int.MaxValue, ((total - 1) / filtro.TamanoPagina) + 1));
            parametros = parametros with { salto = (long)(ultimaPagina - 1) * filtro.TamanoPagina };
        }

        var filas = await transaccion.Conexion.QueryAsync<FilaListadoCreditoDb>(
            new CommandDefinition(baseSql + """
                 SELECT CreditoId, SolicitudId, NumeroOperacion, NombreSocio, IdentificacionEnmascarada, Estado, MontoCentavos
                 FROM buscado WHERE @estado = '' OR Estado = @estado
                 ORDER BY NombreSocio COLLATE NOCASE, NumeroOperacion, SolicitudId, CreditoId
                 LIMIT @limite OFFSET @salto
                """, parametros, transaccion.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return new PaginaListadoCredito([.. filas.Select(static f => f.ToModelo())], total, porEstado);
    }

    private sealed class FilaListadoCreditoDb
    {
        public string CreditoId { get; init; } = string.Empty;
        public string SolicitudId { get; init; } = string.Empty;
        public string NumeroOperacion { get; init; } = string.Empty;
        public string NombreSocio { get; init; } = string.Empty;
        public string IdentificacionEnmascarada { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public long MontoCentavos { get; init; }

        public FilaListadoCredito ToModelo() => new(
            CreditoId, SolicitudId, NumeroOperacion, NombreSocio, IdentificacionEnmascarada, Estado, MontoCentavos);
    }

    private sealed class ConteoEstado
    {
        public string Estado { get; init; } = string.Empty;
        public long Cantidad { get; init; }
    }
}
