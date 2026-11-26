using System.Net.Http;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using SICAFIN.Escritorio;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Integracion")]
[Trait("Historia", "U-01")]
public sealed class NavegacionPruebas
{
    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public async Task CatalogoPantallas_DescubrePantallasYMainWindowMuestraLaSeleccionada()
    {
        using var composicion = new Composicion(
            manejadorHttp: new SocketsHttpHandler(),
            ensambladosAdicionales: typeof(NavegacionPruebas).Assembly);
        var pantalla = composicion.Catalogo.Pantallas.OfType<ComposicionPruebas.PantallaPruebaComposicion>().Single();

        composicion.ModeloPrincipal.AbrirPantallaCommand.Execute(pantalla);
        Assert.Same(pantalla, composicion.ModeloPrincipal.PantallaActiva);

        var contenido = await SesionAvalonia.Ejecutar(() =>
        {
            var ventana = composicion.CrearVentanaPrincipal();
            ventana.Show();
            var control = ventana.GetLogicalDescendants().OfType<ContentControl>().Last();
            var activa = control.Content;
            ventana.Close();
            return activa;
        });

        Assert.Same(pantalla, contenido);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-12")]
    public void CatalogoPantallas_InyectaCanalServicioEnPantallasConConstructor()
    {
        using var canal = new CanalServicio(manejadorHttp: new SocketsHttpHandler());
        var catalogo = new CatalogoPantallas(canal, typeof(NavegacionPruebas).Assembly);
        var pantalla = catalogo.Pantallas.OfType<ComposicionPruebas.PantallaPruebaComposicion>().Single();

        Assert.Same(canal, pantalla.Canal);
    }
}
