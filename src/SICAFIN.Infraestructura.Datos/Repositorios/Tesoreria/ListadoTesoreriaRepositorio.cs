using Dapper;
using SICAFIN.Aplicacion.Puertos.Tesoreria;
using SICAFIN.Infraestructura.Datos.Conexion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Tesoreria;

public sealed class ListadoTesoreriaRepositorio(FabricaConexiones fabrica) : IListadoTesoreriaRepositorio
{
    private const string EntidadNombre = """
        CAST(CASE WHEN p.tipo_persona = 'J' THEN p.razon_social
                  ELSE trim(p.nombres || ' ' || coalesce(p.apellidos, '')) END AS TEXT)
        """;

    private const string NumeroCuentaVisible = """
        CAST(CASE WHEN length(c.numero) > 4 THEN '••••' || substr(c.numero, -4)
                  ELSE '•••• · ' || upper(substr(c.cuenta_inst_id, -8)) END AS TEXT)
        """;

    private const string Entidades = """
        SELECT e.entidad_sfn_id AS Id, e.codigo_entidad AS Referencia,
               e.tipo AS Tipo, CAST('REGISTRADA' AS TEXT) AS Estado,
               e.entidad_sfn_id AS EntidadSfnId, p.persona_id AS PersonaId,
               p.identificacion AS Identificacion,
        """ + " " + EntidadNombre + """
         AS Nombre
        FROM tes_entidad_sfn e
        JOIN per_persona p ON p.persona_id = e.persona_id
        """;

    private const string Cuentas = """
        SELECT c.cuenta_inst_id AS Id, c.entidad_sfn_id AS EntidadSfnId, c.cuenta_inst_id AS CuentaInstId,
               c.numero AS NumeroExacto, c.tipo AS Tipo, CAST('REGISTRADA' AS TEXT) AS Estado,
        """ + " " + NumeroCuentaVisible + " AS Referencia, " + EntidadNombre + """
         AS Nombre
        FROM tes_cuenta_institucional c
        JOIN tes_entidad_sfn e ON e.entidad_sfn_id = c.entidad_sfn_id
        JOIN per_persona p ON p.persona_id = e.persona_id
        """;

    private const string Ordenes = """
        SELECT t.transaccion_id AS Id, t.comprobante AS Referencia, CAST(CASE WHEN a.glosa GLOB '*[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]*' THEN 'Concepto con datos reservados' ELSE a.glosa END AS TEXT) AS Nombre,
               t.estado AS Estado, tp.codigo AS Tipo, t.fecha_contable AS Fecha, t.valor AS MontoCentavos
        FROM tes_transaccion t
        JOIN tes_tipo_transaccion tp ON tp.tipo_id = t.tipo_id
        JOIN con_asiento_contable a ON a.asiento_id = t.asiento_id
        WHERE ((@ingreso <> 0 AND tp.codigo = 'ORDEN_INGRESO') OR (@pago <> 0 AND tp.codigo = 'ORDEN_PAGO'))
        """;

    private const string Conciliaciones = """
        SELECT cb.conciliacion_id AS Id, cb.cuenta_inst_id AS CuentaInstId, cb.periodo AS Periodo,
               CAST(CASE WHEN cb.revisado_por IS NULL THEN 'PENDIENTE' ELSE 'REVISADA' END AS TEXT) AS Estado,
               cb.diferencia AS MontoCentavos,
        """ + " " + NumeroCuentaVisible + " AS Referencia, " + EntidadNombre + """
         AS Nombre
        FROM tes_conciliacion_bancaria cb
        JOIN tes_cuenta_institucional c ON c.cuenta_inst_id = cb.cuenta_inst_id
        JOIN tes_entidad_sfn e ON e.entidad_sfn_id = c.entidad_sfn_id
        JOIN per_persona p ON p.persona_id = e.persona_id
        """;

    private const string Inversiones = """
        SELECT i.inversion_id AS Id, i.entidad_sfn_id AS EntidadSfnId,
               CAST(coalesce(a.numero, 'Ref. ' || upper(substr(i.inversion_id, -8))) AS TEXT) AS Referencia,
               e.codigo_entidad AS CodigoEntidad, i.tipo AS Tipo, i.estado AS Estado,
               i.vencimiento AS Fecha, i.monto AS MontoCentavos,
        """ + " " + EntidadNombre + """
         AS Nombre
        FROM tes_inversion i
        JOIN tes_entidad_sfn e ON e.entidad_sfn_id = i.entidad_sfn_id
        JOIN per_persona p ON p.persona_id = e.persona_id
        LEFT JOIN con_asiento_contable a ON a.asiento_id = i.asiento_id
        """;

