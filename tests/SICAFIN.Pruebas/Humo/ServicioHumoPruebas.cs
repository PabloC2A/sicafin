using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Servicio;

namespace SICAFIN.Pruebas.Humo;

[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class ServicioHumoPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void Servicio_Carga() => Ensamblados.CargarYVerificar("SICAFIN.Servicio");

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public async Task Servicio_ArrancaSoloEnElPuntoDeConexionConfigurado()
    {
        await using var aplicacion = Program.CrearAplicacion(
        [
            "--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0",
            "--Kestrel:Endpoints:Prueba:Protocols=Http2",
        ]);

        await aplicacion.StartAsync(TestContext.Current.CancellationToken);
        try
        {
            var direcciones = aplicacion.Services.GetRequiredService<IServer>()
                .Features.GetRequiredFeature<IServerAddressesFeature>().Addresses;

            var direccion = Assert.Single(direcciones);
            Assert.StartsWith("http://127.0.0.1:", direccion, StringComparison.Ordinal);
        }
        finally
        {
            await aplicacion.StopAsync(TestContext.Current.CancellationToken);
        }
    }

    [Theory]
    [InlineData("--urls=http://127.0.0.1:0")]
    [InlineData("--http_ports=5000")]
    [Trait("Criterio", "U-00/CA-6")]
    public void Servicio_ConDireccionesFueraDeKestrelEndpoints_NoArranca(string argumento)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Program.CrearAplicacion(
        [
            "--Kestrel:Endpoints:Prueba:Url=http://127.0.0.1:0",
            argumento,
        ]));

        Assert.Contains("Kestrel:Endpoints", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Servicio_ConPuntoDeConexionSinUrl_NoArranca()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Program.CrearAplicacion(["--Kestrel:Endpoints:Prueba:Protocols=Http2"]));

        Assert.Contains("Prueba", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    [Trait("Criterio", "U-00/CA-6")]
    public void Servicio_SinPuntosDeConexion_NoArranca()
    {
        var error = Assert.Throws<InvalidOperationException>(() => Program.CrearAplicacion([]));

        Assert.Contains("Kestrel:Endpoints", error.Message, StringComparison.Ordinal);
    }
}
