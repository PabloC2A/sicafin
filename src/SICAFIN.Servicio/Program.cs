using System.Reflection;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Repositorios.Contabilidad;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio;

/// <summary>
/// Arranque de <c>SICAFIN.Servicio</c>: host genérico con gRPC que corre como servicio de Windows
/// . Es el único proceso que abre la base de la caja.
/// </summary>
public static class Program
{
    /// <summary>Nombre con el que se registra el servicio de Windows.</summary>
    public const string NombreServicio = "SICAFIN";

    /// <summary>Punto de entrada del ejecutable.</summary>
    public static async Task<int> Main(string[] args)
    {
        var (ejecutado, codigoSalida) = await HerramientasConsola.IntentarEjecutarAsync(args).ConfigureAwait(false);
        if (ejecutado)
        {
            return codigoSalida;
        }

        await using var aplicacion = CrearAplicacion(args);
        await aplicacion.RunAsync().ConfigureAwait(false);
        return 0;
    }

    /// <summary>
    /// Construye el host sin iniciarlo. El servicio escucha solo en los puntos de conexión de
    /// <c>Kestrel:Endpoints</c>, cada uno con su <c>Url</c>: sin ellos no arranca, y rechaza
    /// <c>--urls</c> y <c>ASPNETCORE_URLS</c>, para que nunca abra un puerto que no esté en la
    /// configuración.
    /// </summary>
    public static WebApplication CrearAplicacion(string[] args) => CrearAplicacion(args, []);

    /// <summary>
    /// Construye el host descubriendo además módulos <see cref="IModuloServicio"/> en
    /// <paramref name="ensambladosAdicionales"/>.
    /// </summary>
    public static WebApplication CrearAplicacion(string[] args, params Assembly[] ensambladosAdicionales) =>
        CrearAplicacion(args, out _, ensambladosAdicionales);

    internal static WebApplication CrearAplicacion(
        string[] args,
        out CertificadosTls? certificadosTls,
        params Assembly[] ensambladosAdicionales)
    {
        certificadosTls = null;
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        RutasOperativas.RegistrarConfiguracionExterna(builder.Configuration, builder.Environment);

        ValidarPuntosDeConexion(builder.Configuration);
        ConsultasContables.ValidarConsultasPublicadas();

        builder.Host.UseWindowsService(opciones => opciones.ServiceName = NombreServicio);
        WebApplication? aplicacion = null;
        try
        {
            var certificadoTls = ServidorGrpc.Configurar(builder, out certificadosTls);
            var modulos = RegistroServicios.Registrar(builder.Services, builder.Configuration, ensambladosAdicionales);

            aplicacion = builder.Build();

            // Resolverlo deja al contenedor como responsable de liberar los certificados con el host.
            _ = aplicacion.Services.GetService<CertificadosTls>();

            var loggerCertificado = aplicacion.Services.GetRequiredService<ILoggerFactory>().CreateLogger("SICAFIN.Servicio.Host.ServidorGrpc");
            ServidorGrpc.VerificarVencimientoCertificado(certificadoTls, loggerCertificado, aplicacion.Services.GetRequiredService<TimeProvider>());

            // Verifica cifrado e integridad de la base al arrancar, antes de abrir el puerto de escucha.
            if (!string.IsNullOrWhiteSpace(builder.Configuration["Datos:RutaBase"]))
            {
                _ = aplicacion.Services.GetRequiredService<FabricaConexiones>();
            }

            aplicacion.UseRateLimiter();
            RegistroServicios.Mapear(aplicacion, modulos);
            return aplicacion;
        }
        catch
        {
            try
            {
                if (aplicacion is not null)
                {
                    aplicacion.DisposeAsync().AsTask().GetAwaiter().GetResult();
                }
            }
            finally
            {
                certificadosTls?.Dispose();
            }

            throw;
        }
    }

    private static void ValidarPuntosDeConexion(ConfigurationManager configuracion)
    {
        if (!string.IsNullOrWhiteSpace(configuracion[WebHostDefaults.ServerUrlsKey])
            || !string.IsNullOrWhiteSpace(configuracion[WebHostDefaults.HttpPortsKey])
            || !string.IsNullOrWhiteSpace(configuracion[WebHostDefaults.HttpsPortsKey]))
        {
            throw new InvalidOperationException(
                "SICAFIN.Servicio no acepta direcciones por --urls, ASPNETCORE_URLS ni puertos sueltos; " +
                "declárelas en Kestrel:Endpoints de appsettings.json.");
        }

        var puntos = configuracion.GetSection("Kestrel:Endpoints").GetChildren().ToArray();
        if (puntos.Length == 0)
        {
            throw new InvalidOperationException(
                "SICAFIN.Servicio no tiene puntos de conexión configurados en Kestrel:Endpoints; " +
                "configure la dirección y el certificado en appsettings.json antes de iniciar el servicio.");
        }

        var sinUrl = puntos.Where(p => string.IsNullOrWhiteSpace(p["Url"])).Select(p => p.Key).ToArray();
        if (sinUrl.Length > 0)
        {
            throw new InvalidOperationException(
                "Los puntos de conexión de Kestrel:Endpoints deben tener Url: " + string.Join(", ", sinUrl) + ".");
        }

        var tieneBaseConfigurada = !string.IsNullOrWhiteSpace(configuracion["Datos:RutaBase"]);
        var uris = new Uri[puntos.Length];
        for (var i = 0; i < puntos.Length; i++)
        {
            var punto = puntos[i];
            if (!Uri.TryCreate(punto["Url"]!, UriKind.Absolute, out var uri))
            {
                throw new InvalidOperationException($"El punto de conexión '{punto.Key}' no tiene una Url válida.");
            }

            uris[i] = uri;
        }

        var esModoHumoSinBase = !tieneBaseConfigurada
            && uris.All(uri => uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback && uri.Port == 0);

        if (esModoHumoSinBase)
        {
            return;
        }

        for (var i = 0; i < puntos.Length; i++)
        {
            if (uris[i].Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException(
                    $"El punto de conexión '{puntos[i].Key}' debe usar HTTPS/TLS.");
            }
        }

        if (!tieneBaseConfigurada)
        {
            throw new InvalidOperationException(
                "Falta configurar Datos:RutaBase para iniciar SICAFIN.Servicio fuera del modo de humo.");
        }
    }
}
