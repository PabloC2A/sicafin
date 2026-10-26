using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class MediosPagoLayoutTests
{
    [Theory]
    [InlineData(700)]
    [InlineData(1100)]
    public void Listado_NoDesbordaYAlineaLasAcciones_SoloDesactivaMediosActivos(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        vm.MediosPago.Add(new MedioPagoDto(Guid.NewGuid(), "Efectivo", "Recibido en ventanilla", true, 0, true));
        vm.MediosPago.Add(new MedioPagoDto(Guid.NewGuid(), "Transferencia bancaria", "Medio anterior", false, 1, false));
        var view = new MediosPagoListadoView { DataContext = vm };
        var window = new Window { Width = width, Height = 800, Content = view };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var viewport = view.FindControl<StandardTable>("MediosTable")!.FindControl<ScrollViewer>("TableViewport")!;
            Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            var actions = view.GetVisualDescendants().OfType<Button>()
                .Where(b => b.Classes.Contains("row-action") && b.IsEffectivelyVisible).ToArray();
            Assert.Single(actions);
            Assert.Equal(vm.MediosPago[0].Id, actions[0].CommandParameter);
            var pagination = Assert.Single(view.GetVisualDescendants().OfType<PaginationControl>());
            Assert.Same(vm.PaginadorMedios, pagination.DataContext);
            vm.SearchText = "sin coincidencias";
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.False(view.FindControl<StandardTable>("MediosTable")!.IsVisible);
            Assert.False(pagination.IsVisible);
        }
        finally { window.Close(); }
    });
    [Fact]
    public Task Formulario_ConservaValidacionYCancelaSinRegistrar()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        vm.AbrirMedioCommand.Execute(null);
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        var view = new CatalogoDialogView { DataContext = dialog };
        var surface = new SICAFIN.Desktop.Controls.Dialogs.DrawerSurface { Child = view };
        var window = new Window { Width = 900, Height = 700, Content = surface };
        try
        {
            window.Show(); surface.Configure(dialog.UseDrawer, window.ClientSize);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var name = view.FindControl<TextBox>("campoNombreMedio")!;
            name.Text = " "; Dispatcher.UIThread.RunJobs();
            await vm.ConfirmarMedioPagoCommand.ExecuteAsync(null);
            Assert.True(vm.HasErrors);
            Assert.Same(dialog, nav.CurrentModalViewModel);
            name.Text = "Transferencia bancaria"; Dispatcher.UIThread.RunJobs();
            Assert.True(vm.ConfirmarMedioPagoCommand.CanExecute(null));
            dialog.CancelarCommand.Execute(null);
            Assert.Null(nav.CurrentModalViewModel);
            Assert.DoesNotContain(mediator.ReceivedCalls(), call => call.GetArguments().FirstOrDefault()
                is SICAFIN.Application.Catalogos.Comandos.CrearMedioPago);
        }
        finally { window.Close(); }
    });
}
