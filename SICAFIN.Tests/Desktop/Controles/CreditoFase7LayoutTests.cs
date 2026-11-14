using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Views.Creditos.Cartera;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class CreditoFase7LayoutTests
{
    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Transacciones_IncluyeCargosConColumnasAlineadas(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new SICAFIN.Desktop.ViewModels.Creditos.CreditoFichaViewModel(Substitute.For<IMediator>(), CreditoFase7Datos.Sesion(),
            Substitute.For<SICAFIN.Application.Reporting.IServicioReportes>(), nav, Substitute.For<SICAFIN.Desktop.Services.IDialogService>());
        vm.Credito = CreditoFase7Datos.Credito() with { Transacciones = [new("Pago",100m,80m,10m,5m,new(2026,11,14),"cajero","TR-20261114-000021") { ACargo = 5m }] };
        vm.SelectedTabIndex = 2;
        var view = new SICAFIN.Desktop.Views.Creditos.CreditoFichaView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 1100, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var header = view.FindControl<Grid>("TransaccionesHeader")!;
            var row = Assert.Single(view.GetVisualDescendants().OfType<Grid>(), g => g.Name == "TransaccionRow");
            for (var i = 0; i < 8; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.Contains(header.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "A CARGOS");
            Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), t => Grid.GetColumn(t) == 6 && t.Text == string.Format(System.Globalization.CultureInfo.CurrentCulture,"$ {0:N2}",5m));
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); vm.Desactivar(); }
    });

    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    [InlineData(1600)]
    public void Cartera_TitularVisibleYSeisColumnasAlineadas(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = CreditoFase7Datos.Cartera(Substitute.For<IMediator>(), nav);
        vm.CarteraVencida.Add(new(Guid.NewGuid(), "CRE-01-000021", Guid.NewGuid(), 15000m, 31, "31–60", 15254.25m,
            "Ana Lucía Andrade Cevallos"));
        vm.AplicarFiltroCommand.Execute(null);
        var view = new SICAFIN.Desktop.Views.Creditos.CreditoCarteraView { DataContext = vm };
        var window = new Window { Width = ancho, Height = 1100, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var header = view.FindControl<Grid>("CarteraHeader")!;
            var row = Assert.Single(view.GetVisualDescendants().OfType<Grid>(), g => g.Name == "CarteraRow");
            for (var i = 0; i < 6; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Ana Lucía Andrade Cevallos");
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); vm.Desactivar(); }
    });

    [Theory]
    [InlineData(720)]
    [InlineData(1280)]
    public void Garantes_ColumnasAlineadasYEstadoRetiradoVisible(int ancho) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore(); var vm = CreditoFase7Datos.Cartera(Substitute.For<IMediator>(), nav);
        vm.Credito = CreditoFase7Datos.Credito() with { Garantes = [new(Guid.NewGuid(), "Garante con nombre largo para comprobar distribución", "1710034065", 100m) { Estado = "Retirado", IndiceOriginal = 1 }] };
        var view = new GarantesCarteraView { DataContext = vm.Garantes };
        var window = new Window { Width = ancho, Height = 1000, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = Assert.Single(view.GetVisualDescendants().OfType<StandardTable>());
            var header = Assert.IsType<Grid>(table.Header); var rows = Assert.IsType<ItemsControl>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 6);
            for (var i = 0; i < 6; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "Retirado");
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); vm.Desactivar(); }
    });
}