    public async Task<PaginaListadoTesoreria> ListarAsync(
        RecursoListadoTesoreria recurso,
        FiltroListadoTesoreria filtro, AccesoListadoTesoreria acceso, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fabrica);
        ArgumentNullException.ThrowIfNull(filtro);
        ArgumentNullException.ThrowIfNull(acceso);
        ArgumentOutOfRangeException.ThrowIfLessThan(filtro.TamanoPagina, 1);
        (string origen, string criterios, string orden) = recurso switch
        {
            RecursoListadoTesoreria.Entidades => (Entidades,
                BuscarEn("Referencia") + " OR (@identificacion <> 0 AND Identificacion = @exacta COLLATE NOCASE)",
                "Nombre COLLATE NOCASE, Referencia, Id"),
            RecursoListadoTesoreria.Cuentas => (Cuentas,
                "NumeroExacto = @exacta COLLATE NOCASE", "Nombre COLLATE NOCASE, Referencia, Id"),
            RecursoListadoTesoreria.Ordenes => (Ordenes,
                BuscarEn("Referencia"), "Fecha DESC, Referencia, Id"),
            RecursoListadoTesoreria.Conciliaciones => (Conciliaciones,
                "0", "Periodo DESC, Nombre COLLATE NOCASE, Referencia, Id"),
            RecursoListadoTesoreria.Inversiones => (Inversiones,
                BuscarEn("CodigoEntidad") + " OR Referencia = @exacta COLLATE NOCASE", "Fecha DESC, Referencia, Id"),
            _ => throw new ArgumentOutOfRangeException(nameof(recurso)),
        };
        string seleccion = recurso switch
        {
            RecursoListadoTesoreria.Cuentas or RecursoListadoTesoreria.Inversiones =>
                " AND (@entidad = '' OR EntidadSfnId = @entidad)",
            RecursoListadoTesoreria.Ordenes => " AND (@tipo = '' OR Tipo = @tipo)",
            RecursoListadoTesoreria.Conciliaciones => " AND (@cuenta = '' OR CuentaInstId = @cuenta) AND (@periodo = '' OR Periodo = @periodo)",
            _ => string.Empty,
        };
        string filtrado = $" FROM ({origen}) WHERE (@estado = '' OR Estado = @estado)"
            + $" AND (@busqueda = '' OR {BuscarEn("Nombre")} OR {criterios}){seleccion}";
        var pagina = Math.Max(1, filtro.Pagina);
        var parametros = new
        {
            busqueda = NormalizacionBusquedaSqlite.Normalizar(filtro.Busqueda),
            exacta = filtro.Busqueda,
            estado = filtro.Estado,
            tipo = filtro.Tipo,
            entidad = filtro.EntidadSfnId,
            cuenta = filtro.CuentaInstId,
            periodo = filtro.Periodo,
            identificacion = acceso.Identificacion,
            ingreso = acceso.OrdenIngreso,
            pago = acceso.OrdenPago,
            limite = filtro.TamanoPagina,
            salto = (long)(pagina - 1) * filtro.TamanoPagina,
        };
        cancellationToken.ThrowIfCancellationRequested();
        await using var conexion = fabrica.Abrir();
        await using var tx = conexion.BeginTransaction(deferred: true);
        long total = await conexion.QuerySingleAsync<long>(
            new CommandDefinition("SELECT count(*)" + filtrado, parametros, tx,
                cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (total == 0)
        {
            return new PaginaListadoTesoreria([], 0, 1);
        }

        if (parametros.salto >= total)
        {
            pagina = (int)Math.Max(1L, ((total - 1) / filtro.TamanoPagina) + 1);
            parametros = parametros with { salto = (long)(pagina - 1) * filtro.TamanoPagina };
        }

        string columnas = recurso switch
        {
            RecursoListadoTesoreria.Entidades => "Tipo, EntidadSfnId, PersonaId",
            RecursoListadoTesoreria.Cuentas => "Tipo, EntidadSfnId, CuentaInstId",
            RecursoListadoTesoreria.Ordenes => "Tipo, Fecha, MontoCentavos",
            RecursoListadoTesoreria.Conciliaciones => "CuentaInstId, Periodo, MontoCentavos",
            RecursoListadoTesoreria.Inversiones => "Tipo, EntidadSfnId, Fecha, MontoCentavos",
            _ => throw new ArgumentOutOfRangeException(nameof(recurso)),
        };
        IEnumerable<FilaDb> filas = await conexion.QueryAsync<FilaDb>(
            new CommandDefinition($"SELECT Id, Referencia, Nombre, Estado, {columnas}{filtrado} ORDER BY {orden} LIMIT @limite OFFSET @salto",
                parametros, tx, cancellationToken: cancellationToken)).ConfigureAwait(false);
        return new PaginaListadoTesoreria([.. filas.Select(static fila => fila.ToModelo())], total, pagina);
    }

    private static string BuscarEn(string columna) =>
        $"instr(lower(replace(replace(replace(replace(replace(replace(replace({columna}, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), @busqueda) > 0";

    private sealed class FilaDb
    {
        public string Id { get; init; } = string.Empty;
        public string Referencia { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public string Tipo { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string Periodo { get; init; } = string.Empty;
        public string Fecha { get; init; } = string.Empty;
        public long MontoCentavos { get; init; }
        public string EntidadSfnId { get; init; } = string.Empty;
        public string CuentaInstId { get; init; } = string.Empty;
        public string PersonaId { get; init; } = string.Empty;

        public FilaListadoTesoreria ToModelo() =>
            new(Id, Referencia, Nombre, Tipo, Estado, Periodo, Fecha, MontoCentavos, EntidadSfnId, CuentaInstId, PersonaId);
    }
}
