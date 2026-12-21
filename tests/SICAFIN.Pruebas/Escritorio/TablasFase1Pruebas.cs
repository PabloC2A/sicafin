using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Tablas;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Escritorio;

public sealed class TablasFase1Pruebas
{
    [Fact]
    public Task Tabla_MuestraLaPaginaCompletaYDelegaElDesplazamientoVertical() =>
        SesionAvalonia.Ejecutar(() =>
        {
            var paginador = new PaginadorLista<int>();
            paginador.EstablecerFuente(Enumerable.Range(1, 9));
            var filas = new ListBox { Classes = { "tabla-virtualizada" }, ItemsSource = paginador.Elementos };
            var tabla = new TablaEstandar
            {
                Encabezado = new TextBlock { Text = "Registros" },
                Filas = filas,
                AnchoMinimoContenido = 700,
            };
            var pagina = new ScrollViewer { Content = tabla };
            var ventana = new Window { Content = pagina, Width = 360, Height = 150 };

            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();
                ventana.UpdateLayout();

                ScrollViewer visorTabla = Assert.IsType<ScrollViewer>(tabla.FindControl<ScrollViewer>("VisorTabla"));
                ScrollViewer visorFilas = Assert.Single(filas.GetVisualDescendants().OfType<ScrollViewer>());
                Assert.Equal(ScrollBarVisibility.Auto, visorTabla.HorizontalScrollBarVisibility);
                Assert.Equal(ScrollBarVisibility.Disabled, visorTabla.VerticalScrollBarVisibility);
                Assert.Equal(ScrollBarVisibility.Disabled, visorFilas.VerticalScrollBarVisibility);
                Assert.Equal(8, filas.Items.Count);
                Assert.True(pagina.Extent.Height > pagina.Viewport.Height);
                pagina.Offset = new Vector(0, pagina.Extent.Height - pagina.Viewport.Height);
                ventana.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                Assert.Contains(filas.GetRealizedContainers(), contenedor => contenedor is ListBoxItem { Content: 8 });
                Assert.Equal(default, visorFilas.Offset);

                paginador.PaginaActual = 2;
                filas.ItemsSource = paginador.Elementos;
                ventana.UpdateLayout();

                Assert.Equal(9, Assert.Single(filas.Items));
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });
}
