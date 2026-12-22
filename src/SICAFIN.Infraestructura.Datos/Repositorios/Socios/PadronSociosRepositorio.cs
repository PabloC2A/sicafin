using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Socios;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Socios;

public sealed class PadronSociosRepositorio : IPadronSociosRepositorio
{
    private const string BasePadron = """
        WITH padron AS (
            SELECT s.socio_id AS SocioId, p.persona_id AS PersonaId, s.numero_socio AS NumeroSocio,
                   p.tipo_identificacion AS TipoIdentificacion, p.identificacion AS Identificacion,
                   CAST(CASE WHEN p.tipo_persona = 'J' THEN p.razon_social
                             ELSE trim(p.nombres || ' ' || coalesce(p.apellidos, '')) END AS TEXT) AS NombreCompleto,
                   CAST(CASE WHEN p.tipo_persona = 'J' THEN p.razon_social
                             ELSE trim(coalesce(p.apellidos, '') || ' ' || p.nombres) END AS TEXT) AS NombreInvertido,
                   s.estado AS Estado, s.fecha_ingreso AS FechaIngreso
            FROM per_socio s
            INNER JOIN per_persona p ON p.persona_id = s.persona_id
        ),
        filtrado AS (
            SELECT * FROM padron
            WHERE (@estado = '' OR Estado = @estado)
              AND (@busqueda = '' OR instr(lower(replace(replace(replace(replace(replace(replace(replace(NombreCompleto, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), lower(replace(replace(replace(replace(replace(replace(replace(@busqueda, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü'))) > 0
                   OR instr(lower(replace(replace(replace(replace(replace(replace(replace(NombreInvertido, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), lower(replace(replace(replace(replace(replace(replace(replace(@busqueda, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü'))) > 0
                   OR instr(lower(replace(replace(replace(replace(replace(replace(replace(Identificacion, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), lower(replace(replace(replace(replace(replace(replace(replace(@busqueda, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü'))) > 0
                   OR instr(lower(replace(replace(replace(replace(replace(replace(replace(NumeroSocio, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü')), lower(replace(replace(replace(replace(replace(replace(replace(@busqueda, 'Á', 'á'), 'É', 'é'), 'Í', 'í'), 'Ó', 'ó'), 'Ú', 'ú'), 'Ñ', 'ñ'), 'Ü', 'ü'))) > 0)
        )

        """;

    private const string SqlConteo = BasePadron + """
        SELECT (SELECT count(*) FROM filtrado) AS TotalRegistros,
               count(*) AS TotalPadron,
               count(*) FILTER (WHERE Estado = 'ACTIVO') AS TotalActivos,
               count(*) FILTER (WHERE Estado IN ('RETIRADO', 'EXCLUIDO', 'FALLECIDO')) AS TotalInactivosOBaja,
               count(*) FILTER (WHERE Estado = 'FALLECIDO') AS TotalFallecidos
        FROM padron;
        """;

    private const string SqlPagina = BasePadron + """
        SELECT SocioId, PersonaId, NumeroSocio, TipoIdentificacion, Identificacion, NombreCompleto, Estado, FechaIngreso,
               CAST(coalesce((SELECT c.valor FROM per_persona_contacto c
                              WHERE c.persona_id = f.PersonaId AND c.tipo = 'EMAIL' AND c.principal = 1
                              ORDER BY c.contacto_id LIMIT 1), '') AS TEXT) AS CorreoPrincipal,
               CAST(coalesce((SELECT c.valor FROM per_persona_contacto c
                              WHERE c.persona_id = f.PersonaId AND c.tipo = 'CELULAR' AND c.principal = 1
                              ORDER BY c.contacto_id LIMIT 1), '') AS TEXT) AS TelefonoPrincipal
        FROM filtrado f
        ORDER BY NombreCompleto COLLATE NOCASE, NumeroSocio, SocioId
        LIMIT @limite OFFSET @salto;
        """;

    public async Task<PaginaPadronSocios> ListarAsync(ITransaccionUnidadDeTrabajo transaccion, FiltroPadronSocios filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(filtro);
        var parametros = new
        {
            busqueda = filtro.Busqueda,
            estado = filtro.Estado,
            limite = filtro.TamanoPagina,
            salto = (long)(filtro.Pagina - 1) * filtro.TamanoPagina,
        };
        var conteo = await transaccion.Conexion.QuerySingleAsync<ConteoPadronSocios>(
            new CommandDefinition(SqlConteo, parametros, transaccion.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        if (conteo.TotalRegistros == 0)
        {
            return new PaginaPadronSocios([], conteo);
        }

        var filas = await transaccion.Conexion.QueryAsync<FilaPadronDb>(
            new CommandDefinition(SqlPagina, parametros, transaccion.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return new PaginaPadronSocios([.. filas.Select(static f => f.ToModelo())], conteo);
    }

    private sealed class FilaPadronDb
    {
        public string SocioId { get; init; } = string.Empty;
        public string PersonaId { get; init; } = string.Empty;
        public string NumeroSocio { get; init; } = string.Empty;
        public string TipoIdentificacion { get; init; } = string.Empty;
        public string Identificacion { get; init; } = string.Empty;
        public string NombreCompleto { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public string FechaIngreso { get; init; } = string.Empty;
        public string CorreoPrincipal { get; init; } = string.Empty;
        public string TelefonoPrincipal { get; init; } = string.Empty;

        public FilaPadronSocios ToModelo() => new(
            SocioId,
            PersonaId,
            NumeroSocio,
            TipoIdentificacion,
            Identificacion,
            NombreCompleto,
            Estado,
            FechaIngreso,
            CorreoPrincipal,
            TelefonoPrincipal);
    }
}
