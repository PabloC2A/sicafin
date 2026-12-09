using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para <see cref="SuplenciaRol"/> (<c>aud_suplencia_rol</c>)
/// y consulta del calendario de feriados vigente en <c>reg_feriado</c> (SCRUM-32, ADR-035).
/// </summary>
public sealed class SuplenciaRolRepositorio : ISuplenciaRolRepositorio
{
    private const string SqlObtenerPorId = """
        SELECT suplencia_rol_id AS SuplenciaRolId,
               usuario_suplente_id AS UsuarioSuplenteId,
               rol_titular_id AS RolTitularId,
               rol_suplido_id AS RolSuplidoId,
               resolucion_organo_control_id AS ResolucionOrganoControlIdTexto,
               desde AS Desde,
               hasta AS Hasta,
               motivo AS Motivo,
               estado AS EstadoTexto,
               registrado_por AS RegistradoPor,
               cerrado_por AS CerradoPorTexto,
               fecha_cierre AS FechaCierreTexto
        FROM aud_suplencia_rol
        WHERE suplencia_rol_id = @suplenciaRolId
        LIMIT 1;
        """;

    private const string SqlListarPorSuplenteYRolSuplido = """
        SELECT suplencia_rol_id AS SuplenciaRolId,
               usuario_suplente_id AS UsuarioSuplenteId,
               rol_titular_id AS RolTitularId,
               rol_suplido_id AS RolSuplidoId,
               resolucion_organo_control_id AS ResolucionOrganoControlIdTexto,
               desde AS Desde,
               hasta AS Hasta,
               motivo AS Motivo,
               estado AS EstadoTexto,
               registrado_por AS RegistradoPor,
               cerrado_por AS CerradoPorTexto,
               fecha_cierre AS FechaCierreTexto
        FROM aud_suplencia_rol
        WHERE usuario_suplente_id = @usuarioSuplenteId
          AND rol_suplido_id = @rolSuplidoId
        ORDER BY desde DESC;
        """;

    private const string SqlFeriadosVigentes = """
        SELECT DISTINCT f.fecha
        FROM reg_feriado f
        WHERE f.fecha BETWEEN @desde AND @hasta
          AND f.vigente_desde <= f.fecha
          AND (f.vigente_hasta IS NULL OR f.vigente_hasta >= f.fecha)
        ORDER BY f.fecha;
        """;

    private const string SqlExisteResolucion = """
        SELECT COUNT(*)
        FROM gob_resolucion_organo
        WHERE resolucion_id = @resolucionId;
        """;

    private const string SqlInsertarSuplencia = """
        INSERT INTO aud_suplencia_rol (
            suplencia_rol_id,
            usuario_suplente_id,
            rol_titular_id,
            rol_suplido_id,
            resolucion_organo_control_id,
            desde,
            hasta,
            motivo,
            estado,
            registrado_por,
            cerrado_por,
            fecha_cierre
        ) VALUES (
            @suplenciaRolId,
            @usuarioSuplenteId,
            @rolTitularId,
            @rolSuplidoId,
            @resolucionOrganoControlId,
            @desde,
            @hasta,
            @motivo,
            @estado,
            @registradoPor,
            @cerradoPor,
            @fechaCierre
        );
        """;

