using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.Views.Contabilidad;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class PlanCuentasLayoutTests
{
    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Actividades_LosSelectoresOcupanElAnchoDelCampoInclusoSinSeleccion(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new PlanCuentasViewModel(Substitute.For<IMediator>(), new SesionActual(), nav) { SelectedTabIndex = 2 };
        var view = new PlanCuentasView { DataContext = vm };
        var window = new Window { Width = width, Height = 800, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var combos = view.GetVisualDescendants().OfType<ComboBox>().Where(c => c.IsEffectivelyVisible).ToArray();
            Assert.Equal(2, combos.Length);
            foreach (var combo in combos)
            {
                Assert.True(combo.Bounds.Width > 240);
                var field = Assert.IsType<StackPanel>(combo.Parent);
                Assert.InRange(combo.Bounds.Width, field.Bounds.Width - 1, field.Bounds.Width + 1);
            }
        }
        finally { window.Close(); }
    });
}
