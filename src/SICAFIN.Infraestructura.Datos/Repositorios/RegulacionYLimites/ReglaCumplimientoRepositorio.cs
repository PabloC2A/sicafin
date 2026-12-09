using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.NormasYParametros;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="ReglaCumplimiento"/>
/// (<c>reg_regla_cumplimiento</c>; <c>CU-D12.6</c>, <c>SCRUM-96</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ReglaCumplimientoRepositorio : IReglaCumplimientoRepositorio
{
    public ReglaCumplimientoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<ReglaCumplimiento?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid reglaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT regla_id AS ReglaId,
                   articulo_id AS ArticuloId,
                   parametro_id AS ParametroId,
                   grupo_id AS GrupoId,
                   codigo AS Codigo,
                   descripcion AS Descripcion,
                   tipo_control AS TipoControl,
                   momento AS Momento,
                   expresion AS Expresion,
                   severidad AS Severidad
            FROM reg_regla_cumplimiento
            WHERE regla_id = @reglaId;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaRegla>(new CommandDefinition(
            sql,
            new { reglaId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<ReglaCumplimiento?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT regla_id AS ReglaId,
                   articulo_id AS ArticuloId,
                   parametro_id AS ParametroId,
                   grupo_id AS GrupoId,
                   codigo AS Codigo,
                   descripcion AS Descripcion,
                   tipo_control AS TipoControl,
                   momento AS Momento,
                   expresion AS Expresion,
                   severidad AS Severidad
            FROM reg_regla_cumplimiento
            WHERE codigo = @codigo;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaRegla>(new CommandDefinition(
            sql,
            new { codigo = codigo.Trim() },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return fila is null ? null : Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReglaCumplimiento>> Listar(
        ITransaccionUnidadDeTrabajo tx,
        Guid? grupoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT regla_id AS ReglaId,
                   articulo_id AS ArticuloId,
                   parametro_id AS ParametroId,
                   grupo_id AS GrupoId,
                   codigo AS Codigo,
                   descripcion AS Descripcion,
                   tipo_control AS TipoControl,
                   momento AS Momento,
                   expresion AS Expresion,
                   severidad AS Severidad
            FROM reg_regla_cumplimiento
            WHERE (@grupoId IS NULL OR grupo_id = @grupoId)
            ORDER BY codigo ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaRegla>(new CommandDefinition(
            sql,
            new { grupoId = grupoId is { } g ? g.ToString("D") : null },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        return [.. filas.Select(Mapear)];
    }

    /// <inheritdoc />
    public async Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        ReglaCumplimiento regla,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(regla);

        const string sql = """
            INSERT INTO reg_regla_cumplimiento (
                regla_id,
                articulo_id,
                parametro_id,
                grupo_id,
                codigo,
                descripcion,
                tipo_control,
                momento,
                expresion,
                severidad)
            VALUES (
                @reglaId,
                @articuloId,
                @parametroId,
                @grupoId,
                @codigo,
                @descripcion,
                @tipoControl,
                @momento,
                @expresion,
                @severidad);
            """;

        await tx.Conexion.ExecuteAsync(new CommandDefinition(
            sql,
            new
            {
                reglaId = regla.ReglaId,
                articuloId = regla.ArticuloId,
                parametroId = regla.ParametroId,
                grupoId = regla.GrupoId,
                codigo = regla.Codigo,
                descripcion = regla.Descripcion,
                tipoControl = regla.TipoControlComoTexto(),
                momento = regla.MomentoComoTexto(),
                expresion = regla.Expresion,
                severidad = regla.SeveridadComoTexto(),
            },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteParametroNormativo(
        ITransaccionUnidadDeTrabajo tx,
        Guid parametroId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM reg_parametro_normativo
                WHERE parametro_id = @parametroId
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { parametroId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteGrupoCaja(
        ITransaccionUnidadDeTrabajo tx,
        Guid grupoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT EXISTS (
                SELECT 1
                FROM reg_grupo_caja
                WHERE grupo_id = @grupoId
            );
            """;

        return await tx.Conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            sql,
            new { grupoId },
            tx.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    private static ReglaCumplimiento Mapear(FilaRegla fila)
    {
        var tipoControl = ReglaCumplimiento.ParsearTipoControl(fila.TipoControl);
        if (tipoControl.EsFallo)
        {
            throw new InvalidOperationException(
                $"Valor corrupto de tipo_control '{fila.TipoControl}' en reg_regla_cumplimiento ({fila.ReglaId}): {tipoControl.Error.Mensaje}");
        }

        var momento = ReglaCumplimiento.ParsearMomento(fila.Momento);
        if (momento.EsFallo)
        {
            throw new InvalidOperationException(
                $"Valor corrupto de momento '{fila.Momento}' en reg_regla_cumplimiento ({fila.ReglaId}): {momento.Error.Mensaje}");
        }

        var severidad = ReglaCumplimiento.ParsearSeveridad(fila.Severidad);
        if (severidad.EsFallo)
        {
            throw new InvalidOperationException(
                $"Valor corrupto de severidad '{fila.Severidad}' en reg_regla_cumplimiento ({fila.ReglaId}): {severidad.Error.Mensaje}");
        }

        return ReglaCumplimiento.Rehidratar(
            fila.ReglaId,
            fila.ArticuloId,
            fila.ParametroId,
            fila.GrupoId,
            fila.Codigo,
            fila.Descripcion,
            tipoControl.Valor,
            momento.Valor,
            fila.Expresion,
            severidad.Valor);
    }

    private sealed class FilaRegla
    {
        public Guid ReglaId { get; init; }
        public Guid ArticuloId { get; init; }
        public Guid ParametroId { get; init; }
        public Guid? GrupoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public string TipoControl { get; init; } = string.Empty;
        public string Momento { get; init; } = string.Empty;
        public string Expresion { get; init; } = string.Empty;
        public string Severidad { get; init; } = string.Empty;
    }
}
