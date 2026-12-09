using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Contabilidad;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Gobierno;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>Repositorio Dapper sobre <c>con_presupuesto</c> y <c>v_con_presupuesto_real</c> (<c>SCRUM-126</c>).</summary>
public sealed class PresupuestoRepositorio : IPresupuestoRepositorio
{
    /// <summary>Inicializa el repositorio registrando los manejadores SQLite.</summary>
    public PresupuestoRepositorio() => ManejadoresDeTipo.Registrar();

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<Guid, CuentaContablePresupuestoInfo>> ObtenerCuentasContablesPorIds(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyCollection<Guid> cuentaIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(cuentaIds);

        var ids = cuentaIds
            .Where(static id => id != Guid.Empty)
            .Distinct()
            .Select(static id => id.ToString("D"))
            .ToArray();
        if (ids.Length == 0)
        {
            return new Dictionary<Guid, CuentaContablePresupuestoInfo>();
        }

        const string sql = """
            SELECT cuenta_contable_id AS CuentaContableId,
                   codigo AS Codigo,
                   nombre AS Nombre,
                   movimiento AS Movimiento,
                   vigente_desde AS VigenteDesde,
                   vigente_hasta AS VigenteHasta
            FROM con_plan_cuenta
            WHERE cuenta_contable_id IN @ids;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaCuenta>(
            new CommandDefinition(sql, new { ids }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas.ToDictionary(
            static f => f.CuentaContableId,
            static f => new CuentaContablePresupuestoInfo(
                f.CuentaContableId,
                f.Codigo,
                f.Nombre,
                f.Movimiento != 0,
                f.VigenteDesde,
                f.VigenteHasta));
    }

    /// <inheritdoc />
    public async Task<ResolucionAprobacionPresupuesto?> ObtenerResolucionCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT r.resolucion_id AS ResolucionId,
                   o.tipo AS TipoOrgano,
                   s.quorum AS Quorum,
                   r.votos_favor AS VotosFavor,
                   r.votos_contra AS VotosContra
            FROM gob_resolucion_organo r
            JOIN gob_sesion s ON s.sesion_id = r.sesion_id
            JOIN gob_organo o ON o.organo_id = s.organo_id
            WHERE r.resolucion_id = @resolucionId
            LIMIT 1;
            """;

        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaResolucion>(
            new CommandDefinition(sql, new { resolucionId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return fila is null
            ? null
            : new ResolucionAprobacionPresupuesto(
                fila.ResolucionId,
                fila.TipoOrgano,
                fila.Quorum != 0,
                fila.VotosFavor,
                fila.VotosContra);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PartidaPresupuesto>> ListarPorEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT pr.presupuesto_id AS PresupuestoId,
                   pr.ejercicio_id AS EjercicioId,
                   pr.cuenta_contable_id AS CuentaContableId,
                   pc.codigo AS CodigoCuenta,
                   pc.nombre AS NombreCuenta,
                   pr.mes AS Mes,
                   pr.valor AS ValorCentavos,
                   pr.resolucion_id AS ResolucionId
            FROM con_presupuesto pr
            JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = pr.cuenta_contable_id
            WHERE pr.ejercicio_id = @ejercicioId
            ORDER BY pr.mes ASC, pc.codigo ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaPartida>(
            new CommandDefinition(sql, new { ejercicioId }, tx.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var resultado = new List<PartidaPresupuesto>();
        foreach (var fila in filas)
        {
            var rehidratada = PartidaPresupuesto.Rehidratar(
                fila.PresupuestoId,
                fila.EjercicioId,
                fila.CuentaContableId,
                fila.CodigoCuenta,
                fila.NombreCuenta,
                fila.Mes,
                Dinero.DeCentavos(fila.ValorCentavos),
                fila.ResolucionId);

            if (rehidratada.EsFallo)
            {
                throw new InvalidOperationException(rehidratada.Error.Mensaje);
            }

            resultado.Add(rehidratada.Valor);
        }

        return resultado;
    }

    /// <inheritdoc />
    public async Task GuardarPartida(
        ITransaccionUnidadDeTrabajo tx,
        PartidaPresupuesto partida,
        bool esNueva,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(partida);

        if (esNueva)
        {
            const string sqlInsert = """
                INSERT INTO con_presupuesto (
                    presupuesto_id,
                    ejercicio_id,
                    cuenta_contable_id,
                    mes,
                    valor,
                    resolucion_id
                ) VALUES (
                    @PresupuestoId,
                    @EjercicioId,
                    @CuentaContableId,
                    @Mes,
                    @ValorCentavos,
                    @ResolucionId
                );
                """;

            await tx.Conexion.ExecuteAsync(
                new CommandDefinition(
                    sqlInsert,
                    new
                    {
                        partida.PresupuestoId,
                        partida.EjercicioId,
                        partida.CuentaContableId,
                        partida.Mes,
                        ValorCentavos = partida.Valor.Centavos,
                        partida.ResolucionId,
                    },
                    tx.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
            return;
        }

        const string sqlUpdate = """
            UPDATE con_presupuesto
            SET valor = @ValorCentavos,
                resolucion_id = @ResolucionId
            WHERE presupuesto_id = @PresupuestoId;
            """;

        await tx.Conexion.ExecuteAsync(
            new CommandDefinition(
                sqlUpdate,
                new
                {
                    partida.PresupuestoId,
                    ValorCentavos = partida.Valor.Centavos,
                    partida.ResolucionId,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EjecucionPresupuestariaPersistida>> ConsultarEjecucionPorEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        int? mes = null,
        Guid? cuentaContableId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        const string sql = """
            SELECT ejercicio_id AS EjercicioId,
                   anio AS Anio,
                   mes AS Mes,
                   cuenta_contable_id AS CuentaContableId,
                   cuenta AS CodigoCuenta,
                   nombre_cuenta AS NombreCuenta,
                   presupuestado AS PresupuestadoCentavos,
                   ejecutado AS EjecutadoCentavos
            FROM v_con_presupuesto_real
            WHERE ejercicio_id = @ejercicioId
              AND (@mes IS NULL OR mes = @mes)
              AND (@cuentaContableId IS NULL OR cuenta_contable_id = @cuentaContableId)
            ORDER BY mes ASC, cuenta ASC;
            """;

        var filas = await tx.Conexion.QueryAsync<FilaEjecucion>(
            new CommandDefinition(
                sql,
                new { ejercicioId, mes, cuentaContableId },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return
        [
            .. filas.Select(static f => new EjecucionPresupuestariaPersistida(
                f.EjercicioId,
                f.Anio,
                f.Mes,
                f.CuentaContableId,
                f.CodigoCuenta,
                f.NombreCuenta,
                Dinero.DeCentavos(f.PresupuestadoCentavos),
                Dinero.DeCentavos(f.EjecutadoCentavos))),
        ];
    }

    private sealed class FilaCuenta
    {
        public Guid CuentaContableId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public int Movimiento { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public DateOnly? VigenteHasta { get; init; }
    }

    private sealed class FilaResolucion
    {
        public Guid ResolucionId { get; init; }
        public string TipoOrgano { get; init; } = string.Empty;
        public int Quorum { get; init; }
        public int VotosFavor { get; init; }
        public int VotosContra { get; init; }
    }

    private sealed class FilaPartida
    {
        public Guid PresupuestoId { get; init; }
        public Guid EjercicioId { get; init; }
        public Guid CuentaContableId { get; init; }
        public string CodigoCuenta { get; init; } = string.Empty;
        public string NombreCuenta { get; init; } = string.Empty;
        public int Mes { get; init; }
        public long ValorCentavos { get; init; }
        public Guid? ResolucionId { get; init; }
    }

    private sealed class FilaEjecucion
    {
        public Guid EjercicioId { get; init; }
        public int Anio { get; init; }
        public int Mes { get; init; }
        public Guid CuentaContableId { get; init; }
        public string CodigoCuenta { get; init; } = string.Empty;
        public string NombreCuenta { get; init; } = string.Empty;
        public long PresupuestadoCentavos { get; init; }
        public long EjecutadoCentavos { get; init; }
    }
}
