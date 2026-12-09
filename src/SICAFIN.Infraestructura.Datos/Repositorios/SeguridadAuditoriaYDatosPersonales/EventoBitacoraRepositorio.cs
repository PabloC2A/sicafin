using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="EventoBitacora"/> (<c>aud_bitacora_auditoria</c>)
/// y verificación de integridad mediante <c>v_aud_cadena_rota</c> (<c>SCRUM-61</c>, <c>ADR-035</c>).
/// </summary>
public sealed class EventoBitacoraRepositorio : IEventoBitacoraRepositorio
{
    private const string SqlCadenaIntegra = """
        SELECT NOT EXISTS (SELECT 1 FROM v_aud_cadena_rota);
        """;

    private const string ColumnasEvento = """
        SELECT evento_id AS EventoId,
               sesion_usuario_id AS SesionUsuarioId,
               politica_retencion_id AS PoliticaRetencionId,
               fecha_hora_utc AS FechaHoraUtc,
               tabla AS Tabla,
               registro_id AS RegistroId,
               accion AS Accion,
               valor_anterior AS ValorAnterior,
               valor_nuevo AS ValorNuevo,
               motivo AS Motivo,
               hash_anterior AS HashAnterior,
               hash_actual AS HashActual,
               sello_id AS SelloId
        FROM aud_bitacora_auditoria
        """;

    private const string SqlListarPorFecha = $"""
        {ColumnasEvento}
        WHERE fecha_hora_utc >= @inicioUtc
          AND fecha_hora_utc < @finUtc
        ORDER BY evento_id ASC;
        """;

    private const string SqlListarPorRango = $"""
        {ColumnasEvento}
        WHERE evento_id BETWEEN @eventoDesde AND @eventoHasta
        ORDER BY evento_id ASC;
        """;

    private const string SqlAsignarSelloRango = """
        UPDATE aud_bitacora_auditoria
        SET sello_id = @selloId
        WHERE evento_id BETWEEN @eventoDesde AND @eventoHasta;
        """;

    private const string SqlAsignarSelloIndividual = """
        UPDATE aud_bitacora_auditoria
        SET sello_id = @selloId
        WHERE evento_id = @eventoId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public EventoBitacoraRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<bool> CadenaEstaIntegra(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var integra = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlCadenaIntegra,
            ct: ct).ConfigureAwait(false);

        return integra == 1;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EventoBitacora>> ListarPorFecha(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly fecha,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var inicioUtc = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00";
        var finUtc = fecha.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00";

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaEventoBitacora>(
            transaccion,
            SqlListarPorFecha,
            new { inicioUtc, finUtc },
            ct).ConfigureAwait(false);

        return MapearEventos(filas);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<EventoBitacora>> ListarPorRango(
        ITransaccionUnidadDeTrabajo transaccion,
        long eventoDesde,
        long eventoHasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaEventoBitacora>(
            transaccion,
            SqlListarPorRango,
            new { eventoDesde, eventoHasta },
            ct).ConfigureAwait(false);

        return MapearEventos(filas);
    }

    /// <inheritdoc />
    public async Task AsignarSello(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid selloId,
        IReadOnlyList<EventoBitacora> eventos,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(eventos);

        if (eventos.Count == 0)
        {
            return;
        }

        var primero = eventos[0].EventoId;
        var ultimo = eventos[^1].EventoId;
        if (ultimo - primero + 1 == eventos.Count)
        {
            await transaccion.Conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlAsignarSelloRango,
                    new { selloId, eventoDesde = primero, eventoHasta = ultimo },
                    transaccion.Transaccion,
                    cancellationToken: ct)).ConfigureAwait(false);
            return;
        }

        var parametros = eventos
            .Select(e => new { selloId, eventoId = e.EventoId })
            .ToArray();

        await transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlAsignarSelloIndividual,
                parametros,
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
    }

    private static EventoBitacora[] MapearEventos(IReadOnlyList<FilaEventoBitacora> filas) =>
        filas.Select(static f => new EventoBitacora(
            f.EventoId,
            f.SesionUsuarioId,
            f.PoliticaRetencionId,
            f.FechaHoraUtc,
            f.Tabla,
            f.RegistroId,
            f.Accion,
            f.ValorAnterior,
            f.ValorNuevo,
            f.Motivo,
            f.HashAnterior,
            f.HashActual,
            f.SelloId)).ToArray();

    private sealed record FilaEventoBitacora(
        long EventoId,
        Guid SesionUsuarioId,
        Guid PoliticaRetencionId,
        DateTimeOffset FechaHoraUtc,
        string Tabla,
        string RegistroId,
        string Accion,
        string? ValorAnterior,
        string? ValorNuevo,
        string? Motivo,
        string? HashAnterior,
        string HashActual,
        Guid? SelloId);
}
