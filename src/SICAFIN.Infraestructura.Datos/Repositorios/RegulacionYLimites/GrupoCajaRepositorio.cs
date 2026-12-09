using Dapper;
using SICAFIN.Aplicacion.Gobierno;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>Lee grupos de caja y sus requisitos desde SQLite (<c>reg_grupo_caja</c>, <c>reg_requisito_cargo</c>).</summary>
public sealed class GrupoCajaRepositorio : IGrupoCajaRepositorio
{
    private const string SqlGrupoPorId = """
        SELECT g.grupo_id AS GrupoId, g.codigo AS Codigo, g.activos_desde AS ActivosDesde,
               g.activos_hasta AS ActivosHasta, g.vocales_directivo AS VocalesDirectivo,
               g.vocales_control AS VocalesControl, g.regimen_prevencion AS RegimenPrevencion,
               r.requisito_id AS RequisitoId, r.cargo AS Cargo, r.requisito AS Requisito,
               r.vigente_desde AS VigenteDesde, r.vigente_hasta AS VigenteHasta
        FROM reg_grupo_caja g
        LEFT JOIN reg_requisito_cargo r ON r.grupo_id = g.grupo_id
        WHERE g.grupo_id = @grupoId
        ORDER BY r.cargo ASC, r.requisito ASC, r.requisito_id ASC;
        """;

    private const string SqlGrupoVigente = """
        SELECT g.grupo_id AS GrupoId, g.codigo AS Codigo, g.activos_desde AS ActivosDesde,
               g.activos_hasta AS ActivosHasta, g.vocales_directivo AS VocalesDirectivo,
               g.vocales_control AS VocalesControl, g.regimen_prevencion AS RegimenPrevencion,
               r.requisito_id AS RequisitoId, r.cargo AS Cargo, r.requisito AS Requisito,
               r.vigente_desde AS VigenteDesde, r.vigente_hasta AS VigenteHasta
        FROM reg_grupo_caja g
        LEFT JOIN reg_requisito_cargo r ON r.grupo_id = g.grupo_id
        WHERE g.grupo_id = COALESCE(
            (SELECT grupo_id FROM reg_historial_grupo ORDER BY fecha_corte DESC LIMIT 1),
            (SELECT grupo_id FROM reg_grupo_caja WHERE codigo = 'G1' LIMIT 1)
        )
        ORDER BY r.cargo ASC, r.requisito ASC, r.requisito_id ASC;
        """;

    private const string SqlRequisitoPorId = """
        SELECT requisito_id AS RequisitoId,
               grupo_id AS GrupoId,
               cargo AS Cargo,
               requisito AS Requisito,
               vigente_desde AS VigenteDesde,
               vigente_hasta AS VigenteHasta
        FROM reg_requisito_cargo
        WHERE requisito_id = @requisitoId
        LIMIT 1;
        """;

    private readonly ConsultaSql _consultas;

    /// <summary>Inicializa el repositorio de grupos de caja garantizando el registro de manejadores SQLite.</summary>
    public GrupoCajaRepositorio(ConsultaSql consultas)
    {
        ArgumentNullException.ThrowIfNull(consultas);
        ManejadoresDeTipo.Registrar();
        _consultas = consultas;
    }

    /// <inheritdoc />
    public async Task<Resultado<GrupoCaja?>> Obtener(Guid grupoId, CancellationToken ct = default)
    {
        var filas = await _consultas.Consultar<FilaGrupo>(SqlGrupoPorId, new { grupoId }, ct).ConfigureAwait(false);
        return Materializar(filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<GrupoCaja?>> ObtenerVigente(ITransaccionUnidadDeTrabajo transaccion, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = (await transaccion.Conexion.QueryAsync<FilaGrupo>(
            new CommandDefinition(SqlGrupoVigente, transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false)).ToArray();

        return Materializar(filas);
    }

    /// <inheritdoc />
    public async Task<Resultado<RequisitoCargo?>> ObtenerRequisitoPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaRequisito>(
            transaccion,
            SqlRequisitoPorId,
            new { requisitoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? Resultado<RequisitoCargo?>.Exito(null)
            : Resultado<RequisitoCargo?>.Exito(new RequisitoCargo(
                fila.RequisitoId,
                fila.GrupoId,
                fila.Cargo,
                fila.Requisito,
                fila.VigenteDesde,
                fila.VigenteHasta));
    }

    private static Resultado<GrupoCaja?> Materializar(IReadOnlyList<FilaGrupo> filas)
    {
        var fila = filas.Count == 0 ? null : filas[0];
        if (fila is null)
        {
            return Resultado<GrupoCaja?>.Exito(null);
        }

        var requisitos = filas
            .Where(f => f.RequisitoId.HasValue)
            .Select(f => new RequisitoCargo(f.RequisitoId!.Value, f.GrupoId, f.Cargo!, f.Requisito!, f.VigenteDesde!.Value, f.VigenteHasta))
            .ToArray();
        var grupo = GrupoCaja.Crear(
            fila.GrupoId,
            fila.Codigo,
            Dinero.DeCentavos(fila.ActivosDesde),
            fila.ActivosHasta is { } hasta ? Dinero.DeCentavos(hasta) : null,
            checked((int)fila.VocalesDirectivo),
            checked((int)fila.VocalesControl),
            fila.RegimenPrevencion,
            requisitos);
        return grupo.EsExito ? Resultado<GrupoCaja?>.Exito(grupo.Valor) : grupo.Error;
    }

    private sealed record FilaGrupo(
        Guid GrupoId,
        string Codigo,
        long ActivosDesde,
        long? ActivosHasta,
        long VocalesDirectivo,
        long VocalesControl,
        Guid RegimenPrevencion,
        Guid? RequisitoId,
        string? Cargo,
        string? Requisito,
        DateOnly? VigenteDesde,
        DateOnly? VigenteHasta);

    private sealed record FilaRequisito(
        Guid RequisitoId,
        Guid GrupoId,
        string Cargo,
        string Requisito,
        DateOnly VigenteDesde,
        DateOnly? VigenteHasta);
}
