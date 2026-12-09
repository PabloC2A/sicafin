using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.AuditoriaInterna;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RiesgoCrediticio;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.AuditoriaInterna;

/// <summary>
/// Repositorio SQL directo con Dapper para revisión independiente de cartera
/// (<c>cre_revision_cartera</c> y <c>cre_revision_expediente</c>; <c>SCRUM-121 / CU-D14.3</c>, <c>ADR-035</c>).
/// </summary>
public sealed class RevisionCarteraRepositorio : IRevisionCarteraRepositorio
{
    private const string SqlExistenCreditosPeriodo = """
        SELECT EXISTS (
            SELECT 1
            FROM cre_credito
            WHERE fecha_concesion BETWEEN @fechaDesde AND @fechaHasta
        );
        """;

    private const string SqlListarCandidatosMuestraPeriodo = """
        SELECT c.credito_id AS CreditoId,
               e.expediente_credito_id AS ExpedienteCreditoId,
               c.numero_operacion AS NumeroOperacion,
               c.socio_id AS SocioId,
               c.fecha_concesion AS FechaConcesion,
               c.saldo_capital AS SaldoCapital,
               c.dias_mora AS DiasMora,
               c.estado_cartera AS EstadoCartera,
               e.estado AS EstadoExpediente,
               CASE
                   WHEN (c.causal_vinculacion IS NOT NULL AND length(trim(c.causal_vinculacion)) > 0)
                     OR s.socio_es_dignatario = 1
                   THEN 1
                   ELSE 0
               END AS EsVinculado,
               (SELECT COUNT(*)
                FROM cre_excepcion_credito ex
                WHERE ex.solicitud_id = c.solicitud_id) AS CantidadExcepciones,
               EXISTS (
                   SELECT 1
                   FROM cre_aprobacion_credito ap
                   WHERE ap.solicitud_id = c.solicitud_id
                     AND ap.conflicto_interes = 1
               ) AS TieneConflictoInteresAprobacion
        FROM cre_credito c
        JOIN cre_solicitud_credito s ON s.solicitud_id = c.solicitud_id
        JOIN cre_expediente_credito e ON e.solicitud_id = c.solicitud_id
        WHERE c.fecha_concesion BETWEEN @fechaDesde AND @fechaHasta
        ORDER BY c.fecha_concesion DESC, e.expediente_credito_id ASC;
        """;

    private const string SqlObtenerCandidatosPorExpedientes = """
        SELECT c.credito_id AS CreditoId,
               e.expediente_credito_id AS ExpedienteCreditoId,
               c.numero_operacion AS NumeroOperacion,
               c.socio_id AS SocioId,
               c.fecha_concesion AS FechaConcesion,
               c.saldo_capital AS SaldoCapital,
               c.dias_mora AS DiasMora,
               c.estado_cartera AS EstadoCartera,
               e.estado AS EstadoExpediente,
               CASE
                   WHEN (c.causal_vinculacion IS NOT NULL AND length(trim(c.causal_vinculacion)) > 0)
                     OR s.socio_es_dignatario = 1
                   THEN 1
                   ELSE 0
               END AS EsVinculado,
               (SELECT COUNT(*)
                FROM cre_excepcion_credito ex
                WHERE ex.solicitud_id = c.solicitud_id) AS CantidadExcepciones,
               EXISTS (
                   SELECT 1
                   FROM cre_aprobacion_credito ap
                   WHERE ap.solicitud_id = c.solicitud_id
                     AND ap.conflicto_interes = 1
               ) AS TieneConflictoInteresAprobacion
        FROM cre_expediente_credito e
        JOIN cre_solicitud_credito s ON s.solicitud_id = e.solicitud_id
        JOIN cre_credito c ON c.solicitud_id = s.solicitud_id
        WHERE e.expediente_credito_id IN @ids
        ORDER BY e.expediente_credito_id ASC;
        """;

    private const string SqlListarCortesPorFecha = """
        SELECT cc.saldo_total AS SaldoTotal,
               CAST((cc.no_devenga + cc.vencido) AS INTEGER) AS CarteraImproductiva,
               cc.provision_requerida AS ProvisionRequerida,
               cc.provision_constituida AS ProvisionConstituida
        FROM cre_corte_credito cc
        WHERE cc.forma_cancelacion IS NULL
          AND cc.fecha_corte = (
              SELECT MAX(cc2.fecha_corte)
              FROM cre_corte_credito cc2
              WHERE cc2.fecha_corte <= @fechaCorte
          );
        """;

