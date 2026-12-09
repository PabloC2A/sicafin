using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Gobierno;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Gobierno;

/// <summary>
/// Repositorio SQL directo con Dapper para oficiales de cumplimiento (<c>pla_oficial_cumplimiento</c>;
/// <c>SCRUM-106 / CU-D4.1</c> Flujo 3a, <c>ADR-035</c>).
/// </summary>
public sealed class OficialCumplimientoRepositorio : IOficialCumplimientoRepositorio
{
    private const string ColumnasOficial = """
        SELECT oc.oficial_id AS OficialId,
               oc.contraparte_id AS ContraparteId,
               oc.modalidad AS Modalidad,
               oc.calidad AS Calidad,
               oc.resolucion_designacion_id AS ResolucionDesignacionId,
               oc.numero_calificacion_seps AS NumeroCalificacionSeps,
               oc.fecha_calificacion AS FechaCalificacionTexto,
               oc.vigencia_hasta AS VigenciaHastaTexto,
               oc.codigo_uafe AS CodigoUafe,
               oc.horas_capacitacion_pla AS HorasCapacitacionPla,
               oc.fecha_verificacion_impedimentos AS FechaVerificacionImpedimentosTexto,
               oc.fecha_separacion AS FechaSeparacionTexto,
               oc.archivo_informe_fin_id AS ArchivoInformeFinIdTexto,
               oc.fecha_aviso_salida_seps AS FechaAvisoSalidaSepsTexto,
               oc.archivo_aviso_salida_seps_id AS ArchivoAvisoSalidaSepsIdTexto,
               oc.fecha_aviso_salida_uafe AS FechaAvisoSalidaUafeTexto,
               oc.archivo_aviso_salida_uafe_id AS ArchivoAvisoSalidaUafeIdTexto
        FROM pla_oficial_cumplimiento oc
        """;

    private const string SqlObtenerVigente = $"""
        {ColumnasOficial}
        WHERE oc.fecha_separacion IS NULL
        ORDER BY oc.fecha_calificacion DESC, oc.oficial_id DESC
        LIMIT 1;
        """;

    private const string SqlObtenerPorId = $"""
        {ColumnasOficial}
        WHERE oc.oficial_id = @oficialId
        LIMIT 1;
        """;

    private const string SqlObtenerVigentePorPersona = $"""
        {ColumnasOficial}
        JOIN pla_contraparte c ON c.contraparte_id = oc.contraparte_id
        WHERE c.persona_id = @personaId
          AND oc.fecha_separacion IS NULL
        ORDER BY oc.fecha_calificacion DESC, oc.oficial_id DESC
        LIMIT 1;
        """;

    private const string SqlObtenerContraparteActivaPorPersona = """
        SELECT contraparte_id
        FROM pla_contraparte
        WHERE persona_id = @personaId
          AND hasta IS NULL
        ORDER BY CASE tipo_rol
                     WHEN 'DIGNATARIO' THEN 0
                     WHEN 'PROVEEDOR' THEN 1
                     WHEN 'EMPLEADO' THEN 2
                     ELSE 3
                 END,
                 desde DESC,
                 contraparte_id DESC
        LIMIT 1;
        """;

    private const string SqlExisteArchivoDigital = """
        SELECT CASE WHEN EXISTS (
            SELECT 1
            FROM cmp_archivo_digital
            WHERE archivo_id = @archivoId
        ) THEN 1 ELSE 0 END;
        """;

    private const string SqlInsertar = """
        INSERT INTO pla_oficial_cumplimiento (
            oficial_id,
            contraparte_id,
            modalidad,
            calidad,
            resolucion_designacion_id,
            numero_calificacion_seps,
            fecha_calificacion,
            vigencia_hasta,
            codigo_uafe,
            horas_capacitacion_pla,
            fecha_verificacion_impedimentos,
            fecha_separacion,
            archivo_informe_fin_id,
            fecha_aviso_salida_seps,
            archivo_aviso_salida_seps_id,
            fecha_aviso_salida_uafe,
            archivo_aviso_salida_uafe_id
        ) VALUES (
            @oficialId,
            @contraparteId,
            @modalidad,
            @calidad,
            @resolucionDesignacionId,
            @numeroCalificacionSeps,
            @fechaCalificacion,
            @vigenciaHasta,
            @codigoUafe,
            @horasCapacitacionPla,
            @fechaVerificacionImpedimentos,
            @fechaSeparacion,
            @archivoInformeFinId,
            @fechaAvisoSalidaSeps,
            @archivoAvisoSalidaSepsId,
            @fechaAvisoSalidaUafe,
            @archivoAvisoSalidaUafeId
        );
        """;

