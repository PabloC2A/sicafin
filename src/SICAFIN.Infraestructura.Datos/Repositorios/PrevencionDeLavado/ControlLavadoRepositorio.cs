using System.Globalization;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper de consultas transaccionales de control de lavado en efectivo
/// (<c>SCRUM-84</c>, <c>SD-C2</c>, <c>ADR-035</c>).
/// </summary>
public sealed class ControlLavadoRepositorio : IControlLavadoRepositorio
{
    private const string SqlObtenerFechaOperativaVigente = """
        SELECT fecha_negocio
        FROM reg_fecha_operativa
        WHERE estado IN ('ABIERTA', 'EN_CIERRE')
        ORDER BY fecha_negocio DESC
        LIMIT 1;
        """;

    private const string SqlObtenerTipoTransaccion = """
        SELECT tipo_id AS TipoId,
               codigo AS Codigo,
               afecta_efectivo AS AfectaEfectivo
        FROM tes_tipo_transaccion
        WHERE tipo_id = @tipoId
        LIMIT 1;
        """;

    private const string SqlObtenerTipoTransaccionPorCodigo = """
        SELECT tipo_id AS TipoId,
               codigo AS Codigo,
               afecta_efectivo AS AfectaEfectivo
        FROM tes_tipo_transaccion
        WHERE codigo = @codigo
        LIMIT 1;
        """;

