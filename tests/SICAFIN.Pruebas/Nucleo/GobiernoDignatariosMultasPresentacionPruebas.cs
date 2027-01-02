using Avalonia.Controls;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Nucleo;

[Trait("Categoria", "Escritorio")]
public sealed class GobiernoDignatariosMultasPresentacionPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task Multas_ConSociosPermiteQuitarUnaFilaSinAlterarLasDemas(double ancho) =>
        AsistentePresentacionAvalonia.EnVentanaAsync<PantallaMultasSocios>(
            canal =>
            {
                var modelo = new PantallaMultasSociosViewModel(canal)
                {
                    SociosIdsTexto = "11111111-1111-1111-1111-111111111111, 22222222-2222-2222-2222-222222222222",
                    MontoBaseTexto = "15.00"
                };
                return (modelo, new PantallaMultasSocios { DataContext = modelo });
            },
            vista =>
            {
                var modelo = Assert.IsType<PantallaMultasSociosViewModel>(vista.DataContext);
                Assert.Equal(2, modelo.SociosSeleccionados.Count);
                Assert.InRange(vista.Bounds.Width, 1, ancho);
                var quitar = Assert.Single(vista.GetVisualDescendants().OfType<Button>(), b => Equals(b.Content, "Quitar") && ReferenceEquals(b.CommandParameter, modelo.SociosSeleccionados[0]));
                Assert.True(quitar.IsEffectivelyVisible);
                Assert.InRange(quitar.Bounds.Width, 1, ancho);
                Assert.NotNull(quitar.Command);
                quitar.Command.Execute(quitar.CommandParameter);
                Assert.Single(modelo.SociosSeleccionados);
                Assert.Equal("22222222-2222-2222-2222-222222222222", modelo.SociosIdsTexto);
            }, ancho);
}