    private const string SqlListarCarteraActivaSinCorte = """
        SELECT c.saldo_capital AS SaldoTotal,
               CAST(CASE
                   WHEN c.estado_cartera IN ('NO_DEVENGA', 'VENCIDA', 'CASTIGADA')
                   THEN CASE WHEN c.capital_vencido > 0 THEN c.capital_vencido ELSE c.saldo_capital END
                   ELSE c.capital_vencido
               END AS INTEGER) AS CarteraImproductiva,
               0 AS ProvisionRequerida,
               0 AS ProvisionConstituida
        FROM cre_credito c
        WHERE c.fecha_concesion <= @fechaCorte
          AND c.estado IN ('CONCEDIDO', 'VIGENTE', 'CASTIGADO');
        """;

    private const string SqlInsertarRevisionCartera = """
        INSERT INTO cre_revision_cartera (
            revision_cartera_id, periodicidad, fecha_corte,
            morosidad_ampliada, cobertura_provisiones, conclusiones, revisado_por
        ) VALUES (
            @revisionCarteraId, @periodicidad, @fechaCorte,
            @morosidadAmpliada, @coberturaProvisiones, @conclusiones, @revisadoPor
        );
        """;

    private const string SqlInsertarRevisionExpediente = """
        INSERT INTO cre_revision_expediente (
            revision_cartera_id, expediente_credito_id, resultado, observaciones
        ) VALUES (
            @revisionCarteraId, @expedienteCreditoId, @resultado, @observaciones
        );
        """;

    private const string SqlObtenerRevisionCartera = """
        SELECT revision_cartera_id AS RevisionCarteraId,
               periodicidad AS Periodicidad,
               fecha_corte AS FechaCorte,
               morosidad_ampliada AS MorosidadAmpliada,
               cobertura_provisiones AS CoberturaProvisiones,
               conclusiones AS Conclusiones,
               revisado_por AS RevisadoPor
        FROM cre_revision_cartera
        WHERE revision_cartera_id = @revisionCarteraId
        LIMIT 1;
        """;

