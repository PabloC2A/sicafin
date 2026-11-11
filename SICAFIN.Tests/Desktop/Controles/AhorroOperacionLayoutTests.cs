using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Controls.Layout;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AhorroOperacionLayoutTests
{
    [Theory]
    [InlineData(520, true)]
    [InlineData(800, false)]
    [InlineData(1366, true)]
    public void Formulario_ConservaAtajosSimetricosYSeleccionDeOperacion(double ancho, bool deposito)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var navigation = new NavigationStore();
        var vm = new AhorroOperacionViewModel(Substitute.For<IMediator>(), new SesionActual(), navigation)
        {
            EsDeposito = deposito,
            Cuenta = new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000001", Guid.NewGuid(),
                Guid.NewGuid(), Guid.NewGuid(), 3.5m, 1000m, "Activa",
                new DateOnly(2026, 1, 10), new DateOnly(2026, 9, 1), null, null, [], SaldoDisponible: 1000m)
        };
        var vista = new AhorroOperacionView { DataContext = vm };
        var ventana = new Window { Width = ancho, Height = 900, Content = new ScrollViewer { Content = vista } };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            ventana.UpdateLayout();
            var contenido = vista.GetVisualDescendants().OfType<StackPanel>().First();
            Assert.True(contenido.Bounds.Width >= vista.Bounds.Width - 2);
            var tarjeta = vista.GetVisualDescendants().OfType<AccountHeaderCard>().Single();
            Assert.True(tarjeta.Compact);
            var estado = tarjeta.FindControl<SICAFIN.Desktop.Controls.Primitives.StatusBadge>("AccountStatus")!;
            var titulo = estado.Parent as Grid;
            Assert.Equal(1, Grid.GetColumn(estado));
            Assert.Equal(0, Grid.GetRow(estado));
            var header = vista.GetVisualDescendants().OfType<PageHeader>().Single();
            var volver = header.FindControl<Button>("SecondaryButton")!;
            Assert.True(volver.IsEffectivelyVisible);
            Assert.Same(vm.VolverCommand, volver.Command);
            var botones = vista.GetVisualDescendants().OfType<Button>().ToArray();
            var atajos = botones.Where(b => b.Classes.Contains("amount-preset")).ToArray();
            Assert.Equal(4, atajos.Length);
            Assert.All(atajos, b =>
            {
                Assert.True(b.Bounds.Width > 40);
                Assert.True(b.Bounds.Height >= 44);
                Assert.Equal(atajos[0].Bounds.Width, b.Bounds.Width, 1);
            });
            Assert.Same(vm.PonerMontoCommand, atajos[2].Command);
            atajos[2].Command!.Execute(atajos[2].CommandParameter);
            Assert.Equal(100m, vm.MontoOperacion);
            var opciones = vista.GetVisualDescendants().OfType<RadioButton>()
                .Where(b => b.Classes.Contains("operation-choice")).ToArray();
            Assert.Equal(2, opciones.Length);
            Assert.All(opciones, opcion =>
            {
                var circulo = opcion.GetVisualDescendants().OfType<Ellipse>().Single(e => e.Name == "OuterEllipse");
                var centro = circulo.TranslatePoint(new Point(circulo.Bounds.Width / 2, circulo.Bounds.Height / 2), opcion)!.Value;
                Assert.InRange(Math.Abs(centro.Y - opcion.Bounds.Height / 2), 0, 1);
            });
            Assert.Equal(opciones[0].Bounds.Width, opciones[1].Bounds.Width, 1);
            Assert.Same(vm.ElegirRetiroCommand, opciones[1].Command);
            opciones[1].Command!.Execute(opciones[1].CommandParameter);
            Assert.False(vm.EsDeposito);
            Dispatcher.UIThread.RunJobs();
            var acciones = botones.Where(b => b.Classes.Contains("operation-action") && b.IsEffectivelyVisible).ToArray();
            Assert.All(acciones, b => Assert.Equal(200, b.Bounds.Width));
            Assert.Contains(acciones, b => b.Command == vm.ConfirmarCommand);
        }
        finally { ventana.Close(); }
    });
    [Theory]
    [InlineData(1400, 4, 2)]
    [InlineData(500, 2, 4)]
    public void Recibo_OrganizaDetallesSegunAncho(double ancho, int columnas, int filas)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var navigation = new NavigationStore();
        var vm = new AhorroOperacionViewModel(Substitute.For<IMediator>(), new SesionActual(), navigation)
        {
            Cuenta = new CuentaAhorroDto(Guid.NewGuid(), "AHO-01-000001", Guid.NewGuid(),
                Guid.NewGuid(), Guid.NewGuid(), 3.5m, 1000m, "Activa",
                new DateOnly(2026, 1, 10), new DateOnly(2026, 9, 1), null, null, [], SaldoDisponible: 1000m),
            MostrarRecibo = true,
            DatosReciboDisponibles = true
        };
        var vista = new AhorroOperacionView { DataContext = vm };
        var ventana = new Window { Width = ancho, Height = 900, Content = new ScrollViewer { Content = vista } };
        try
        {
            ventana.Show();
            Dispatcher.UIThread.RunJobs();
            ventana.UpdateLayout();
            var detalle = vista.GetVisualDescendants().OfType<AdaptiveFieldsGrid>().Single(x => x.Name == "DetalleRecibo");
            Assert.True(detalle.IsEffectivelyVisible);
            Assert.Equal(7, detalle.Children.Count);
            Assert.Equal(columnas, detalle.ColumnDefinitions.Count);
            Assert.Equal(filas, detalle.RowDefinitions.Count);
            Assert.All(detalle.Children, campo => Assert.True(campo.Bounds.Width > 0));
        }
        finally { ventana.Close(); }
    });

}
