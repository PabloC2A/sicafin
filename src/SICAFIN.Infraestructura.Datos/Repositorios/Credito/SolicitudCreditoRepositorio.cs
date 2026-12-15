using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Credito;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;
using SICAFIN.Dominio.Socios;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Credito;

/// <summary>
/// Repositorio SQL directo con Dapper para solicitudes de crédito y requisitos documentales
/// (<c>cre_solicitud_credito</c>, <c>cre_producto_credito</c>, <c>cre_requisito_documental</c>;
/// ).
/// </summary>
public sealed class SolicitudCreditoRepositorio : ISolicitudCreditoRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT solicitud_id AS SolicitudId,
               socio_id AS SocioId,
               producto_id AS ProductoId,
               version_manual_id AS VersionManualId,
               version_politica_id AS VersionPoliticaId,
               monto AS Monto,
               plazo_meses AS PlazoMeses,
               destino AS Destino,
               capacidad_pago AS CapacidadPago,
               pct_sobre_activos AS PctSobreActivos,
               socio_es_dignatario AS SocioEsDignatarioEntero,
               resolucion_id AS ResolucionId,
               autorizacion_id AS AutorizacionExternaId,
               estado AS Estado
        FROM cre_solicitud_credito
        WHERE solicitud_id = @solicitudId
        LIMIT 1;
        """;

    private const string SqlObtenerGarantesRequeridos = """
        SELECT garantes_requeridos
        FROM cre_producto_credito
        WHERE producto_id = @productoId
        LIMIT 1;
        """;

    private const string SqlListarRequisitosProducto = """
        SELECT requisito_documental_id AS RequisitoDocumentalId,
               producto_id AS ProductoId,
               documento AS Documento,
               obligatorio AS ObligatorioEntero,
               aplica_garante AS AplicaGaranteEntero
        FROM cre_requisito_documental
        WHERE producto_id = @productoId
        ORDER BY obligatorio DESC, aplica_garante ASC, documento ASC, requisito_documental_id ASC;
        """;

    private const string SqlObtenerRequisitoPorId = """
        SELECT requisito_documental_id AS RequisitoDocumentalId,
               producto_id AS ProductoId,
               documento AS Documento,
               obligatorio AS ObligatorioEntero,
               aplica_garante AS AplicaGaranteEntero
        FROM cre_requisito_documental
        WHERE requisito_documental_id = @requisitoDocumentalId
        LIMIT 1;
        """;

    private const string SqlInsertarSolicitud = """
        INSERT INTO cre_solicitud_credito (
            solicitud_id, socio_id, producto_id, version_manual_id, version_politica_id, monto, plazo_meses,
            destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario, resolucion_id, estado
        ) VALUES (
            @solicitudId, @socioId, @productoId, @versionManualId, @versionPoliticaId, @monto, @plazoMeses,
            @destino, @capacidadPago, @pctSobreActivos, @socioEsDignatario, @resolucionId, @estado
        );
        """;

    private const string SqlActualizarEstado = """
        UPDATE cre_solicitud_credito
        SET estado = @estado
        WHERE solicitud_id = @solicitudId;
        """;

    private const string SqlActualizarResolucionYEstado = """
        UPDATE cre_solicitud_credito
        SET resolucion_id = @resolucionId,
            estado = @estado
        WHERE solicitud_id = @solicitudId;
        """;

    private const string SqlActualizarAutorizacionExternaYEstado = """
        UPDATE cre_solicitud_credito
        SET autorizacion_id = @autorizacionId,
            estado = @estado
        WHERE solicitud_id = @solicitudId;
        """;

    private const string SqlObtenerDatosSocio = """
        SELECT s.socio_id AS SocioId,
               s.estado AS EstadoSocio,
               s.fecha_ingreso AS FechaIngreso,
               p.fecha_nacimiento AS FechaNacimiento,
               p.genero AS Genero,
               p.ingreso_mensual AS IngresoMensual,
               CASE WHEN EXISTS (
                   SELECT 1
                   FROM gob_dignatario d
                   WHERE d.socio_id = s.socio_id
                     AND d.posesion <= @fechaOperativa
                     AND (d.cese IS NULL OR d.cese > @fechaOperativa)
               ) THEN 1 ELSE 0 END AS EsDignatarioEntero
        FROM per_socio s
        JOIN per_persona p ON p.persona_id = s.persona_id
        WHERE s.socio_id = @socioId
        LIMIT 1;
        """;

    private const string SqlResumenCarteraVigente = """
        SELECT COALESCE(SUM(
                   CASE
                       WHEN estado = 'CONCEDIDO' AND saldo_capital = 0 THEN monto
                       ELSE saldo_capital
                   END
               ), 0) AS SaldoCapitalCentavos,
               COUNT(*) AS CantidadCreditosVigentes
        FROM cre_credito
        WHERE socio_id = @socioId
          AND estado IN ('CONCEDIDO', 'VIGENTE');
        """;

    private const string SqlObtenerVersionManualCreditoVigente = """
        SELECT vm.version_manual_id
        FROM pla_version_manual vm
        JOIN pla_manual_interno m ON m.manual_id = vm.manual_id
        WHERE m.tipo = 'CREDITO'
          AND vm.vigente_desde <= @fechaOperativa
        ORDER BY vm.vigente_desde DESC, vm.version DESC
        LIMIT 1;
        """;

    private const string SqlObtenerVersionPoliticaCreditoVigente = """
        SELECT vp.version_politica_id
        FROM doc_version_politica vp
        JOIN doc_politica_institucional p ON p.politica_id = vp.politica_id
        WHERE p.ambito = 'CREDITO'
          AND p.estado = 'ACTIVA'
          AND vp.vigente_desde <= @fechaOperativa
          AND (vp.vigente_hasta IS NULL OR vp.vigente_hasta >= @fechaOperativa)
        ORDER BY vp.vigente_desde DESC, vp.numero_version DESC
        LIMIT 1;
        """;

    private const string SqlActivosSaldoContable = """
        SELECT COALESCE(
            (SELECT sc.saldo_final
             FROM con_saldo_contable sc
             JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = sc.cuenta_contable_id
             WHERE sc.periodo_contable_id = ult.periodo_contable_id
               AND pc.codigo = '1'
             LIMIT 1),
            (SELECT SUM(sc.saldo_final)
             FROM con_saldo_contable sc
             JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = sc.cuenta_contable_id
             WHERE sc.periodo_contable_id = ult.periodo_contable_id
               AND pc.movimiento = 1
               AND substr(pc.codigo, 1, 1) = '1')
        ) AS ActivosCentavos
        FROM (
            SELECT p.periodo_contable_id
            FROM con_periodo_contable p
            JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
            WHERE EXISTS (
                SELECT 1
                FROM con_saldo_contable sc
                JOIN con_plan_cuenta pc ON pc.cuenta_contable_id = sc.cuenta_contable_id
                WHERE sc.periodo_contable_id = p.periodo_contable_id
                  AND substr(pc.codigo, 1, 1) = '1'
            )
            ORDER BY e.anio DESC, p.mes DESC
            LIMIT 1
        ) ult;
        """;

    private const string SqlActivosVistaSaldoCorte = """
        SELECT SUM(s.saldo) AS ActivosCentavos
        FROM v_con_saldo_cuenta_corte s
        WHERE s.grupo = '1'
          AND s.periodo_contable_id = (
              SELECT p.periodo_contable_id
              FROM con_periodo_contable p
              JOIN con_ejercicio e ON e.ejercicio_id = p.ejercicio_id
              ORDER BY e.anio DESC, p.mes DESC
              LIMIT 1
          );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public SolicitudCreditoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<SolicitudCredito?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSolicitud>(
            transaccion,
            SqlObtenerPorId,
            new { solicitudId },
            ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var estado = SolicitudCredito.ParsearEstado(fila.Estado);
        if (estado.EsFallo)
        {
            throw new InvalidOperationException($"Estado no reconocido en cre_solicitud_credito: {fila.Estado}");
        }

        return SolicitudCredito.Reconstruir(
            fila.SolicitudId,
            fila.SocioId,
            fila.ProductoId,
            fila.VersionManualId,
            fila.Monto,
            checked((int)fila.PlazoMeses),
            fila.Destino,
            fila.CapacidadPago,
            fila.PctSobreActivos,
            fila.SocioEsDignatarioEntero == 1L,
            fila.ResolucionId,
            estado.Valor,
            expediente: null,
            versionPoliticaId: fila.VersionPoliticaId,
            autorizacionExternaId: fila.AutorizacionExternaId);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SolicitudCredito solicitud,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(solicitud);
        ManejadoresDeTipo.Registrar();

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSolicitud,
                new
                {
                    solicitudId = solicitud.SolicitudId,
                    socioId = solicitud.SocioId,
                    productoId = solicitud.ProductoId,
                    versionManualId = solicitud.VersionManualId,
                    versionPoliticaId = solicitud.VersionPoliticaId,
                    monto = solicitud.Monto.Centavos,
                    plazoMeses = solicitud.PlazoMeses,
                    destino = solicitud.Destino,
                    capacidadPago = solicitud.CapacidadPago.Centavos,
                    pctSobreActivos = solicitud.PctSobreActivos.Millonesimas,
                    socioEsDignatario = solicitud.SocioEsDignatario ? 1 : 0,
                    resolucionId = solicitud.ResolucionId,
                    estado = solicitud.EstadoComoTexto(),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<DatosSocioParaSolicitud?> ObtenerDatosSocioParaSolicitud(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaDatosSocio>(
            transaccion,
            SqlObtenerDatosSocio,
            new { socioId, fechaOperativa },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : new DatosSocioParaSolicitud(
                fila.SocioId,
                fila.EstadoSocio,
                fila.FechaIngreso,
                fila.FechaNacimiento,
                fila.Genero,
                fila.IngresoMensual,
                fila.EsDignatarioEntero == 1L);
    }

    /// <inheritdoc />
    public async Task<ResumenCarteraSocio> ObtenerResumenCarteraVigenteSocio(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid socioId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaResumenCartera>(
            transaccion,
            SqlResumenCarteraVigente,
            new { socioId },
            ct).ConfigureAwait(false);

        return fila is null
            ? new ResumenCarteraSocio(Dinero.Cero, 0)
            : new ResumenCarteraSocio(
                Dinero.DeCentavos(fila.SaldoCapitalCentavos),
                checked((int)fila.CantidadCreditosVigentes));
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerVersionManualCreditoVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlObtenerVersionManualCreditoVigente,
            new { fechaOperativa },
            ct);
    }

    /// <inheritdoc />
    public Task<Guid?> ObtenerVersionPoliticaCreditoVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fechaOperativa,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        return ConsultaSql.ConsultarUnoEnTransaccion<Guid?>(
            transaccion,
            SqlObtenerVersionPoliticaCreditoVigente,
            new { fechaOperativa },
            ct);
    }

    /// <inheritdoc />
    public async Task<Dinero?> ObtenerActivosUltimoBalance(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var saldoContable = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            transaccion,
            SqlActivosSaldoContable,
            null,
            ct).ConfigureAwait(false);

        if (saldoContable.HasValue)
        {
            return Dinero.DeCentavos(saldoContable.Value);
        }

        var saldoCorte = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            transaccion,
            SqlActivosVistaSaldoCorte,
            null,
            ct).ConfigureAwait(false);

        return saldoCorte.HasValue ? Dinero.DeCentavos(saldoCorte.Value) : null;
    }

    /// <inheritdoc />
    public async Task<int?> ObtenerGarantesRequeridosProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var garantes = await ConsultaSql.ConsultarUnoEnTransaccion<long?>(
            transaccion,
            SqlObtenerGarantesRequeridos,
            new { productoId },
            ct).ConfigureAwait(false);

        return garantes.HasValue ? checked((int)garantes.Value) : null;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RequisitoDocumental>> ListarRequisitosDocumentalesProducto(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid productoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaRequisito>(
            transaccion,
            SqlListarRequisitosProducto,
            new { productoId },
            ct).ConfigureAwait(false);

        return filas
            .Select(f => RequisitoDocumental.Reconstruir(
                f.RequisitoDocumentalId,
                f.ProductoId,
                f.Documento,
                f.ObligatorioEntero == 1L,
                f.AplicaGaranteEntero == 1L))
            .ToArray();
    }

    /// <inheritdoc />
    public async Task<RequisitoDocumental?> ObtenerRequisitoDocumentalPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid requisitoDocumentalId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaRequisito>(
            transaccion,
            SqlObtenerRequisitoPorId,
            new { requisitoDocumentalId },
            ct).ConfigureAwait(false);

        return fila is null
            ? null
            : RequisitoDocumental.Reconstruir(
                fila.RequisitoDocumentalId,
                fila.ProductoId,
                fila.Documento,
                fila.ObligatorioEntero == 1L,
                fila.AplicaGaranteEntero == 1L);
    }

    /// <inheritdoc />
    public Task ActualizarEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        EstadoSolicitudCredito nuevoEstado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var estadoTexto = nuevoEstado switch
        {
            EstadoSolicitudCredito.Ingresada => "INGRESADA",
            EstadoSolicitudCredito.EnAnalisis => "EN_ANALISIS",
            EstadoSolicitudCredito.Aprobada => "APROBADA",
            EstadoSolicitudCredito.Negada => "NEGADA",
            EstadoSolicitudCredito.Desistida => "DESISTIDA",
            _ => throw new InvalidOperationException("Estado de solicitud de crédito no soportado."),
        };

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarEstado,
                new { solicitudId, estado = estadoTexto },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarResolucionYEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        Guid resolucionId,
        EstadoSolicitudCredito nuevoEstado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var estadoTexto = FormatearEstado(nuevoEstado);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarResolucionYEstado,
                new { solicitudId, resolucionId, estado = estadoTexto },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarAutorizacionExternaYEstado(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid solicitudId,
        Guid autorizacionId,
        EstadoSolicitudCredito nuevoEstado,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ManejadoresDeTipo.Registrar();

        var estadoTexto = FormatearEstado(nuevoEstado);
        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarAutorizacionExternaYEstado,
                new { solicitudId, autorizacionId = autorizacionId.ToString("D"), estado = estadoTexto },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static string FormatearEstado(EstadoSolicitudCredito estado) => estado switch
    {
        EstadoSolicitudCredito.Ingresada => "INGRESADA",
        EstadoSolicitudCredito.EnAnalisis => "EN_ANALISIS",
        EstadoSolicitudCredito.Aprobada => "APROBADA",
        EstadoSolicitudCredito.Negada => "NEGADA",
        EstadoSolicitudCredito.Desistida => "DESISTIDA",
        _ => throw new InvalidOperationException("Estado de solicitud de crédito no soportado."),
    };

    private sealed class FilaSolicitud
    {
        public Guid SolicitudId { get; init; }
        public Guid SocioId { get; init; }
        public Guid ProductoId { get; init; }
        public Guid? VersionManualId { get; init; }
        public Guid? VersionPoliticaId { get; init; }
        public Dinero Monto { get; init; }
        public long PlazoMeses { get; init; }
        public string Destino { get; init; } = string.Empty;
        public Dinero CapacidadPago { get; init; }
        public Tasa PctSobreActivos { get; init; }
        public long SocioEsDignatarioEntero { get; init; }
        public Guid? ResolucionId { get; init; }
        public Guid? AutorizacionExternaId { get; init; }
        public string Estado { get; init; } = string.Empty;
    }

    private sealed class FilaRequisito
    {
        public Guid RequisitoDocumentalId { get; init; }
        public Guid ProductoId { get; init; }
        public string Documento { get; init; } = string.Empty;
        public long ObligatorioEntero { get; init; }
        public long AplicaGaranteEntero { get; init; }
    }

    private sealed class FilaDatosSocio
    {
        public Guid SocioId { get; init; }
        public string EstadoSocio { get; init; } = string.Empty;
        public DateOnly FechaIngreso { get; init; }
        public DateOnly FechaNacimiento { get; init; }
        public string Genero { get; init; } = string.Empty;
        public Dinero IngresoMensual { get; init; }
        public long EsDignatarioEntero { get; init; }
    }

    private sealed class FilaResumenCartera
    {
        public long SaldoCapitalCentavos { get; init; }
        public long CantidadCreditosVigentes { get; init; }
    }
}
