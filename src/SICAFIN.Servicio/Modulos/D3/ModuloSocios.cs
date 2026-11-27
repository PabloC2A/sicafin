using SICAFIN.Aplicacion.D3;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Infraestructura.Datos.Repositorios.PersonasSociosYOrganos;
using SICAFIN.Infraestructura.Datos.Repositorios.TiposCompartidos;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D3;

/// <summary>
/// Registro modular de dependencias y endpoint gRPC para D3 Socios (<c>SCRUM-40</c>, descubierto
/// automáticamente por <see cref="RegistroServicios"/>).
/// </summary>
public sealed class ModuloSocios : IModuloServicio
{
    /// <inheritdoc />
    public void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion)
    {
        ArgumentNullException.ThrowIfNull(servicios);
        ArgumentNullException.ThrowIfNull(configuracion);

        servicios.AddScoped<IArchivoDigitalRepositorio, ArchivoDigitalRepositorio>();
        servicios.AddScoped<IConsentimientoDatosRepositorio, ConsentimientoDatosRepositorio>();
        servicios.AddScoped<IPersonaRepositorio, PersonaRepositorio>();
        servicios.AddScoped<ServicioRegistrarConsentimientoDeDatos>();
    }

    /// <inheritdoc />
    public void MapearEndpoints(IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        endpoints.MapGrpcService<SociosGrpc>()
            .RequireRateLimiting(ServidorGrpc.PoliticaTasaCriticos);
    }
}
