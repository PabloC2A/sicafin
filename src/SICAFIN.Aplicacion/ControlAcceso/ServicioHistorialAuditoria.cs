using System.Globalization;
using System.Text;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.ControlAcceso;

/// <summary>Proyección libre de dominio de una entrada del historial funcional de auditoría (Audit Trail).</summary>
public sealed record EntradaHistorialAuditoriaDto(
    Guid EventoOperacionId,
    DateTimeOffset FechaHoraUtc,
    string NombreUsuario,
    string Dispositivo,
    string Ip,
    string Modulo,
    string Operacion,
    string Entidad,
    string RecursoId,
    ResultadoEventoOperacion Resultado,
    string? Motivo,
    Guid? AutorizacionId,
    string? ReferenciaAutorizacion,
    Guid? AsientoId,
    string? ComprobanteCodigo,
    string? DetalleResumen);

/// <summary>Proyección libre de enums de dominio de una entrada del historial de auditoría para gRPC.</summary>
public sealed record EntradaHistorialAuditoriaServicioDto(
    Guid EventoOperacionId,
    DateTimeOffset FechaHoraUtc,
    string NombreUsuario,
    string Dispositivo,
    string Ip,
    string Modulo,
    string Operacion,
    string Entidad,
    string RecursoId,
    string Resultado,
    string? Motivo,
    Guid? AutorizacionId,
    string? ReferenciaAutorizacion,
    Guid? AsientoId,
    string? ComprobanteCodigo,
    string? DetalleResumen);

/// <summary>Resumen de verificación conjunta del historial funcional y la cadena criptográfica técnica.</summary>
public sealed record EstadoIntegridadAuditoriaDto(
    bool CadenaIntegra,
    long RupturasDetectadas,
    DateTimeOffset VerificadoEnUtc);

/// <summary>
/// Servicio de consulta, verificación y exportación del historial funcional de auditoría (Audit Trail estilo Mifos),
/// autorizado por permisos efectivos (<c>auditoria.consultar</c>, <c>auditoria.exportar</c>, <c>auditoria.verificar_integridad</c>)
/// sin exigir el rol fijo <c>AUDITOR</c>.
/// </summary>
public sealed class ServicioHistorialAuditoria
{
    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IEventoOperacionRepositorio _eventos;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly ISesion _sesion;
    private readonly TimeProvider _reloj;

    /// <summary>Crea el servicio.</summary>
    public ServicioHistorialAuditoria(
        IUnidadDeTrabajo unidadDeTrabajo,
        IEventoOperacionRepositorio eventos,
        ISesionUsuarioRepositorio sesiones,
        ISesion sesion,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(eventos);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(reloj);
        _unidadDeTrabajo = unidadDeTrabajo;
        _eventos = eventos;
        _sesiones = sesiones;
        _sesion = sesion;
        _reloj = reloj;
    }

    /// <summary>Consulta el historial funcional de auditoría aplicando filtros y permiso <c>auditoria.consultar</c>.</summary>
    public async Task<Resultado<IReadOnlyList<EntradaHistorialAuditoriaDto>>> Consultar(
        FiltroHistorialAuditoria filtro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var autorizacion = await AutorizarAsync(
            PermisosSistema.AuditoriaConsultar,
            "No tiene permiso para consultar el historial de auditoría.",
            ct).ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return autorizacion.Error;
        }