    private const string SqlActualizarCierre = """
        UPDATE aud_suplencia_rol
        SET estado = @estado,
            cerrado_por = @cerradoPor,
            fecha_cierre = @fechaCierre
        WHERE suplencia_rol_id = @suplenciaRolId;
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de los manejadores de tipo SQLite.</summary>
    public SuplenciaRolRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<SuplenciaRol?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid suplenciaRolId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaSuplenciaRol>(
            transaccion,
            SqlObtenerPorId,
            new { suplenciaRolId },
            ct).ConfigureAwait(false);

        return MapearSuplencia(fila);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SuplenciaRol>> ListarPorSuplenteYRolSuplido(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid usuarioSuplenteId,
        Guid rolSuplidoId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var filas = await ConsultaSql.ConsultarEnTransaccion<FilaSuplenciaRol>(
            transaccion,
            SqlListarPorSuplenteYRolSuplido,
            new { usuarioSuplenteId, rolSuplidoId },
            ct).ConfigureAwait(false);

        return filas.Select(f => MapearSuplencia(f)!).ToArray();
    }

    /// <inheritdoc />
    public Task<IReadOnlyCollection<DateOnly>> ListarFeriadosVigentes(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        return ListarFeriadosInterno(transaccion, desde, hasta, ct);
    }

    /// <inheritdoc />
    public async Task<bool> ExisteResolucionOrganoControl(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var conteo = await ConsultaSql.ConsultarEscalarEnTransaccion<long>(
            transaccion,
            SqlExisteResolucion,
            new { resolucionId },
            ct).ConfigureAwait(false);

        return conteo > 0;
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SuplenciaRol suplencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(suplencia);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertarSuplencia,
                new
                {
                    suplenciaRolId = suplencia.SuplenciaRolId,
                    usuarioSuplenteId = suplencia.UsuarioSuplenteId,
                    rolTitularId = suplencia.RolTitularId,
                    rolSuplidoId = suplencia.RolSuplidoId,
                    resolucionOrganoControlId = suplencia.ResolucionOrganoControlId?.ToString("D", CultureInfo.InvariantCulture),
                    desde = suplencia.Desde,
                    hasta = suplencia.Hasta,
                    motivo = suplencia.Motivo,
                    estado = suplencia.EstadoComoTexto(),
                    registradoPor = suplencia.RegistradoPor,
                    cerradoPor = suplencia.CerradoPor?.ToString("D", CultureInfo.InvariantCulture),
                    fechaCierre = suplencia.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    /// <inheritdoc />
    public Task ActualizarCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        SuplenciaRol suplencia,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(suplencia);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlActualizarCierre,
                new
                {
                    suplenciaRolId = suplencia.SuplenciaRolId,
                    estado = suplencia.EstadoComoTexto(),
                    cerradoPor = suplencia.CerradoPor?.ToString("D", CultureInfo.InvariantCulture),
                    fechaCierre = suplencia.FechaCierre?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private static async Task<IReadOnlyCollection<DateOnly>> ListarFeriadosInterno(
        ITransaccionUnidadDeTrabajo transaccion,
        DateOnly desde,
        DateOnly hasta,
        CancellationToken ct)
    {
        var filas = await ConsultaSql.ConsultarEnTransaccion<DateOnly>(
            transaccion,
            SqlFeriadosVigentes,
            new { desde, hasta },
            ct).ConfigureAwait(false);

        return filas;
    }

    private static SuplenciaRol? MapearSuplencia(FilaSuplenciaRol? fila)
    {
        if (fila is null)
        {
            return null;
        }

        Guid? resolucionId = string.IsNullOrWhiteSpace(fila.ResolucionOrganoControlIdTexto)
            ? null
            : Guid.ParseExact(fila.ResolucionOrganoControlIdTexto, "D");

        Guid? cerradoPor = string.IsNullOrWhiteSpace(fila.CerradoPorTexto)
            ? null
            : Guid.ParseExact(fila.CerradoPorTexto, "D");

        DateOnly? fechaCierre = string.IsNullOrWhiteSpace(fila.FechaCierreTexto)
            ? null
            : DateOnly.ParseExact(fila.FechaCierreTexto, "yyyy-MM-dd", CultureInfo.InvariantCulture);

        return SuplenciaRol.Reconstituir(
            fila.SuplenciaRolId,
            fila.UsuarioSuplenteId,
            fila.RolTitularId,
            fila.RolSuplidoId,
            resolucionId,
            fila.Desde,
            fila.Hasta,
            fila.Motivo,
            SuplenciaRol.ParsearEstado(fila.EstadoTexto),
            fila.RegistradoPor,
            cerradoPor,
            fechaCierre);
    }

    private sealed record FilaSuplenciaRol(
        Guid SuplenciaRolId,
        Guid UsuarioSuplenteId,
        Guid RolTitularId,
        Guid RolSuplidoId,
        string? ResolucionOrganoControlIdTexto,
        DateOnly Desde,
        DateOnly Hasta,
        string Motivo,
        string EstadoTexto,
        Guid RegistradoPor,
        string? CerradoPorTexto,
        string? FechaCierreTexto);
}
