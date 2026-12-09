using System.Net.Http;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Escritorio.Controles.Formularios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Servicios;
using SICAFIN.Pruebas.Comun;

namespace SICAFIN.Pruebas.Regulacion;

[Trait("Categoria", "Escritorio")]
public sealed class GobiernoNormativaRiesgoPresentacionPruebas
{
    [Fact]
    public Task ResolucionIdentificaElSelectorDeSesionRegistrada() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaAdoptarResolucionViewModel(canal);
            var vista = new PantallaAdoptarResolucion { DataContext = modelo };

            EnVentana(vista, () =>
            {
                var selector = Assert.IsType<ComboBox>(vista.FindControl<ComboBox>("SelectorSesionesRegistradas"));
                var etiqueta = Assert.IsType<TextBlock>(AutomationProperties.GetLabeledBy(selector));
                Assert.Equal("Sesión registrada", etiqueta.Text);
                Assert.True(etiqueta.IsEffectivelyVisible);
            });
            return Task.CompletedTask;
        });

    [Fact]
    public Task ManualConFechaIngresadaConservaLaEtiquetaYElNombreAccesible() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaManualCreditoViewModel(canal);
            modelo.FechaReferencia = "2026-12-01";
            var vista = new PantallaManualCredito { DataContext = modelo };

            EnVentana(vista, () =>
            {
                var fecha = Assert.Single(vista.GetVisualDescendants().OfType<CampoBusqueda>());
                var entrada = Assert.IsType<TextBox>(fecha.FindControl<TextBox>("EntradaBusqueda"));
                Assert.Equal("01/12/2026", entrada.Text);
                var etiqueta = Assert.Single(vista.GetVisualDescendants().OfType<TextBlock>(),
                    texto => texto.IsEffectivelyVisible && texto.Classes.Contains("etiqueta-campo")
                        && texto.Text == "Fecha de referencia (DD/MM/AAAA, opcional)");
                Assert.Equal(etiqueta.Text, AutomationProperties.GetName(entrada));
            });
            return Task.CompletedTask;
        });

    [Fact]
    public Task CastigoExplicaLosDatosNecesariosSinMostrarElCodigoInterno() =>
        SesionAvalonia.EjecutarAsync(() =>
        {
            using var transporte = new HttpClientHandler();
            using var canal = new CanalServicio(transporte);
            using var modelo = new PantallaCastigoCreditoViewModel(canal);
            var vista = new PantallaCastigoCredito { DataContext = modelo };

            EnVentana(vista, () =>
            {
                var textos = vista.GetVisualDescendants().OfType<TextBlock>().Where(texto => texto.IsEffectivelyVisible).ToArray();
                Assert.Contains(textos,
                    texto => texto.Text == "Ingresa el UUID del crédito en categoría E y el UUID de la resolución aprobada. Esta pantalla no lista los créditos elegibles.");
                Assert.DoesNotContain(textos, texto => texto.Text?.Contains("D7 aún no expone", StringComparison.Ordinal) == true);
            });
            return Task.CompletedTask;
        });

    private static void EnVentana(UserControl vista, Action verificar)
    {
        var ventana = new Window { Content = vista, Width = 1200, Height = 760 };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            verificar();
        }
        finally
        {
            ventana.Close();
        }
    }
}
