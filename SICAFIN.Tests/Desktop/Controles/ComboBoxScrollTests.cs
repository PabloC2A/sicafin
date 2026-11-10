using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ComboBoxScrollTests
{
    private static readonly string[] Medios = ["Efectivo", "Transferencia", "Cheque"];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbrirOpciones_NoDesplazaElFormulario(bool overlay) => HeadlessAvalonia.Ejecutar(() =>
    {
        var combo = new ComboBox { ItemsSource = Medios, SelectedIndex = 0 };
        var panel = new StackPanel();
        panel.Children.Add(new Border { Height = 900 });
        panel.Children.Add(combo);
        panel.Children.Add(new Border { Height = 900 });
        var scroll = new ScrollViewer { Content = panel };
        var window = new Window { Width = 800, Height = 500, Content = scroll };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var popup = combo.GetVisualDescendants().OfType<Popup>().Single();
            popup.ShouldUseOverlayLayer = overlay;
            scroll.Offset = new Vector(0, 700);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var antes = scroll.Offset.Y;
            var punto = combo.TranslatePoint(new Point(40, 20), window)!.Value;
            window.MouseDown(punto, MouseButton.Left);
            window.MouseUp(punto, MouseButton.Left);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(antes, scroll.Offset.Y, 1);
            combo.IsDropDownOpen = false;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(antes, scroll.Offset.Y, 1);
        }
        finally { window.Close(); }
    });
    [Fact]
    public void MedioPago_ConservaScrollAlReabrirYPermiteSeleccionConTeclado() => HeadlessAvalonia.Ejecutar(() =>
    {
        using var navigation = new NavigationStore();
        var vm = new AhorroOperacionViewModel(Substitute.For<IMediator>(), new SesionActual(), navigation)
        {
            Cuenta = new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000012", Guid.NewGuid(), Guid.NewGuid(),
                Guid.NewGuid(), 4, 1009, "Activa", new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1),
                null, null, [], SaldoDisponible: 1009)
        };
        foreach (var nombre in Medios)
            vm.MediosPago.Add(new MedioPagoDto(Guid.NewGuid(), nombre, null, nombre == "Efectivo", 1, true));
        vm.MedioPagoId = vm.MediosPago[0].Id;
        var view = new AhorroOperacionView { DataContext = vm };
        var combo = view.FindControl<ComboBox>("campoMedio")!;
        var scroll = new ScrollViewer { Content = view, Margin = new Thickness(24) };
        var root = new Grid { RowDefinitions = new RowDefinitions("64,*") };
        root.Children.Add(new Border { Height = 64 });
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);
        var window = new Window { Width = 1280, Height = 720, Content = root };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            combo.GetVisualDescendants().OfType<Popup>().Single().ShouldUseOverlayLayer = true;
            scroll.Offset = new Vector(0, 350);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            combo.Focus(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var antes = scroll.Offset.Y;
            for (var i = 0; i < 3; i++)
            {
                combo.IsDropDownOpen = true;
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.Equal(antes, scroll.Offset.Y, 1);
                window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                window.KeyRelease(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                Assert.False(combo.IsDropDownOpen);
                Assert.Equal(antes, scroll.Offset.Y, 1);
            }
            combo.Focus();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(vm.MediosPago[1].Id, vm.MedioPagoId);
        }
        finally { window.Close(); }
    });

}
