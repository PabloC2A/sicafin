using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Contabilidad;

[Trait("Categoria", "Escritorio")]
public sealed class NominaVisualPruebas
{
    [Theory]
    [InlineData(620)]
    [InlineData(1080)]
    [InlineData(1560)]
    public Task RolPobladoEnTresAnchos(int ancho) => SesionAvalonia.EjecutarAsync(() =>
    {
        using var canal = new CanalServicio(new HttpClientHandler());
        using var modelo = new PantallaNominaViewModel(canal);
        modelo.CambiarUsuario(Guid.CreateVersion7());
        Assert.False(modelo.PuedeOperarNomina);
        modelo.AplicarSesion(new ConstructorSesionEscritorio()
            .ConCapacidades(SICAFIN.Contratos.Comun.CatalogoPermisos.LiquidarRolDePagos)
            .ConstruirContextoSesion());
        Assert.True(modelo.PuedeOperarNomina);
        modelo.AjustesManuales.Add(new(Guid.CreateVersion7().ToString(), Guid.CreateVersion7().ToString(), 123456789, "$ 1.234.567,89"));
        modelo.PaginadorRolesSesion.RefrescarFuente([
            new(Guid.CreateVersion7().ToString("D"), "2026-11", "LIQUIDADO", "$ 1.234.567,89", "$ 100.000,00", "$ 1.134.567,89"),
        ]);
        modelo.PaginadorDetalles.RefrescarFuente([
            new("Ref. 12345678", "SUELDO_BASE", "Ingreso", "$ 1.234.567,89", "$ 1.234.567,89"),
        ]);
        var vista = new PantallaNomina { DataContext = modelo };
        AsistentePresentacionAvalonia.EnVentana(vista, () =>
        {
            var tablas = vista.GetVisualDescendants().OfType<TablaEstandar>().Where(t => t.IsEffectivelyVisible).ToArray();
            Assert.Equal(2, tablas.Length);
            foreach (var tabla in tablas)
            {
                Assert.True(tabla.Bounds.Width > 0 && tabla.Bounds.Width <= ancho);
                Assert.True(tabla.AnchoContenido >= tabla.AnchoMinimoContenido);
                Assert.Single(tabla.GetVisualDescendants().OfType<ListBox>().Single().Items);
            }
            Dispatcher.UIThread.RunJobs();
        }, ancho, 900);

        var drawer = new PanelLiquidarRolPagos { DataContext = new FormularioLiquidarRolPagos(modelo) };
        AsistentePresentacionAvalonia.EnVentana(drawer, () =>
        {
            var tablaAjustes = Assert.IsType<TablaEstandar>(drawer.FindControl<TablaEstandar>("TablaAjustesNomina"));
            Assert.True(tablaAjustes.IsEffectivelyVisible);
            Assert.Single(tablaAjustes.GetVisualDescendants().OfType<ListBox>().Single().Items);
            Dispatcher.UIThread.RunJobs();
        }, ancho, 900);
        return Task.CompletedTask;
    });
}
