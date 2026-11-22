using System.Text.Json;

namespace SICAFIN.Desktop.RemoteCaja;

internal sealed record ConfiguracionPuesto(Uri Direccion, string? CertificadoCa)
{
    private sealed record ArchivoPuesto(string? Api, string? CaPem);

    private static readonly Lazy<ConfiguracionPuesto?> _actual = new(Leer);
    public static ConfiguracionPuesto? Actual => _actual.Value;

    private static ConfiguracionPuesto? Leer()
    {
        var api = Environment.GetEnvironmentVariable("SICAFIN_CAJA_API");
        var ca = Environment.GetEnvironmentVariable("SICAFIN_CAJA_CA");
        if (api is null)
        {
            var ruta = Path.Combine(AppContext.BaseDirectory, "caja-remota.json");
            if (!File.Exists(ruta)) return null;

            var contenido = JsonSerializer.Deserialize<ArchivoPuesto>(File.ReadAllText(ruta), JsonSerializerOptions.Web);
            api = contenido?.Api;
            ca ??= contenido?.CaPem;
        }

        if (!Uri.TryCreate(api, UriKind.Absolute, out var direccion) || direccion.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Configure una dirección HTTPS válida para la ventanilla remota.");
        return new ConfiguracionPuesto(direccion, ca);
    }
}
