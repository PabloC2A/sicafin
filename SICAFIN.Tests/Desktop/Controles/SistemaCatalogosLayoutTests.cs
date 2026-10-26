using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class SistemaCatalogosLayoutTests
{
    [Theory]
    [InlineData(900)]
    [InlineData(1280)]
    public void Finanzas_CadaPestanaMuestraSoloSuAccionYProcesosAgrupaBotones(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>()) { SelectedTabIndex = 5 };
        var view = new ConfiguracionCatalogosView { DataContext = vm };
        var window = new Window { Width = width, Height = 850, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var tabs = view.GetVisualDescendants().OfType<TabControl>().Single(t => t.Name == "FinancialTabs");
            var commands = new System.Windows.Input.ICommand[] { vm.AbrirMonedaCommand, vm.AbrirFondoCommand, vm.AbrirGrupoImpuestoCommand };
            for (var i = 0; i < commands.Length; i++)
            {
                tabs.SelectedIndex = i;
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var buttons = view.GetVisualDescendants().OfType<Button>()
                    .Where(b => b.IsEffectivelyVisible && commands.Contains(b.Command)).ToArray();
                Assert.Single(buttons);
                Assert.Same(commands[i], buttons[0].Command);
            }
            vm.ActivarTab(3); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var actions = view.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible &&
                (b.Command == vm.AbrirProcesoCommand || b.Command == vm.EjecutarCierreCommand)).ToArray();
            Assert.Equal(2, actions.Length);
            Assert.Same(actions[0].Parent, actions[1].Parent);
            var p0 = actions[0].TranslatePoint(default, view)!.Value;
            var p1 = actions[1].TranslatePoint(default, view)!.Value;
            Assert.InRange(Math.Abs(p0.Y - p1.Y), 0, 1);
        }
        finally { window.Close(); }
    });
}
