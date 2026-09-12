using System.Diagnostics;
using System.Text.Json;
using MediatR;
using Microsoft.Extensions.Logging;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common.Behaviors;

/// <summary>
/// Pipeline behavior de MediatR que intercepta comandos que mutan el estado
/// registrando la traza de ejecución en Serilog y en AuditoriaComando (m_portfolio_command_source).
/// </summary>
public sealed class AuditLoggingBehavior<TRequest, TResponse>(
    ILogger<AuditLoggingBehavior<TRequest, TResponse>> logger,
    IAuditoriaRepositorio auditoria,
    IFechaOperativa fechaOperativa)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = false
    };

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var nombreComando = typeof(TRequest).Name;

        // Solo los comandos auditan mutaciones; las consultas (IConsulta) se omiten
        var esComando = typeof(TRequest).GetInterfaces()
            .Any(i => i == typeof(IComando) ||
                     (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IComando<>)));

        if (!esComando)
        {
            return await next();
        }

        var stopwatch = Stopwatch.StartNew();
        var usuarioId = ExtraerUsuarioId(request);
        var entidad = DeterminarEntidad(typeof(TRequest));

        logger.LogInformation(
            "Iniciando comando {Comando} por usuario '{UsuarioId}'",
            nombreComando, usuarioId);

        TResponse response;
        try
        {
            response = await next();
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            logger.LogError(ex,
                "Error al procesar comando {Comando} tras {ElapsedMs}ms",
                nombreComando, stopwatch.ElapsedMilliseconds);

            await RegistrarAuditoriaAsync(
                usuarioId,
                nombreComando,
                entidad,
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
            logger.LogInformation(
                "Comando {Comando} completado con éxito en {ElapsedMs}ms",
                nombreComando, stopwatch.ElapsedMilliseconds);
        }
        else
        {
            logger.LogWarning(
                "Comando {Comando} rechazado por regla de negocio: {Error} en {ElapsedMs}ms",
                nombreComando, errorMensaje, stopwatch.ElapsedMilliseconds);
        }

        await RegistrarAuditoriaAsync(
            usuarioId,
            nombreComando,
            entidad,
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
                trama = JsonSerializer.Serialize(request, _jsonOptions);
                if (trama.Length > 2000)
                    trama = trama[..1997] + "...";
            }
            catch
            {
                trama = request.ToString();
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
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Fallo al registrar entrada en AuditoriaComando para {Comando}", accion);
        }
    }

    private static string ExtraerUsuarioId(TRequest request)
    {
        var tipo = typeof(TRequest);

        // 1. Probar propiedad 'EjecutadoPor' (usada en Seguridad, Contabilidad, etc.)
        var propEjecutado = tipo.GetProperty("EjecutadoPor");
        if (propEjecutado is not null && propEjecutado.GetValue(request) is string ejecutadoPor && !string.IsNullOrWhiteSpace(ejecutadoPor))
            return ejecutadoPor.Trim();

        // 2. Probar propiedad 'UsuarioId' (cuando es string con el identificador del operador)
        var propUsuario = tipo.GetProperty("UsuarioId");
        if (propUsuario is not null && propUsuario.GetValue(request) is string usuario && !string.IsNullOrWhiteSpace(usuario))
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
        if (response is null)
            return (true, null);

        var tipo = response.GetType();
        if (tipo.IsGenericType && tipo.GetGenericTypeDefinition() == typeof(Resultado<>))
        {
            var propExitoso = tipo.GetProperty(nameof(Resultado<object>.EsExitoso));
            var esExitoso = (bool)(propExitoso?.GetValue(response) ?? true);

            if (!esExitoso)
            {
                var propErrores = tipo.GetProperty(nameof(Resultado<object>.Errores));
                if (propErrores?.GetValue(response) is IReadOnlyList<DomainError> errores && errores.Count > 0)
                {
                    return (false, string.Join("; ", errores.Select(e => e.Mensaje)));
                }
                return (false, "Operación no exitosa");
            }

            return (true, null);
        }

        return (true, null);
    }
}
