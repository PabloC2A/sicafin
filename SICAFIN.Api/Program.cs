namespace SICAFIN.Api;

internal static class EntradaApi
{
    public static async Task Main(string[] args)
    {
        await using var app = HostCaja.Crear(args);
        await HostCaja.InicializarAsync(app);
        await app.RunAsync();
    }
}