    private const string SqlListarExpedientesRevision = """
        SELECT revision_cartera_id AS RevisionCarteraId,
               expediente_credito_id AS ExpedienteCreditoId,
               resultado AS Resultado,
               observaciones AS Observaciones
        FROM cre_revision_expediente
        WHERE revision_cartera_id = @revisionCarteraId
        ORDER BY expediente_credito_id ASC;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public RevisionCarteraRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<bool> ExistenCreditosConcedidosEnPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaDesde,
        DateOnly fechaHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExistenCreditosPeriodo,
            new { fechaDesde, fechaHasta },
            ct).ConfigureAwait(false);

        return existe == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CandidatoMuestraCartera>> ListarCandidatosMuestraPeriodo(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaDesde,
        DateOnly fechaHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await transaccion.Conexion.QueryAsync<FilaCandidatoMuestra>(
            new CommandDefinition(
                SqlListarCandidatosMuestraPeriodo,
                new { fechaDesde, fechaHasta },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return MapearCandidatos(filas);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CandidatoMuestraCartera>> ObtenerCandidatosPorExpedientes(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<Guid> expedienteIds,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(expedienteIds);

        if (expedienteIds.Count == 0)
        {
            return [];
        }

        var ids = expedienteIds.Select(id => id.ToString("D")).Distinct(StringComparer.Ordinal).ToArray();
        var filas = await transaccion.Conexion.QueryAsync<FilaCandidatoMuestra>(
            new CommandDefinition(
                SqlObtenerCandidatosPorExpedientes,
                new { ids },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return MapearCandidatos(filas);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CorteIndicadorCartera>> ListarCortesParaIndicadores(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaCorte,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var cortes = (await transaccion.Conexion.QueryAsync<FilaCorteIndicador>(
            new CommandDefinition(
                SqlListarCortesPorFecha,
                new { fechaCorte },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false)).ToArray();

        if (cortes.Length > 0)
        {
            return cortes
                .Select(c => new CorteIndicadorCartera(c.SaldoTotal, c.CarteraImproductiva, c.ProvisionRequerida, c.ProvisionConstituida))
                .ToArray();
        }

        var activos = await transaccion.Conexion.QueryAsync<FilaCorteIndicador>(
            new CommandDefinition(
                SqlListarCarteraActivaSinCorte,
                new { fechaCorte },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        return activos
            .Select(c => new CorteIndicadorCartera(c.SaldoTotal, c.CarteraImproductiva, c.ProvisionRequerida, c.ProvisionConstituida))
            .ToArray();
    }

    /// <inheritdoc />
    public Task InsertarRevisionCartera(
        ITransaccionUnidadDeTrabajo transaccion,
        RevisionCartera revision,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(revision);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarRevisionCartera,
                new
                {
                    revisionCarteraId = revision.RevisionCarteraId,
                    periodicidad = revision.Periodicidad,
                    fechaCorte = revision.FechaCorte,
                    morosidadAmpliada = revision.MorosidadAmpliada,
                    coberturaProvisiones = revision.CoberturaProvisiones,
                    conclusiones = revision.Conclusiones,
                    revisadoPor = revision.RevisadoPor,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task InsertarRevisionExpediente(
        ITransaccionUnidadDeTrabajo transaccion,
        RevisionExpediente expediente,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(expediente);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarRevisionExpediente,
                new
                {
                    revisionCarteraId = expediente.RevisionCarteraId,
                    expedienteCreditoId = expediente.ExpedienteCreditoId,
                    resultado = expediente.Resultado,
                    observaciones = expediente.Observaciones,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<RevisionCartera?> ObtenerRevisionCarteraPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid revisionCarteraId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var cabecera = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaRevisionCartera>(
            new CommandDefinition(
                SqlObtenerRevisionCartera,
                new { revisionCarteraId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        if (cabecera is null)
        {
            return null;
        }

        var filasExpedientes = await transaccion.Conexion.QueryAsync<FilaRevisionExpediente>(
            new CommandDefinition(
                SqlListarExpedientesRevision,
                new { revisionCarteraId },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

        var expedientes = filasExpedientes
            .Select(f => RevisionExpediente.Reconstruir(
                f.RevisionCarteraId,
                f.ExpedienteCreditoId,
                f.Resultado,
                f.Observaciones))
            .ToArray();

        return RevisionCartera.Reconstruir(
            cabecera.RevisionCarteraId,
            cabecera.Periodicidad,
            cabecera.FechaCorte,
            cabecera.MorosidadAmpliada,
            cabecera.CoberturaProvisiones,
            cabecera.Conclusiones,
            cabecera.RevisadoPor,
            expedientes);
    }

    private static CandidatoMuestraCartera[] MapearCandidatos(IEnumerable<FilaCandidatoMuestra> filas) =>
        filas
            .Select(f => new CandidatoMuestraCartera(
                f.CreditoId,
                f.ExpedienteCreditoId,
                f.NumeroOperacion,
                f.SocioId,
                f.FechaConcesion,
                f.SaldoCapital,
                f.DiasMora,
                f.EstadoCartera,
                f.EstadoExpediente,
                f.EsVinculado != 0,
                (int)f.CantidadExcepciones,
                f.TieneConflictoInteresAprobacion != 0))
            .ToArray();

    private sealed class FilaCandidatoMuestra
    {
        public Guid CreditoId { get; init; }
        public Guid ExpedienteCreditoId { get; init; }
        public string NumeroOperacion { get; init; } = string.Empty;
        public Guid SocioId { get; init; }
        public DateOnly FechaConcesion { get; init; }
        public long SaldoCapital { get; init; }
        public long DiasMora { get; init; }
        public string EstadoCartera { get; init; } = string.Empty;
        public string EstadoExpediente { get; init; } = string.Empty;
        public long EsVinculado { get; init; }
        public long CantidadExcepciones { get; init; }
        public long TieneConflictoInteresAprobacion { get; init; }
    }

    private sealed class FilaRevisionCartera
    {
        public Guid RevisionCarteraId { get; init; }
        public string Periodicidad { get; init; } = string.Empty;
        public DateOnly FechaCorte { get; init; }
        public long MorosidadAmpliada { get; init; }
        public long CoberturaProvisiones { get; init; }
        public string Conclusiones { get; init; } = string.Empty;
        public Guid RevisadoPor { get; init; }
    }

    private sealed class FilaRevisionExpediente
    {
        public Guid RevisionCarteraId { get; init; }
        public Guid ExpedienteCreditoId { get; init; }
        public string Resultado { get; init; } = string.Empty;
        public string? Observaciones { get; init; }
    }

    private sealed class FilaCorteIndicador
    {
        public long SaldoTotal { get; init; }
        public long CarteraImproductiva { get; init; }
        public long ProvisionRequerida { get; init; }
        public long ProvisionConstituida { get; init; }
    }
}
