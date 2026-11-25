namespace SICAFIN.Servicio;

/// <summary>
/// Arranque de <c>SICAFIN.Servicio</c>: host genérico con gRPC que corre como servicio de Windows
/// (ADR-032, ADR-037). Es el único proceso que abre la base de la caja.
/// </summary>
public static class Program
{
    /// <summary>Nombre con el que se registra el servicio de Windows.</summary>
    public const string NombreServicio = "SICAFIN";

    /// <summary>Punto de entrada del ejecutable.</summary>
    public static async Task Main(string[] args)
    {
        await using var aplicacion = CrearAplicacion(args);
        await aplicacion.RunAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Construye el host sin iniciarlo. El servicio escucha solo en los puntos de conexión de
    /// <c>Kestrel:Endpoints</c>, cada uno con su <c>Url</c>: sin ellos no arranca, y rechaza
    /// <c>--urls</c> y <c>ASPNETCORE_URLS</c>, para que nunca abra un puerto que no esté en la
    /// configuración (U-00 CA-6). U-01 agrega TLS en el puerto 5443.
    /// </summary>
    public static WebApplication CrearAplicacion(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory,
        });

        ValidarPuntosDeConexion(builder.Configuration);

        builder.Host.UseWindowsService(opciones => opciones.ServiceName = NombreServicio);
        builder.Services.AddGrpc();

        return builder.Build();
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
    }
}