    private const string SqlResolverPersonaPorSocio = """
        SELECT persona_id
        FROM per_socio
        WHERE socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlExistePersona = """
        SELECT 1
        FROM per_persona
        WHERE persona_id = @personaId
        LIMIT 1;
        """;

    private const string SqlExisteContraparte = """
        SELECT 1
        FROM pla_contraparte
        WHERE contraparte_id = @contraparteId
        LIMIT 1;
        """;

    private const string SqlObtenerPersonaPorContraparte = """
        SELECT persona_id
        FROM pla_contraparte
        WHERE contraparte_id = @contraparteId
        LIMIT 1;
        """;

    private const string SqlObtenerTransaccionParaLicitud = """
        SELECT t.transaccion_id AS TransaccionId,
               t.socio_id AS SocioIdTexto,
               COALESCE(s.persona_id, p.persona_id) AS PersonaIdTexto,
               t.fecha_contable AS FechaContable,
               t.valor AS ValorCentavos,
               tt.afecta_efectivo AS AfectaEfectivo,
               t.estado AS Estado
        FROM tes_transaccion t
        JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
        LEFT JOIN per_socio s ON s.socio_id = t.socio_id
        LEFT JOIN per_proveedor p ON p.proveedor_id = t.proveedor_id
        WHERE t.transaccion_id = @transaccionId
        LIMIT 1;
        """;

    private const string SqlExisteArchivoDigital = """
        SELECT 1
        FROM cmp_archivo_digital
        WHERE archivo_id = @archivoId
        LIMIT 1;
        """;

    private const string SqlObtenerAcumuladosEfectivo = """
        SELECT
            COALESCE(SUM(CASE
                WHEN t.fecha_contable > date(@fechaOperativa, '-' || @diasAcumuladoUmbral || ' days')
                 AND t.fecha_contable <= @fechaOperativa
                THEN t.valor ELSE 0 END), 0) AS AcumuladoVentanaCentavos,
            COALESCE(SUM(CASE
                WHEN substr(t.fecha_contable, 1, 7) = @periodo
                 AND t.fecha_contable <= @fechaOperativa
                THEN t.valor ELSE 0 END), 0) AS AcumuladoMesCentavos
        FROM tes_transaccion t
        JOIN tes_tipo_transaccion tt ON tt.tipo_id = t.tipo_id
        LEFT JOIN per_socio s ON s.socio_id = t.socio_id
        LEFT JOIN per_proveedor p ON p.proveedor_id = t.proveedor_id
        WHERE t.estado = 'V'
          AND t.reversa_de_id IS NULL
          AND tt.afecta_efectivo = 1
          AND (s.persona_id = @personaId OR p.persona_id = @personaId);
        """;

    public ControlLavadoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task<DateOnly?> ObtenerFechaOperativaVigente(
        ITransaccionUnidadDeTrabajo tx,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<DateOnly?>(
            tx,
            SqlObtenerFechaOperativaVigente,
            parametros: null,
            ct);
    }

    /// <inheritdoc />
    public async Task<TipoTransaccionEfectivoInfo?> ObtenerTipoTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid tipoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoTransaccion>(
            tx,
            SqlObtenerTipoTransaccion,
            new { tipoId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new TipoTransaccionEfectivoInfo(fila.TipoId, fila.Codigo, fila.AfectaEfectivo != 0);
    }

    /// <inheritdoc />
    public async Task<TipoTransaccionEfectivoInfo?> ObtenerTipoTransaccionPorCodigo(
        ITransaccionUnidadDeTrabajo tx,
        string codigo,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTipoTransaccion>(
            tx,
            SqlObtenerTipoTransaccionPorCodigo,
            new { codigo },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new TipoTransaccionEfectivoInfo(fila.TipoId, fila.Codigo, fila.AfectaEfectivo != 0);
    }

    /// <inheritdoc />
    public Task<Guid?> ResolverPersonaPorSocio(
        ITransaccionUnidadDeTrabajo tx,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlResolverPersonaPorSocio,
            new { socioId },
            ct);
    }

    /// <inheritdoc />
    public async Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            tx,
            SqlExistePersona,
            new { personaId },
            ct).ConfigureAwait(false);
        return existe.HasValue;
    }

    /// <inheritdoc />
    public async Task<bool> ExisteContraparte(
        ITransaccionUnidadDeTrabajo tx,
        Guid contraparteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            tx,
            SqlExisteContraparte,
            new { contraparteId },
            ct).ConfigureAwait(false);
        return existe.HasValue;
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerPersonaPorContraparte(
        ITransaccionUnidadDeTrabajo tx,
        Guid contraparteId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            tx,
            SqlObtenerPersonaPorContraparte,
            new { contraparteId },
            ct);
    }

    /// <inheritdoc />
    public async Task<TransaccionParaLicitudInfo?> ObtenerTransaccionParaLicitud(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaTransaccionLicitud>(
            tx,
            SqlObtenerTransaccionParaLicitud,
            new { transaccionId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        Guid? socioId = string.IsNullOrWhiteSpace(fila.SocioIdTexto)
            ? null
            : Guid.ParseExact(fila.SocioIdTexto, "D");
        Guid? personaId = string.IsNullOrWhiteSpace(fila.PersonaIdTexto)
            ? null
            : Guid.ParseExact(fila.PersonaIdTexto, "D");

        return new TransaccionParaLicitudInfo(
            fila.TransaccionId,
            socioId,
            personaId,
            fila.FechaContable,
            Dinero.DeCentavos(fila.ValorCentavos),
            fila.AfectaEfectivo != 0,
            fila.Estado);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo tx,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            tx,
            SqlExisteArchivoDigital,
            new { archivoId },
            ct).ConfigureAwait(false);
        return existe.HasValue;
    }

    /// <inheritdoc />
    public async Task<AcumuladoEfectivoPersona> ObtenerAcumuladosEfectivo(
        ITransaccionUnidadDeTrabajo tx,
        Guid personaId,
        DateOnly fechaOperativa,
        int diasAcumuladoUmbral,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(diasAcumuladoUmbral);

        var periodo = FormularioLicitud.ObtenerPeriodo(fechaOperativa);
        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaAcumuladoEfectivo>(
            tx,
            SqlObtenerAcumuladosEfectivo,
            new { personaId, fechaOperativa, diasAcumuladoUmbral, periodo },
            ct).ConfigureAwait(false);

        return fila is null
            ? new AcumuladoEfectivoPersona(Dinero.Cero, Dinero.Cero)
            : new AcumuladoEfectivoPersona(
                Dinero.DeCentavos(fila.AcumuladoVentanaCentavos),
                Dinero.DeCentavos(fila.AcumuladoMesCentavos));
    }

    private sealed class FilaTipoTransaccion
    {
        public Guid TipoId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public long AfectaEfectivo { get; init; }
    }

    private sealed class FilaTransaccionLicitud
    {
        public Guid TransaccionId { get; init; }
        public string? SocioIdTexto { get; init; }
        public string? PersonaIdTexto { get; init; }
        public DateOnly FechaContable { get; init; }
        public long ValorCentavos { get; init; }
        public long AfectaEfectivo { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaAcumuladoEfectivo
    {
        public long AcumuladoVentanaCentavos { get; init; }
        public long AcumuladoMesCentavos { get; init; }
    }
}
