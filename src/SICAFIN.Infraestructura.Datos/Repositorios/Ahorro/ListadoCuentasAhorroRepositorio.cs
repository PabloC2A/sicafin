using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Ahorro;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Ahorro;

public sealed class ListadoCuentasAhorroRepositorio : IListadoCuentasAhorroRepositorio
{
    private const string BaseSql = """
        WITH datos AS (
            SELECT c.cuenta_ahorro_id AS CuentaAhorroId, c.socio_id AS SocioId,
                   c.numero_cuenta AS NumeroCuenta, c.fecha_apertura AS FechaApertura, c.estado AS Estado,
                   c.saldo_contable AS SaldoContableCentavos, c.saldo_bloqueado AS SaldoBloqueadoCentavos,
                   MAX(0, c.saldo_contable - c.saldo_bloqueado) AS SaldoDisponibleCentavos,
                   p.tipo_identificacion AS TipoIdentificacion, p.identificacion AS Identificacion,
                   CAST(CASE WHEN length(p.identificacion) > 4 THEN '****' || substr(p.identificacion, -4)
                             ELSE '****' END AS TEXT) AS IdentificacionEnmascarada,
                   CAST(CASE WHEN p.tipo_persona = 'J' THEN coalesce(p.razon_social, '')
                             ELSE trim(p.nombres || ' ' || coalesce(p.apellidos, '')) END AS TEXT) AS TitularNombre,
                   CAST(CASE WHEN p.tipo_persona = 'J' THEN coalesce(p.razon_social, '')
                             ELSE trim(coalesce(p.apellidos, '') || ' ' || p.nombres) END AS TEXT) AS NombreInvertido,
                   CAST(coalesce(pf.codigo, '') AS TEXT) AS ProductoCodigo,
                   CAST(coalesce(pf.nombre, '') AS TEXT) AS ProductoNombre
            FROM aho_cuenta_ahorro c
            JOIN per_socio s ON s.socio_id = c.socio_id
            JOIN per_persona p ON p.persona_id = s.persona_id
            LEFT JOIN aho_contrato_ahorro ca ON ca.cuenta_ahorro_id = c.cuenta_ahorro_id
            LEFT JOIN aho_version_producto vp ON vp.version_producto_id = ca.version_producto_id
            LEFT JOIN cmp_producto_financiero pf ON pf.producto_id = vp.producto_id
        ), filtrado AS (
            SELECT * FROM datos
            WHERE (@Estado = '' OR Estado = @Estado)
              AND (@Busqueda = '' OR NumeroCuenta LIKE @Patron ESCAPE '!'
                   OR instr(lower(replace(replace(replace(replace(replace(replace(replace(TitularNombre, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), lower(replace(replace(replace(replace(replace(replace(replace(@Busqueda, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü'))) > 0
                   OR instr(lower(replace(replace(replace(replace(replace(replace(replace(NombreInvertido, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), lower(replace(replace(replace(replace(replace(replace(replace(@Busqueda, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü'))) > 0
                   OR (@BuscarIdentificacion = 1 AND Identificacion = @Busqueda))
        )
        """;

    public async Task<PaginaCuentasAhorro> ListarAsync(ITransaccionUnidadDeTrabajo tx, FiltroListadoCuentasAhorro filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(filtro);
        var patron = "%" + filtro.Busqueda.Replace("!", "!!", StringComparison.Ordinal)
            .Replace("%", "!%", StringComparison.Ordinal).Replace("_", "!_", StringComparison.Ordinal) + "%";
        var parametros = new
        {
            filtro.Busqueda,
            filtro.Estado,
            filtro.BuscarIdentificacion,
            Patron = patron,
            Limite = filtro.TamanoPagina,
            Salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina
        };
        var total = await tx.Conexion.QuerySingleAsync<int>(new CommandDefinition(
            BaseSql + "SELECT count(*) FROM filtrado;", parametros, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        if (total == 0)
        {
            return new PaginaCuentasAhorro([], 0, filtro.Pagina, filtro.TamanoPagina);
        }

        var filas = await tx.Conexion.QueryAsync<FilaDb>(new CommandDefinition(BaseSql + """
            SELECT CuentaAhorroId, SocioId, NumeroCuenta, TitularNombre, TipoIdentificacion,
                   IdentificacionEnmascarada, ProductoCodigo, ProductoNombre, SaldoContableCentavos,
                   SaldoBloqueadoCentavos, SaldoDisponibleCentavos, Estado, FechaApertura
            FROM filtrado ORDER BY FechaApertura DESC, NumeroCuenta DESC, CuentaAhorroId DESC
            LIMIT @Limite OFFSET @Salto;
            """, parametros, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return new PaginaCuentasAhorro([.. filas.Select(static f => f.Modelo())], total, filtro.Pagina, filtro.TamanoPagina);
    }

    private sealed class FilaDb
    {
        public FilaDb() { }
        public string CuentaAhorroId { get; init; } = string.Empty;
        public string SocioId { get; init; } = string.Empty;
        public string NumeroCuenta { get; init; } = string.Empty;
        public string TitularNombre { get; init; } = string.Empty;
        public string TipoIdentificacion { get; init; } = string.Empty;
        public string IdentificacionEnmascarada { get; init; } = string.Empty;
        public string ProductoCodigo { get; init; } = string.Empty;
        public string ProductoNombre { get; init; } = string.Empty;
        public long SaldoContableCentavos { get; init; }
        public long SaldoBloqueadoCentavos { get; init; }
        public long SaldoDisponibleCentavos { get; init; }
        public string Estado { get; init; } = string.Empty;
        public string FechaApertura { get; init; } = string.Empty;
        public ResumenCuentaAhorroListado Modelo() => new(CuentaAhorroId, SocioId, NumeroCuenta, TitularNombre,
            TipoIdentificacion, IdentificacionEnmascarada, ProductoCodigo, ProductoNombre, SaldoContableCentavos,
            SaldoBloqueadoCentavos, SaldoDisponibleCentavos, Estado, FechaApertura);
    }
}
