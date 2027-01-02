using System.Net.Http;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Pruebas.CajaOperativa;

[Trait("Categoria", "Escritorio")]
public sealed class CajaFase6Pruebas
{
    [Fact]
    public void CuentaDelPadronConservaNumeroYReferenciaSinEjecutarOperacion()
    {
        using var transporte = new HttpClientHandler();
        using var canal = new CanalServicio(transporte);
        using var modelo = new PantallaOperacionesAhorroViewModel(canal);
        var id = Guid.CreateVersion7().ToString("D");

        modelo.AplicarCuentaDesdePadron(id, "001234");

        Assert.Equal("001234", modelo.CuentaDeposito);
        Assert.Equal("001234", modelo.CuentaRetiro);
        Assert.Equal("001234", modelo.CuentaOrigen);
        Assert.Equal(id, canal.Operativo.UltimaCuentaAhorroId);
        Assert.Empty(modelo.ResumenCuentaDeposito);
    }

    [Fact]
    public void CobrosConservaBusquedaRecibidaDesdeListado()
    {
        using var transporte = new HttpClientHandler();
        using var canal = new CanalServicio(transporte);
        using var modelo = new PantallaCobrosVentanillaViewModel(canal);

        modelo.AplicarOperacionCredito("OP-123");

        Assert.Equal(0, modelo.IndicePestana);
        Assert.Equal("OP-123", modelo.BusquedaCredito);
        Assert.Equal("OP-123", modelo.BuscadorCredito.Texto);
    }
}
