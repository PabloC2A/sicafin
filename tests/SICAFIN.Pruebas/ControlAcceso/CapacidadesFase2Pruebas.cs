using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.ControlAcceso;

public sealed class CapacidadesFase2Pruebas
{
    [Fact]
    public Task CatalogoCerrado_IdentidadVisibleSinEditores() =>
        SesionAvalonia.Ejecutar(() =>
        {
            using var canal = new CanalServicio(new System.Net.Http.SocketsHttpHandler());
            using var modelo = new PantallaCapacidadesInstitucionalesViewModel(canal)
            {
                CodigoSeleccionado = "CAP-CON",
                NombreSeleccionado = "Control institucional",
                CategoriaSeleccionada = "CONTROL_INTERNO",
            };
            var vista = new DialogoCapacidadInstitucional { DataContext = new FormularioCapacidadInstitucional(modelo) };
            var ventana = new Window { Content = vista, Width = 720, Height = 620 };
            try
            {
                ventana.Show();
                Dispatcher.UIThread.RunJobs();

                Border resumen = Assert.IsType<Border>(vista.FindControl<Border>("ResumenIdentidadCapacidad"));
                IEnumerable<string?> textos = resumen.GetVisualDescendants().OfType<TextBlock>().Select(bloque => bloque.Text);
                Assert.Contains("CAP-CON", textos);
                Assert.Contains("Control institucional", textos);
                Assert.Contains("Control interno", textos);
                Assert.Empty(resumen.GetVisualDescendants().OfType<TextBox>());
                Assert.Equal(2, vista.GetVisualDescendants().OfType<ComboBox>().Count());
                return true;
            }
            finally
            {
                ventana.Close();
            }
        });
}
