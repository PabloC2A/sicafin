using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Catalogos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>cmp_catalogo_externo</c>,
/// <c>cmp_valor_catalogo</c> y <c>cmp_homologacion_codigo</c> (SCRUM-36, ADR-035).
/// </summary>
public sealed class CatalogoExternoRepositorio : ICatalogoExternoRepositorio
{
    private const string SqlColumnasCatalogo = """
        catalogo_id AS CatalogoId,
        ente_id AS EnteId,
        numero AS Numero,
        nombre AS Nombre,
        version_fuente AS VersionFuente,
        vigente_desde AS VigenteDesde
        """;

    private const string SqlObtenerPorClave = $"""
        SELECT {SqlColumnasCatalogo}
        FROM cmp_catalogo_externo
        WHERE ente_id = @enteId
          AND numero = @numero
          AND version_fuente = @versionFuente
        LIMIT 1;
        """;

    private const string SqlListarCatalogos = $"""
        SELECT {SqlColumnasCatalogo}
        FROM cmp_catalogo_externo
        WHERE (@enteId IS NULL OR ente_id = @enteId)
        ORDER BY numero ASC, vigente_desde DESC;
        """;

    private const string SqlListarValores = """
        SELECT
            valor_id AS ValorId,
            catalogo_id AS CatalogoId,
            codigo AS Codigo,
            descripcion AS Descripcion,
            vigente_desde AS VigenteDesde,
            vigente_hasta AS VigenteHasta
        FROM cmp_valor_catalogo
        WHERE catalogo_id = @catalogoId
        ORDER BY codigo ASC, vigente_desde ASC;
        """;

    private const string SqlListarHomologacionesPorCatalogo = """
        SELECT
            h.homologacion_id AS HomologacionId,
            h.lista_interna AS ListaInterna,
            h.valor_interno AS ValorInterno,
            h.valor_id AS ValorId,
            h.vigente_desde AS VigenteDesde,
            h.vigente_hasta AS VigenteHasta
        FROM cmp_homologacion_codigo h
        INNER JOIN cmp_valor_catalogo v ON v.valor_id = h.valor_id
        WHERE v.catalogo_id = @catalogoId
        ORDER BY h.lista_interna ASC, h.valor_interno ASC, h.vigente_desde ASC;
        """;

    private const string SqlListarParaTraduccion = """
        SELECT
            h.homologacion_id AS HomologacionId,
            h.lista_interna AS ListaInterna,
            h.valor_interno AS ValorInterno,
            h.valor_id AS HomologacionValorId,
            h.vigente_desde AS HomologacionDesde,
            h.vigente_hasta AS HomologacionHasta,
            v.valor_id AS ValorId,
            v.catalogo_id AS CatalogoId,
            v.codigo AS CodigoExterno,
            v.descripcion AS Descripcion,
            v.vigente_desde AS ValorDesde,
            v.vigente_hasta AS ValorHasta,
            c.numero AS CatalogoNumero
        FROM cmp_homologacion_codigo h
        INNER JOIN cmp_valor_catalogo v ON v.valor_id = h.valor_id
        INNER JOIN cmp_catalogo_externo c ON c.catalogo_id = v.catalogo_id
        INNER JOIN reg_ente_regulador e ON e.ente_id = c.ente_id
        WHERE h.lista_interna = @listaInterna
          AND c.vigente_desde <= @fechaOperativa
          AND (@catalogoNumero IS NULL OR c.numero = @catalogoNumero)
          AND (@enteCodigo IS NULL OR e.codigo = @enteCodigo)
          AND (@catalogoId IS NULL OR c.catalogo_id = @catalogoId)
        ORDER BY c.vigente_desde DESC, h.vigente_desde DESC;
        """;

    private const string SqlInsertarCatalogo = """
        INSERT INTO cmp_catalogo_externo (
            catalogo_id, ente_id, numero, nombre, version_fuente, vigente_desde
        ) VALUES (
            @catalogoId, @enteId, @numero, @nombre, @versionFuente, @vigenteDesde
        );
        """;

    private const string SqlInsertarValor = """
        INSERT INTO cmp_valor_catalogo (
            valor_id, catalogo_id, codigo, descripcion, vigente_desde, vigente_hasta
        ) VALUES (
            @valorId, @catalogoId, @codigo, @descripcion, @vigenteDesde, @vigenteHasta
        );
        """;

    private const string SqlInsertarHomologacion = """
        INSERT INTO cmp_homologacion_codigo (
            homologacion_id, lista_interna, valor_interno, valor_id, vigente_desde, vigente_hasta
        ) VALUES (
            @homologacionId, @listaInterna, @valorInterno, @valorId, @vigenteDesde, @vigenteHasta
        );
        """;