        var registros = await _eventos.Consultar(filtro, ct).ConfigureAwait(false);
        return registros.Select(Mapear).ToList();
    }

    /// <summary>Exporta el historial funcional filtrado a CSV neutralizado contra inyección de fórmulas.</summary>
    public async Task<Resultado<string>> ExportarCsv(
        FiltroHistorialAuditoria filtro,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        var autorizacion = await AutorizarAsync(
            PermisosSistema.AuditoriaExportar,
            "No tiene permiso para exportar el historial de auditoría.",
            ct).ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return autorizacion.Error;
        }

        var registros = await _eventos.Consultar(filtro, ct).ConfigureAwait(false);
        var sb = new StringBuilder();
        sb.AppendLine("fecha_hora_utc,usuario,dispositivo,ip,modulo,operacion,entidad,recurso_id,resultado,referencia_autorizacion,comprobante,asiento_id,motivo,detalle");
        foreach (var r in registros)
        {
            sb.Append(EscaparCsv(r.Evento.FechaHoraUtc.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture))).Append(',');
            sb.Append(EscaparCsv(r.NombreUsuario)).Append(',');
            sb.Append(EscaparCsv(r.Dispositivo)).Append(',');
            sb.Append(EscaparCsv(r.Ip)).Append(',');
            sb.Append(EscaparCsv(r.Evento.Modulo)).Append(',');
            sb.Append(EscaparCsv(r.Evento.Operacion)).Append(',');
            sb.Append(EscaparCsv(r.Evento.Entidad)).Append(',');
            sb.Append(EscaparCsv(r.Evento.RecursoId)).Append(',');
            sb.Append(EscaparCsv(r.Evento.Resultado.ToString().ToUpperInvariant())).Append(',');
            sb.Append(EscaparCsv(r.ReferenciaAutorizacion)).Append(',');
            sb.Append(EscaparCsv(r.Evento.ComprobanteCodigo)).Append(',');
            sb.Append(EscaparCsv(r.Evento.AsientoId?.ToString("D"))).Append(',');
            sb.Append(EscaparCsv(r.Evento.Motivo)).Append(',');
            sb.AppendLine(EscaparCsv(r.Evento.DetalleResumen));
        }

        return sb.ToString();
    }

    /// <summary>Verifica la integridad de la cadena criptográfica de la bitácora técnica.</summary>
    public async Task<Resultado<EstadoIntegridadAuditoriaDto>> VerificarIntegridad(CancellationToken ct = default)
    {
        var autorizacion = await AutorizarAsync(
            PermisosSistema.AuditoriaVerificarIntegridad,
            "No tiene permiso para verificar la integridad de la bitácora de auditoría.",
            ct).ConfigureAwait(false);
        if (autorizacion.EsFallo)
        {
            return autorizacion.Error;
        }

        var rupturas = await _eventos.ContarRupturasCadenaTecnica(ct).ConfigureAwait(false);
        return new EstadoIntegridadAuditoriaDto(rupturas == 0, rupturas, _reloj.GetUtcNow());
    }

    /// <summary>Consulta el historial de auditoría en proyección desacoplada de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<EntradaHistorialAuditoriaServicioDto>>> ConsultarParaServicio(
        Guid? usuarioId,
        string? modulo,
        string? operacion,
        string? entidad,
        string? recursoId,
        string? resultadoTexto,
        DateTimeOffset? desdeUtc,
        DateTimeOffset? hastaUtc,
        int limite,
        CancellationToken ct = default)
    {
        if (!TryParsearResultadoOpcional(resultadoTexto, out var resultadoEnum))
        {
            return RespuestaAplicacion<IReadOnlyList<EntradaHistorialAuditoriaServicioDto>>.CrearFallo(
                ErrorAplicacion.Funcional(
                    "E-AUD-RESULTADO",
                    "El filtro de resultado no es válido (EXITO, RECHAZO_NEGOCIO, RECHAZO_PERMISO o ERROR_TECNICO)."));
        }

        var res = await Consultar(
            new FiltroHistorialAuditoria(modulo, operacion, usuarioId, entidad, recursoId, resultadoEnum, desdeUtc, hastaUtc, limite),
            ct).ConfigureAwait(false);
        if (res.EsFallo)
        {
            return RespuestaAplicacion.Desde<IReadOnlyList<EntradaHistorialAuditoriaServicioDto>>(res.Error);
        }

        IReadOnlyList<EntradaHistorialAuditoriaServicioDto> lista = [.. res.Valor.Select(MapearServicio)];
        return RespuestaAplicacion<IReadOnlyList<EntradaHistorialAuditoriaServicioDto>>.CrearExito(lista);
    }

    /// <summary>Exporta el historial de auditoría en formato CSV desacoplado de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<string>> ExportarCsvParaServicio(
        Guid? usuarioId,
        string? modulo,
        string? operacion,
        string? entidad,
        string? recursoId,
        string? resultadoTexto,
        DateTimeOffset? desdeUtc,
        DateTimeOffset? hastaUtc,
        int limite,
        CancellationToken ct = default)
    {
        if (!TryParsearResultadoOpcional(resultadoTexto, out var resultadoEnum))
        {
            return RespuestaAplicacion<string>.CrearFallo(
                ErrorAplicacion.Funcional(
                    "E-AUD-RESULTADO",
                    "El filtro de resultado no es válido (EXITO, RECHAZO_NEGOCIO, RECHAZO_PERMISO o ERROR_TECNICO)."));
        }

        var res = await ExportarCsv(
            new FiltroHistorialAuditoria(modulo, operacion, usuarioId, entidad, recursoId, resultadoEnum, desdeUtc, hastaUtc, limite),
            ct).ConfigureAwait(false);
        return RespuestaAplicacion.Desde(res);
    }

    /// <summary>Verifica integridad de la cadena de auditoría en proyección desacoplada de dominio para gRPC.</summary>
    public async Task<RespuestaAplicacion<EstadoIntegridadAuditoriaDto>> VerificarIntegridadParaServicio(
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await VerificarIntegridad(ct).ConfigureAwait(false));

    private static bool TryParsearResultadoOpcional(string? texto, out ResultadoEventoOperacion? valor)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            return true;
        }

        switch (texto.Trim().ToUpperInvariant())
        {
            case "EXITO":
                valor = ResultadoEventoOperacion.Exito;
                return true;
            case "RECHAZADO":
                valor = ResultadoEventoOperacion.Rechazado;
                return true;
            case "REVERTIDO":
                valor = ResultadoEventoOperacion.Revertido;
                return true;
            default:
                valor = null;
                return false;
        }
    }

    private static string ResultadoATexto(ResultadoEventoOperacion resultado) => resultado switch
    {
        ResultadoEventoOperacion.Exito => "EXITO",
        ResultadoEventoOperacion.Rechazado => "RECHAZADO",
        ResultadoEventoOperacion.Revertido => "REVERTIDO",
        _ => resultado.ToString().ToUpperInvariant(),
    };

    private static EntradaHistorialAuditoriaServicioDto MapearServicio(EntradaHistorialAuditoriaDto d) => new(
        d.EventoOperacionId,
        d.FechaHoraUtc,
        d.NombreUsuario,
        d.Dispositivo,
        d.Ip,
        d.Modulo,
        d.Operacion,
        d.Entidad,
        d.RecursoId,
        ResultadoATexto(d.Resultado),
        d.Motivo,
        d.AutorizacionId,
        d.ReferenciaAutorizacion,
        d.AsientoId,
        d.ComprobanteCodigo,
        d.DetalleResumen);

    private async Task<Resultado> AutorizarAsync(string permiso, string mensajeDenegado, CancellationToken ct)
    {
        if (!_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Debe iniciar sesión para acceder al historial de auditoría.");
        }

        await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        await tx.Deshacer(ct).ConfigureAwait(false);

        return PoliticaAutorizacion
            .PermisoEfectivo(permiso, mensajeDenegado, excluirAuditor: false)
            .Evaluar(rolesYPermisos);
    }

    private static EntradaHistorialAuditoriaDto Mapear(RegistroHistorialAuditoria r) => new(
        r.Evento.EventoOperacionId,
        r.Evento.FechaHoraUtc,
        r.NombreUsuario,
        r.Dispositivo,
        r.Ip,
        r.Evento.Modulo,
        r.Evento.Operacion,
        r.Evento.Entidad,
        r.Evento.RecursoId,
        r.Evento.Resultado,
        r.Evento.Motivo,
        r.Evento.AutorizacionId,
        r.ReferenciaAutorizacion,
        r.Evento.AsientoId,
        r.Evento.ComprobanteCodigo,
        r.Evento.DetalleResumen);

    private static string EscaparCsv(string? valor)
    {
        if (string.IsNullOrEmpty(valor))
        {
            return string.Empty;
        }

        var limpio = valor.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
        if (limpio.Length > 0 && limpio[0] is '=' or '+' or '-' or '@' or '\t')
        {
            limpio = "'" + limpio;
        }

        return limpio.Contains(',', StringComparison.Ordinal) || limpio.Contains('"', StringComparison.Ordinal)
            ? $"\"{limpio.Replace("\"", "\"\"", StringComparison.Ordinal)}\""
            : limpio;
    }
}
