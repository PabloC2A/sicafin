using System.Reflection;
using MediatR;
using Microsoft.Extensions.Logging;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Domain.Common;

namespace SICAFIN.Application.Common.Behaviors;

/// <summary>
/// Pipeline behavior de MediatR que aplica el RBAC (matriz de permisos) antes de
/// validar o ejecutar el caso de uso:
/// 1. <see cref="PermitirAnonimoAttribute"/> pasa sin sesión (solo autenticación).
/// 2. Sin sesión iniciada, se rechaza.
/// 3. <see cref="RequierePermisoAttribute"/> exige el permiso en la sesión.
/// 4. Anti-suplantación: si el request declara el actor (<c>UsuarioId</c>/<c>EjecutadoPor</c>
///    de tipo string), debe coincidir con el usuario de la sesión.
/// El rechazo se devuelve como <see cref="Resultado{T}"/> fallido (código FORBIDDEN).
/// </summary>
public sealed class AutorizacionBehavior<TRequest, TResponse>(
    IUsuarioActual usuarioActual,
    ILogger<AutorizacionBehavior<TRequest, TResponse>> logger,
    IValidacionSesionActual? validacionSesion = null,
    ContextoAutorizacionDeEscritura? contextoEscritura = null)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private static readonly string NombreRequest = typeof(TRequest).Name;

    private static readonly bool EsAnonimo =
        typeof(TRequest).IsDefined(typeof(PermitirAnonimoAttribute), inherit: false);

    private static readonly string? PermisoRequerido =
        typeof(TRequest).GetCustomAttribute<RequierePermisoAttribute>(inherit: false)?.Permiso;

    private static readonly PropertyInfo? PropActor = BuscarPropiedadActor();
    private static readonly bool EsComando = typeof(TRequest).GetInterfaces().Any(i =>
        i == typeof(IComando) || (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IComando<>)));

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        if (EsAnonimo)
            return await next(cancellationToken);

        var version = validacionSesion?.Version;
        var error = Evaluar(request);
        if (error is null && version is { } esperada && validacionSesion is not null)
        {
            if (!await validacionSesion.SigueVigenteAsync(esperada, cancellationToken))
                error = DomainError.Forbidden("La sesión perdió vigencia. Inicie sesión nuevamente.");
            else if (EsComando && contextoEscritura is not null)
            {
                var autorizacion = validacionSesion.CapturarEscritura(esperada);
                if (autorizacion is not null)
                    return await contextoEscritura.EjecutarAsync(autorizacion, () => next(cancellationToken));
                error = DomainError.Forbidden("La sesión perdió vigencia. Inicie sesión nuevamente.");
            }
        }
        if (error is null)
            return await next(cancellationToken);

        Log.AccesoDenegado(logger, NombreRequest, usuarioActual.Codigo, error.Mensaje);

        if (ResultFactory<TResponse>.EsResultado)
            return ResultFactory<TResponse>.CrearFallido([error]);

        throw new UnauthorizedAccessException(error.Mensaje);
    }

    private DomainError? Evaluar(TRequest request)
    {
        if (!usuarioActual.Autenticado)
            return DomainError.Forbidden("Debe iniciar sesión para realizar esta operación.");

        if (PermisoRequerido is not null && !usuarioActual.Tiene(PermisoRequerido))
            return DomainError.Forbidden($"No tiene el permiso '{PermisoRequerido}' requerido para esta operación.");

        if (PropActor?.GetValue(request) is string actor
            && !string.IsNullOrWhiteSpace(actor)
            && !string.Equals(actor.Trim(), usuarioActual.Codigo, StringComparison.OrdinalIgnoreCase))
        {
            return DomainError.Forbidden("El usuario de la operación no coincide con la sesión activa.");
        }

        return null;
    }

    private static PropertyInfo? BuscarPropiedadActor()
    {
        foreach (var nombre in (ReadOnlySpan<string>)["EjecutadoPor", "UsuarioId"])
        {
            var prop = typeof(TRequest).GetProperty(nombre);
            if (prop?.PropertyType == typeof(string))
                return prop;
        }

        return null;
    }

    private static class Log
    {
        private static readonly Action<ILogger, string, string, string, Exception?> _accesoDenegado =
            LoggerMessage.Define<string, string, string>(
                LogLevel.Warning,
                new EventId(20, nameof(AccesoDenegado)),
                "Acceso denegado a {Request} para usuario '{UsuarioId}': {Motivo}");

        public static void AccesoDenegado(ILogger logger, string request, string usuarioId, string motivo) =>
            _accesoDenegado(logger, request, usuarioId, motivo, null);
    }
}
