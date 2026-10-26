using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using SICAFIN.Desktop.Controls.Dialogs;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class DrawerSurfaceTests
{
    [Theory]
    [InlineData(420, 600)]
    [InlineData(1024, 768)]
    [InlineData(1618, 900)]
    public void Panel_SeMantieneDentroDeLaVentanaYAncladoALaDerecha(double width, double height)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var surface = new DrawerSurface { Child = new TextBox { Text = "Formulario" } };
        var root = new Grid { Children = { surface } };
        var window = new Window { Width = width, Height = height, Content = root };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            surface.Configure(true, root.Bounds.Size);
            window.UpdateLayout();
            Assert.InRange(surface.Bounds.Right, root.Bounds.Width - 9, root.Bounds.Width - 7);
            Assert.InRange(surface.Bounds.Height, root.Bounds.Height - 17, root.Bounds.Height - 15);
            Assert.True(surface.Bounds.Width <= 560);
            Assert.True(surface.Bounds.Left >= 16);
            // Switching to an ordinary confirmation must restore its centered presentation.
            surface.Configure(false, root.Bounds.Size, 480);
            window.UpdateLayout();
            Assert.Equal(HorizontalAlignment.Center, surface.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Center, surface.VerticalAlignment);
            Assert.InRange(surface.Bounds.Center.X, root.Bounds.Width / 2 - 1, root.Bounds.Width / 2 + 1);
        }
        finally { window.Close(); }
    });
    [Fact]
    public Task Animacion_SeEjecutaUnaVezYNoReiniciaAlRedimensionar()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        using var surface = new DrawerSurface { Child = new TextBox { Text = "Formulario" } };
        var window = new Window { Width = 1000, Height = 750, Content = new Grid { Children = { surface } } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var presentation = new object();
            surface.Configure(true, window.ClientSize, presentation: presentation);
            var entrance = surface.EntranceAnimation;
            await entrance.WaitAsync(TimeSpan.FromSeconds(3));
            surface.Configure(true, new Size(900, 700), presentation: presentation);
            Assert.Same(entrance, surface.EntranceAnimation);
            Assert.Equal(1, surface.Opacity);
            surface.ResetPresentation();
            surface.Configure(false, window.ClientSize, presentation: new object());
            Assert.Equal(HorizontalAlignment.Center, surface.HorizontalAlignment);
        }
        finally { window.Close(); }
    });
    [Fact]
    public Task CerrarDuranteLaEntrada_NoDejaTransparenciaNiDesplazamientoEnElModal()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        using var surface = new DrawerSurface { Child = new TextBox { Text = "Formulario" } };
        var window = new Window { Width = 1000, Height = 750, Content = new Grid { Children = { surface } } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var presentation = new object();
            surface.Configure(true, window.ClientSize, presentation: presentation);
            var entrance = surface.EntranceAnimation;
            surface.ResetPresentation();
            surface.Configure(false, window.ClientSize, 480, new object());
            await entrance.WaitAsync(TimeSpan.FromSeconds(3));
            window.UpdateLayout();
            Assert.Equal(1, surface.Opacity);
            Assert.InRange(Math.Abs(surface.RenderTransform?.Value.M31 ?? 0), 0, 0.01);
            Assert.Equal(HorizontalAlignment.Center, surface.HorizontalAlignment);
            surface.Configure(true, window.ClientSize, presentation: presentation);
            Assert.NotSame(entrance, surface.EntranceAnimation);
            await surface.EntranceAnimation.WaitAsync(TimeSpan.FromSeconds(3));
        }
        finally { window.Close(); }
    });
}
