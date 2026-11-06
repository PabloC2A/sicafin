using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SICAFIN.Desktop.ViewModels.Seguridad;
using SICAFIN.Desktop.Views.Seguridad;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class LoginBrandVisibilityTests
{
    private static readonly string[] Modulos = ["Socios", "Ahorros", "Créditos", "Contabilidad"];
    [Theory]
    [InlineData(1920, 1080)]
    [InlineData(1280, 900)]
    [InlineData(1280, 720)]
    [InlineData(1024, 700)]
    [InlineData(899, 700)]
    [InlineData(479, 780)]
    public void Login_MuestraLaMarcaYLosCuatroModulos_TambienEnVentanaEstrecha(int ancho, int alto)
        => HeadlessAvalonia.Ejecutar(() =>
        {
            var view = new LoginView { DataContext = new LoginViewModel() };
            var window = new Window { Width = ancho, Height = alto, Content = view };
            try
            {
                window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var brand = view.FindControl<Border>("BrandPanel")!;
                Assert.True(brand.IsVisible);
                var logo = view.FindControl<Image>("LoginBrandLogo")!;
                Assert.NotNull(view.FindControl<Avalonia.Controls.Shapes.Path>("LojaBackground")!.Fill);
                Assert.NotNull(logo.Source);
                var inicio = logo.TranslatePoint(default, view)!.Value;
                var fin = logo.TranslatePoint(new Point(logo.Bounds.Width, logo.Bounds.Height), view)!.Value;
                Assert.True(inicio.X >= 0 && inicio.Y >= 0);
                Assert.True(fin.X <= view.Bounds.Width && fin.Y <= view.Bounds.Height);
                foreach (var nombre in Modulos)
                {
                    var modulo = brand.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Text == nombre);
                    Assert.True(modulo.IsVisible);
                    var posicion = modulo.TranslatePoint(default, view)!.Value;
                    Assert.InRange(posicion.Y, 0, view.Bounds.Height);
                }
                if (ancho >= 900)
                {
                    var presentation = view.FindControl<Viewbox>("BrandPresentation")!;
                    var right = presentation.TranslatePoint(new Point(presentation.Bounds.Width, 0), brand)!.Value.X;
                    Assert.True(right <= brand.Bounds.Width * 0.82, "La marca invade el separador curvo.");
                }
                if (ancho < 900)
                {
                    var scroll = view.FindControl<ScrollViewer>("LoginPageScroll")!;
                    scroll.Offset = new Vector(0, Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height));
                    Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                    var entrar = view.GetVisualDescendants().OfType<Button>().Single(b =>
                        Avalonia.Automation.AutomationProperties.GetName(b) == "Entrar al sistema");
                    var posicion = entrar.TranslatePoint(default, view)!.Value;
                    Assert.InRange(posicion.Y, 0, view.Bounds.Height - entrar.Bounds.Height);
                }
            }
            finally { window.Close(); }
        });
}
