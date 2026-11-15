using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.Views.Captaciones.Ahorros;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class AhorroFase5LayoutTests
{
    [Theory]
    [InlineData(720, 1)]
    [InlineData(1280, 1)]
    [InlineData(720, 2)]
    [InlineData(1280, 2)]
    [InlineData(1600, 2)]
    public void TablasDeFondosYCargos_CompartenAnchoYCabeceraSinDesbordarPagina(int ancho, int tab) => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new AhorroFichaViewModel(Substitute.For<IMediator>(), AhorroFase5Datos.Sesion(), nav, FechaFija.Defecto,
            Substitute.For<IDialogService>());
        vm.Cuenta = AhorroFase5Datos.Cuenta() with { Retenciones = [new(Guid.NewGuid(), 20m, "Motivo largo para comprobar la distribución de fondos retenidos en la libreta", false, new(2026, 10, 3), "cajero", null, null, true)] };
        vm.CargosCuenta.Add(new(new(Guid.NewGuid(), vm.Cuenta.Id, Guid.NewGuid(), "Cargo administrativo con nombre largo", "Mensual", "Fijo", false, 5m,
            new(2026, 10, 3), 10, 3, 1, 5m, 0m, 0m, "Activo", null, []), FechaFija.Defecto.Hoy));
        vm.SelectedTabIndex = tab;
        var view = new AhorroFichaView { DataContext = vm };
        var scroll = new ScrollViewer { Content = view, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var window = new Window { Width = ancho, Height = 1000, Content = scroll };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var table = Assert.Single(view.GetVisualDescendants().OfType<StandardTable>(), t => t.IsEffectivelyVisible);
            var header = Assert.IsType<Grid>(table.Header);
            var rows = Assert.IsType<ItemsControl>(table.Rows);
            var row = Assert.Single(rows.GetVisualDescendants().OfType<Grid>(), g => g.ColumnDefinitions.Count == 5);
            Assert.InRange(Math.Abs(header.Bounds.Width - row.Bounds.Width), 0, 1);
            for (var i = 0; i < 5; i++) Assert.InRange(Math.Abs(header.ColumnDefinitions[i].ActualWidth - row.ColumnDefinitions[i].ActualWidth), 0, 1);
            if(tab==2)
            {
                var actions=row.GetVisualDescendants().OfType<Button>().Where(b=>b.IsEffectivelyVisible).ToArray();
                Assert.Equal(3,actions.Length);
                Assert.All(actions,b=>{Assert.Equal(32,b.Bounds.Width);Assert.Equal(32,b.Bounds.Height);Assert.IsType<Material.Icons.Avalonia.MaterialIcon>(b.Content);});
            }
            Assert.InRange(view.Bounds.Width, 1, window.ClientSize.Width + 1);
        }
        finally { window.Close(); }
    });
}
