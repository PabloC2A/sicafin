using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros;

namespace SICAFIN.Application;

/// <summary>
/// Registro de los servicios internos de la aplicación (los que comparten varios casos de uso y no son un manejador).
/// Los manejadores, validadores y behaviors los registra MediatR y FluentValidation al escanear el ensamblado.
/// </summary>
public static class ServiciosAplicacion
{
    public static IServiceCollection AgregarAplicacion(this IServiceCollection services)
    {
        services.AddScoped<SolicitudDeCuentaAhorro>();
        services.AddScoped<ActivacionDeCuentaAhorro>();
        return services;
    }
}
