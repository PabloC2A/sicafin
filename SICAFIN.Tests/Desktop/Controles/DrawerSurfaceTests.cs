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
            Assert.InRange(surface.Bounds.Right, root.Bounds.Width - 1, root.Bounds.Width + 1);
            Assert.InRange(surface.Bounds.Height, root.Bounds.Height - 1, root.Bounds.Height + 1);
            Assert.True(surface.Bounds.Width <= 560);
            Assert.True(surface.Bounds.Left >= 0);
            Assert.Equal(0, surface.Bounds.Top);
            Assert.Equal(new Thickness(0), surface.Margin);
            Assert.Equal(0, surface.CornerRadius.TopRight);
            Assert.Equal(0, surface.CornerRadius.BottomRight);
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
            Assert.Equal(0, surface.Opacity);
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
            Assert.Equal(0, surface.Opacity);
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
    [Fact]
    public Task CambiosRapidosYCierreDeVentana_CompletanTodasLasEntradasSinTrabajoPendiente()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        using var surface = new DrawerSurface();
        var window = new Window { Width = 1000, Height = 750, Content = surface };
        var pending = new List<Task>();
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            for (var i = 0; i < 50; i++)
            {
                surface.Configure(true, new Size(i % 2 == 0 ? 360 : 1280, 750), presentation: new object());
                pending.Add(surface.EntranceAnimation);
                surface.ResetPresentation();
                surface.Configure(false, window.ClientSize, presentation: new object());
                Assert.Equal(1, surface.Opacity);
            }
            surface.Configure(true, window.ClientSize, presentation: new object());
            pending.Add(surface.EntranceAnimation);
            window.Close();
            await Task.WhenAll(pending).WaitAsync(TimeSpan.FromSeconds(3));
            Assert.All(pending, task => Assert.True(task.IsCompletedSuccessfully));
            Assert.Equal(1, surface.Opacity);
            surface.Dispose();
            surface.Configure(true, window.ClientSize, presentation: new object());
            Assert.Equal(1, surface.Opacity);
        }
        finally { window.Close(); }
    });
}
