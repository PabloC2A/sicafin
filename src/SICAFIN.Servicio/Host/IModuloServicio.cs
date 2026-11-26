namespace SICAFIN.Servicio.Host;

/// <summary>
/// Contrato de registro modular para descubrir e incorporar módulos gRPC sin modificar
/// <c>Program.cs</c> ni <c>RegistroServicios.cs</c> (U-01 CA-11).
/// </summary>
public interface IModuloServicio
{
    /// <summary>Registra los servicios de aplicación, persistencia o dominio propios del módulo.</summary>
    void RegistrarServicios(IServiceCollection servicios, IConfiguration configuracion);

    /// <summary>Mapea los servicios gRPC del módulo sobre el constructor de endpoints.</summary>
    void MapearEndpoints(IEndpointRouteBuilder endpoints);
}
