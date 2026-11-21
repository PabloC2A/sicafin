using System.Diagnostics;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using SICAFIN.Application.Ahorros;
using SICAFIN.Application.Caja;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Creditos;
using SICAFIN.Application.Seguridad;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Seguridad.Comandos;

namespace SICAFIN.Application.Common.Behaviors;

/// <summary>
/// Pipeline behavior de MediatR que intercepta comandos que mutan el estado
/// registrando la traza de ejecución en Serilog y en AuditoriaComando.
/// El "quién" sale de la sesión (<see cref="IUsuarioActual"/>), no del request: el
/// UsuarioId del comando solo se usa sin sesión (p. ej. AutenticarUsuario).
/// </summary>
public sealed class AuditLoggingBehavior<TRequest, TResponse>(
    ILogger<AuditLoggingBehavior<TRequest, TResponse>> logger,
    IAuditoriaRepositorio auditoria,
    IUnitOfWork uow,
    IFechaOperativa fechaOperativa,
    IUsuarioActual usuarioActual)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = false
    };

    private static readonly string NombreComando = typeof(TRequest).Name;

    private static readonly bool EsComando = typeof(TRequest).GetInterfaces()
        .Any(i => i == typeof(IComando) ||
                 (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IComando<>)));

    private static readonly string Entidad = DeterminarEntidad(typeof(TRequest));

    private static readonly System.Reflection.PropertyInfo? PropEjecutado = typeof(TRequest).GetProperty("EjecutadoPor");
    private static readonly System.Reflection.PropertyInfo? PropUsuario = typeof(TRequest).GetProperty("UsuarioId");

    private static readonly bool EsTipoResultado =
        typeof(TResponse).IsGenericType &&
        typeof(TResponse).GetGenericTypeDefinition() == typeof(Resultado<>);

    private static readonly System.Reflection.PropertyInfo? PropResultadoExitoso =
        EsTipoResultado ? typeof(TResponse).GetProperty(nameof(Resultado<object>.EsExitoso)) : null;

    private static readonly System.Reflection.PropertyInfo? PropResultadoErrores =
        EsTipoResultado ? typeof(TResponse).GetProperty(nameof(Resultado<object>.Errores)) : null;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // Solo los comandos auditan mutaciones; las consultas (IConsulta) se omiten
        if (!EsComando)
        {
            return await next(cancellationToken);
        }

        var stopwatch = Stopwatch.StartNew();
        var usuarioId = ExtraerUsuarioId(request);

        Log.IniciandoComando(logger, NombreComando, usuarioId);

        TResponse response;
        try
        {
            response = await next(cancellationToken);
        }
        catch (SesionRevocadaAntesDeGuardarException ex) when (ResultFactory<TResponse>.EsResultado)
        {
            response = ResultFactory<TResponse>.CrearFallido([DomainError.Forbidden(ex.Message)]);
        }
        catch (Exception ex) when (ex is ConflictoConcurrenciaTurnoException or ConflictoConcurrenciaCreditoException
            or ConflictoConcurrenciaUsuarioException or ConflictoConcurrenciaAhorroException
            && ResultFactory<TResponse>.EsResultado)
        {
            response = ResultFactory<TResponse>.CrearFallido([DomainError.Conflict(ex.Message)]);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            Log.ErrorAlProcesar(logger, NombreComando, stopwatch.ElapsedMilliseconds, ex);

            // El guardado de auditoría no debe arrastrar las mutaciones a medias del comando.
            uow.DescartarCambios();

            await RegistrarAuditoriaAsync(
                usuarioId,
                NombreComando,
                Entidad,
                request,
                exitoso: false,
                error: ex.Message,
                cancellationToken);

            throw;
        }

        stopwatch.Stop();

        var (exitoso, errorMensaje) = EvaluarResultado(response);

        if (exitoso)
        {
            Log.ComandoCompletado(logger, NombreComando, stopwatch.ElapsedMilliseconds);
        }
        else
        {
            Log.ComandoRechazado(logger, NombreComando, errorMensaje, stopwatch.ElapsedMilliseconds);

            // Comando fallido: sus cambios pendientes se descartan antes de guardar la auditoría.
            uow.DescartarCambios();
        }

        await RegistrarAuditoriaAsync(
            usuarioId,
            NombreComando,
            Entidad,
            request,
            exitoso,
            errorMensaje,
            cancellationToken);

        return response;
    }

    private async Task RegistrarAuditoriaAsync(
        string usuarioId,
        string accion,
        string entidad,
        TRequest request,
        bool exitoso,
        string? error,
        CancellationToken ct)
    {
        try
        {
            string? trama = null;
            try
            {
                // La auditoría conserva el contexto de la operación, nunca credenciales ni valores de conexión.
                object datosAuditables = request switch
                {
                    AutenticarUsuario c => new { c.Codigo },
                    RegistrarUsuario c => new { c.Codigo, c.Nombres, c.RolId, c.UsuarioId },
                    CambiarClave c => new { c.UsuarioId },
                    DefinirPropiedadServicio c => new { c.ServicioId, c.Clave, c.EsSecreto, c.UsuarioId },
                    CrearServicioExterno c => new { c.Nombre, c.Tipo, c.UsuarioId },
                    ActualizarServicioExterno c => new { c.ServicioId, c.Habilitado, c.UsuarioId },
                    _ => request
                };
                trama = JsonSerializer.Serialize(datosAuditables, _jsonOptions);
                if (trama.Length > 2000)
                    trama = trama[..1997] + "...";
            }
            catch
            {
                // ToString() de un record puede incluir secretos si falla la serialización.
                trama = null;
            }

            var registro = AuditoriaComando.Registrar(
                usuarioId,
                accion,
                entidad,
                fechaOperativa.Hoy,
                exitoso,
                trama: trama,
                error: error);

            await auditoria.AgregarAsync(registro, ct);
            await uow.GuardarCambiosAsync(ct);
        }
        catch (Exception ex)
        {
            Log.FalloAlRegistrar(logger, accion, ex);
        }
    }

    private string ExtraerUsuarioId(TRequest request)
    {
        if (usuarioActual.Autenticado)
            return usuarioActual.Codigo;

        if (PropEjecutado is not null && PropEjecutado.GetValue(request) is string ejecutadoPor && !string.IsNullOrWhiteSpace(ejecutadoPor))
            return ejecutadoPor.Trim();

        if (PropUsuario is not null && PropUsuario.GetValue(request) is string usuario && !string.IsNullOrWhiteSpace(usuario))
            return usuario.Trim();

        return "sistema";
    }

    private static string DeterminarEntidad(Type tipoComando)
    {
        var ns = tipoComando.Namespace ?? string.Empty;
        var partes = ns.Split('.');
        return partes.Length >= 3 ? partes[2] : "Sistema";
    }

    private static (bool Exitoso, string? Error) EvaluarResultado(TResponse response)
    {
        if (response is null || !EsTipoResultado)
            return (true, null);

        var esExitoso = (bool)(PropResultadoExitoso?.GetValue(response) ?? true);

        if (!esExitoso)
        {
            if (PropResultadoErrores?.GetValue(response) is IReadOnlyList<DomainError> errores && errores.Count > 0)
            {
                return (false, string.Join("; ", errores.Select(e => e.Mensaje)));
            }
            return (false, "Operación no exitosa");
        }

        return (true, null);
    }

    private static class Log
    {
        private static readonly Action<ILogger, string, string, Exception?> _iniciandoComando =
            LoggerMessage.Define<string, string>(
                LogLevel.Information,
                new EventId(1, nameof(IniciandoComando)),
                "Iniciando comando {Comando} por usuario '{UsuarioId}'");

        private static readonly Action<ILogger, string, long, Exception?> _errorAlProcesar =
            LoggerMessage.Define<string, long>(
                LogLevel.Error,
                new EventId(2, nameof(ErrorAlProcesar)),
                "Error al procesar comando {Comando} tras {ElapsedMs}ms");

        private static readonly Action<ILogger, string, long, Exception?> _comandoCompletado =
            LoggerMessage.Define<string, long>(
                LogLevel.Information,
                new EventId(3, nameof(ComandoCompletado)),
                "Comando {Comando} completado con éxito en {ElapsedMs}ms");

        private static readonly Action<ILogger, string, string?, long, Exception?> _comandoRechazado =
            LoggerMessage.Define<string, string?, long>(
                LogLevel.Warning,
                new EventId(4, nameof(ComandoRechazado)),
                "Comando {Comando} rechazado por regla de negocio: {Error} en {ElapsedMs}ms");

        private static readonly Action<ILogger, string, Exception?> _falloAlRegistrar =
            LoggerMessage.Define<string>(
                LogLevel.Error,
                new EventId(5, nameof(FalloAlRegistrar)),
                "Fallo al registrar entrada en AuditoriaComando para {Comando}");

        public static void IniciandoComando(ILogger logger, string comando, string usuarioId) =>
            _iniciandoComando(logger, comando, usuarioId, null);

        public static void ErrorAlProcesar(ILogger logger, string comando, long elapsedMs, Exception ex) =>
            _errorAlProcesar(logger, comando, elapsedMs, ex);

        public static void ComandoCompletado(ILogger logger, string comando, long elapsedMs) =>
            _comandoCompletado(logger, comando, elapsedMs, null);

        public static void ComandoRechazado(ILogger logger, string comando, string? error, long elapsedMs) =>
            _comandoRechazado(logger, comando, error, elapsedMs, null);

        public static void FalloAlRegistrar(ILogger logger, string comando, Exception ex) =>
            _falloAlRegistrar(logger, comando, ex);
    }
}