    /// <summary>Inicializa el repositorio registrando manejadores SQLite.</summary>
    public CatalogoExternoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<CatalogoExterno?> ObtenerPorClave(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid enteId,
        string numero,
        string versionFuente,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaCatalogo>(
            transaccion,
            SqlObtenerPorClave,
            new { enteId, numero, versionFuente },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : CatalogoExterno.Reconstruir(fila.CatalogoId, fila.EnteId, fila.Numero, fila.Nombre, fila.VersionFuente, fila.VigenteDesde);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CatalogoExterno>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? enteId = null,
        bool incluirDetalle = true,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaCatalogo>(
            transaccion,
            SqlListarCatalogos,
            new { enteId },
            ct).ConfigureAwait(false);

        var resultado = new List<CatalogoExterno>(filas.Count);
        foreach (var f in filas)
        {
            IReadOnlyList<ValorCatalogo> valores = [];
            IReadOnlyList<HomologacionCodigo> homologaciones = [];

            if (incluirDetalle)
            {
                valores = await ListarValoresPorCatalogo(transaccion, f.CatalogoId, ct).ConfigureAwait(false);
                homologaciones = await ListarHomologacionesPorCatalogo(transaccion, f.CatalogoId, ct).ConfigureAwait(false);
            }

            resultado.Add(CatalogoExterno.Reconstruir(
                f.CatalogoId,
                f.EnteId,
                f.Numero,
                f.Nombre,
                f.VersionFuente,
                f.VigenteDesde,
                valores,
                homologaciones));
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ValorCatalogo>> ListarValoresPorCatalogo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid catalogoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaValor>(
            transaccion,
            SqlListarValores,
            new { catalogoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(v => ValorCatalogo.Reconstruir(v.ValorId, v.CatalogoId, v.Codigo, v.Descripcion, v.VigenteDesde, v.VigenteHasta))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<HomologacionCodigo>> ListarHomologacionesPorCatalogo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid catalogoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaHomologacion>(
            transaccion,
            SqlListarHomologacionesPorCatalogo,
            new { catalogoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(h => HomologacionCodigo.Reconstruir(
                h.HomologacionId,
                h.ListaInterna,
                h.ValorInterno,
                h.ValorId,
                h.VigenteDesde,
                h.VigenteHasta))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(HomologacionCodigo Homologacion, ValorCatalogo Valor, string CatalogoNumero)>> ListarParaTraduccion(
        ITransaccionUnidadDeTrabajo transaccion,
        string listaInterna,
        DateOnly fechaOperativa,
        string? catalogoNumero = null,
        string? enteCodigo = null,
        Guid? catalogoId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaTraduccion>(
            transaccion,
            SqlListarParaTraduccion,
            new { listaInterna, fechaOperativa, catalogoNumero, enteCodigo, catalogoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => (
                HomologacionCodigo.Reconstruir(
                    f.HomologacionId,
                    f.ListaInterna,
                    f.ValorInterno,
                    f.HomologacionValorId,
                    f.HomologacionDesde,
                    f.HomologacionHasta),
                ValorCatalogo.Reconstruir(
                    f.ValorId,
                    f.CatalogoId,
                    f.CodigoExterno,
                    f.Descripcion,
                    f.ValorDesde,
                    f.ValorHasta),
                f.CatalogoNumero))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task InsertarCatalogo(
        ITransaccionUnidadDeTrabajo transaccion,
        CatalogoExterno catalogo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(catalogo);

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarCatalogo,
                new
                {
                    catalogoId = catalogo.CatalogoId,
                    enteId = catalogo.EnteId,
                    numero = catalogo.Numero,
                    nombre = catalogo.Nombre,
                    versionFuente = catalogo.VersionFuente,
                    vigenteDesde = catalogo.VigenteDesde,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        await InsertarValoresYHomologaciones(transaccion, catalogo.Valores, catalogo.Homologaciones, ct).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task InsertarValoresYHomologaciones(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<ValorCatalogo> valores,
        IReadOnlyList<HomologacionCodigo> homologaciones,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(valores);
        ArgumentNullException.ThrowIfNull(homologaciones);

        foreach (var v in valores)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarValor,
                    new
                    {
                        valorId = v.ValorId,
                        catalogoId = v.CatalogoId,
                        codigo = v.Codigo,
                        descripcion = v.Descripcion,
                        vigenteDesde = v.VigenteDesde,
                        vigenteHasta = v.VigenteHasta,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }

        foreach (var h in homologaciones)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlInsertarHomologacion,
                    new
                    {
                        homologacionId = h.HomologacionId,
                        listaInterna = h.ListaInterna,
                        valorInterno = h.ValorInterno,
                        valorId = h.ValorId,
                        vigenteDesde = h.VigenteDesde,
                        vigenteHasta = h.VigenteHasta,
                    },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private sealed record FilaCatalogo(
        Guid CatalogoId,
        Guid EnteId,
        string Numero,
        string Nombre,
        string VersionFuente,
        DateOnly VigenteDesde);

    private sealed record FilaValor(
        Guid ValorId,
        Guid CatalogoId,
        string Codigo,
        string Descripcion,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta);

    private sealed record FilaHomologacion(
        Guid HomologacionId,
        string ListaInterna,
        string ValorInterno,
        Guid ValorId,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta);

    private sealed record FilaTraduccion(
        Guid HomologacionId,
        string ListaInterna,
        string ValorInterno,
        Guid HomologacionValorId,
        DateOnly HomologacionDesde,
        DateOnly? HomologacionHasta,
        Guid ValorId,
        Guid CatalogoId,
        string CodigoExterno,
        string Descripcion,
        DateOnly ValorDesde,
        DateOnly? ValorHasta,
        string CatalogoNumero);
}
