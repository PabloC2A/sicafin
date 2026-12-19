using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class ProductosCanalesPresentacionPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task CatalogoPaginadoConDatosSeRenderiza(double ancho) =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaProductosCreditoViewModel(canal);
                modelo.PaginasProductos.RefrescarFuente(Enumerable.Range(1, 9).Select(i =>
                    new PantallaProductosCreditoViewModel.FilaProducto($"id-{i}", $"00{i}",
                        $"Crédito de nombre descriptivo {i}", "Francés", "14,50 %",
                        "$ 100,00 – $ 50.000,00", i == 9 ? "Retirado" : "Activo", $"segmento-{i}")));
                return (modelo, new PantallaProductosCredito { DataContext = modelo });
            },
            vista =>
            {
                vista.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                var modelo = Assert.IsType<PantallaProductosCreditoViewModel>(vista.DataContext);
                Assert.Equal(8, modelo.PaginasProductos.Elementos.Count);
                Assert.Contains(vista.GetVisualDescendants().OfType<TextBlock>(),
                    texto => texto.Text == "PRODUCTO" && texto.Bounds.Width > 0);
                modelo.PaginasProductos.PaginaSiguienteCommand.Execute(null);
                var retirado = Assert.Single(modelo.PaginasProductos.Elementos);
                modelo.GestionarProductoCommand.Execute(retirado);
                Assert.Equal("id-9", modelo.ProductoGestionId);
                Assert.False(modelo.PermiteActivarSeleccion);
                Assert.False(modelo.PermiteSuspenderSeleccion);
                Assert.False(modelo.PermiteRetirarSeleccion);
            }, ancho);

    [Fact]
    public Task CambiarBusquedaInvalidaSocioYResultado() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaCanalesPagoViewModel(canal)
                {
                    IdentificacionSocioBusqueda = "1234567890",
                    SocioId = "socio-interno"
                };
                return (modelo, new PantallaCanalesPago { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaCanalesPagoViewModel>(vista.DataContext);
                modelo.IdentificacionSocioBusqueda = "0987654321";
                Assert.Empty(modelo.SocioId);
                Assert.Contains("Sin socio", modelo.ResumenSocio);
            });

    [Fact]
    public Task OpcionesLegiblesConservanCodigosRpc() =>
        AsistentePresentacionAvalonia.EnVentanaAsync(
            canal =>
            {
                var modelo = new PantallaProductosCreditoViewModel(canal);
                return (modelo, new PantallaProductosCredito { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaProductosCreditoViewModel>(vista.DataContext);
                modelo.MetodoSeleccionado = modelo.MetodosAmortizacion[1];
                modelo.RiesgoSeleccionado = modelo.NivelesRiesgo[2];
                Assert.Equal("Alemán", modelo.MetodoSeleccionado!.Etiqueta);
                Assert.Equal("ALEMAN", modelo.Metodo);
                Assert.Equal("ALTO", modelo.NivelRiesgo);
            });
}