    private const string SqlActualizarSeparacion = """
        UPDATE pla_oficial_cumplimiento
        SET fecha_separacion = @fechaSeparacion,
            archivo_informe_fin_id = @archivoInformeFinId,
            fecha_aviso_salida_seps = @fechaAvisoSalidaSeps,
            archivo_aviso_salida_seps_id = @archivoAvisoSalidaSepsId,
            fecha_aviso_salida_uafe = @fechaAvisoSalidaUafe,
            archivo_aviso_salida_uafe_id = @archivoAvisoSalidaUafeId
        WHERE oficial_id = @oficialId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public OficialCumplimientoRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<OficialCumplimiento?> ObtenerVigente(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOficial>(
            transaccion,
            SqlObtenerVigente,
            parametros: null,
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<OficialCumplimiento?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid oficialId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOficial>(
            transaccion,
            SqlObtenerPorId,
            new { oficialId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<OficialCumplimiento?> ObtenerVigentePorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaOficial>(
            transaccion,
            SqlObtenerVigentePorPersona,
            new { personaId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<Guid?> ObtenerContraparteActivaPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var texto = await ConsultaSql.ConsultarUnoEnTransaccion<string?>(
            transaccion,
            SqlObtenerContraparteActivaPorPersona,
            new { personaId },
            ct).ConfigureAwait(false);

        return string.IsNullOrWhiteSpace(texto) ? null : Guid.ParseExact(texto, "D");
    }

    /// <inheritdoc />
    public async Task<bool> ExisteArchivoDigital(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid archivoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var existe = await ConsultaSql.ConsultarUnoEnTransaccion<long>(
            transaccion,
            SqlExisteArchivoDigital,
            new { archivoId },
            ct).ConfigureAwait(false);

        return existe == 1L;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        OficialCumplimiento oficial,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(oficial);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    oficialId = oficial.OficialId,
                    contraparteId = oficial.ContraparteId,
                    modalidad = oficial.Modalidad,
                    calidad = oficial.Calidad,
                    resolucionDesignacionId = oficial.ResolucionDesignacionId,
                    numeroCalificacionSeps = oficial.NumeroCalificacionSeps,
                    fechaCalificacion = oficial.FechaCalificacion,
                    vigenciaHasta = FormatearFecha(oficial.VigenciaHasta),
                    codigoUafe = oficial.CodigoUafe,
                    horasCapacitacionPla = oficial.HorasCapacitacionPla,
                    fechaVerificacionImpedimentos = FormatearFecha(oficial.FechaVerificacionImpedimentos),
                    fechaSeparacion = FormatearFecha(oficial.FechaSeparacion),
                    archivoInformeFinId = FormatearGuid(oficial.ArchivoInformeFinId),
                    fechaAvisoSalidaSeps = FormatearFecha(oficial.FechaAvisoSalidaSeps),
                    archivoAvisoSalidaSepsId = FormatearGuid(oficial.ArchivoAvisoSalidaSepsId),
                    fechaAvisoSalidaUafe = FormatearFecha(oficial.FechaAvisoSalidaUafe),
                    archivoAvisoSalidaUafeId = FormatearGuid(oficial.ArchivoAvisoSalidaUafeId),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarSeparacion(
        ITransaccionUnidadDeTrabajo transaccion,
        OficialCumplimiento oficial,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(oficial);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarSeparacion,
                new
                {
                    oficialId = oficial.OficialId,
                    fechaSeparacion = FormatearFecha(oficial.FechaSeparacion),
                    archivoInformeFinId = FormatearGuid(oficial.ArchivoInformeFinId),
                    fechaAvisoSalidaSeps = FormatearFecha(oficial.FechaAvisoSalidaSeps),
                    archivoAvisoSalidaSepsId = FormatearGuid(oficial.ArchivoAvisoSalidaSepsId),
                    fechaAvisoSalidaUafe = FormatearFecha(oficial.FechaAvisoSalidaUafe),
                    archivoAvisoSalidaUafeId = FormatearGuid(oficial.ArchivoAvisoSalidaUafeId),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static OficialCumplimiento? Mapear(FilaOficial? fila)
    {
        if (fila is null)
        {
            return null;
        }

        return OficialCumplimiento.Reconstruir(
            fila.OficialId,
            fila.ContraparteId,
            fila.Modalidad,
            fila.Calidad,
            fila.ResolucionDesignacionId,
            fila.NumeroCalificacionSeps,
            DateOnly.ParseExact(fila.FechaCalificacionTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            ParsearFechaOpcional(fila.VigenciaHastaTexto),
            fila.CodigoUafe,
            checked((int)fila.HorasCapacitacionPla),
            ParsearFechaOpcional(fila.FechaVerificacionImpedimentosTexto),
            ParsearFechaOpcional(fila.FechaSeparacionTexto),
            ParsearGuidOpcional(fila.ArchivoInformeFinIdTexto),
            ParsearFechaOpcional(fila.FechaAvisoSalidaSepsTexto),
            ParsearGuidOpcional(fila.ArchivoAvisoSalidaSepsIdTexto),
            ParsearFechaOpcional(fila.FechaAvisoSalidaUafeTexto),
            ParsearGuidOpcional(fila.ArchivoAvisoSalidaUafeIdTexto));
    }

    private static DateOnly? ParsearFechaOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? null
            : DateOnly.ParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static Guid? ParsearGuidOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : Guid.ParseExact(texto.Trim(), "D");

    private static string? FormatearFecha(DateOnly? fecha) =>
        fecha?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string? FormatearGuid(Guid? valor) =>
        valor?.ToString("D", CultureInfo.InvariantCulture);

    private sealed class FilaOficial
    {
        public Guid OficialId { get; init; }
        public Guid ContraparteId { get; init; }
        public string Modalidad { get; init; } = string.Empty;
        public string Calidad { get; init; } = string.Empty;
        public Guid ResolucionDesignacionId { get; init; }
        public string NumeroCalificacionSeps { get; init; } = string.Empty;
        public string FechaCalificacionTexto { get; init; } = string.Empty;
        public string? VigenciaHastaTexto { get; init; }
        public string CodigoUafe { get; init; } = string.Empty;
        public long HorasCapacitacionPla { get; init; }
        public string? FechaVerificacionImpedimentosTexto { get; init; }
        public string? FechaSeparacionTexto { get; init; }
        public string? ArchivoInformeFinIdTexto { get; init; }
        public string? FechaAvisoSalidaSepsTexto { get; init; }
        public string? ArchivoAvisoSalidaSepsIdTexto { get; init; }
        public string? FechaAvisoSalidaUafeTexto { get; init; }
        public string? ArchivoAvisoSalidaUafeIdTexto { get; init; }
    }
}
