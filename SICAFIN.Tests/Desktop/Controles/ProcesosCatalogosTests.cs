using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Controls.Dialogs;
using SICAFIN.Desktop.Controls.Forms;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class ProcesosCatalogosTests
{
    private static ProcesoProgramadoDto Proceso() => new(Guid.NewGuid(), "Proceso de prueba", "Descripción de la tarea", "45 23 * * *", true,
        null, new DateTime(2026, 10, 26, 23, 45, 0), [new ParametroProcesoDto("ParametroDePrueba", new string('x', 300), "Descripción")]);

    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Listado_NoDesbordaYLasAccionesApuntanAlProcesoCorrecto(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), SICAFIN.Tests.Desktop.ViewModels.ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.CatalogosGestionar, SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar), nav, FechaFija.Defecto, Substitute.For<IDialogService>());
        var proceso = Proceso(); vm.Procesos.Add(proceso);
        var view = new ProcesosCatalogosView { DataContext = vm };
        var window = new Window { Width = width, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible
                && t.Text is not null && t.Text.Contains("se ejecutan automáticamente") && t.Text.Contains("sesión con permiso"));
            var viewport = view.FindControl<StandardTable>("GuideTable")!.FindControl<ScrollViewer>("TableViewport")!;
            Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            var actions = view.GetVisualDescendants().OfType<Button>().Where(b => b.Classes.Contains("row-action") && b.IsEffectivelyVisible).ToArray();
            Assert.Equal(2, actions.Length);
            Assert.All(actions, a => Assert.Same(proceso, a.CommandParameter));
            Assert.Equal(actions[0].Bounds.Height, actions[1].Bounds.Height);
            vm.SearchText = "sin resultados"; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.False(view.FindControl<StandardTable>("GuideTable")!.IsVisible);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task EditarFecha_UsaElCampoCompartidoYConservaLaHoraRegistrada()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, SICAFIN.Tests.Desktop.ViewModels.ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.CatalogosGestionar, SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar), nav, FechaFija.Defecto, new DialogService(mediator, nav));
        var proceso = Proceso();
        mediator.Send(Arg.Any<ActualizarProcesoProgramado>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(proceso.Id));
        vm.EditarProcesoCommand.Execute(proceso);
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(dialog.UseDrawer);
        var view = new CatalogoDialogView { DataContext = dialog };
        var window = new Window { Width = 640, Height = 800, Content = view };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var date = Assert.Single(view.GetVisualDescendants().OfType<DateField>(), d => d.IsEffectivelyVisible);
            date.SelectedDate = new DateTime(2026, 10, 30);
            Dispatcher.UIThread.RunJobs();
            vm.ProcesoActivo = false;
            await vm.ConfirmarProcesoCommand.ExecuteAsync(null);
            await mediator.Received(1).Send(Arg.Is<ActualizarProcesoProgramado>(c => c.ProcesoId == proceso.Id &&
                c.ProximaEjecucion == new DateTime(2026, 10, 30, 23, 45, 0) && !c.Activo), Arg.Any<CancellationToken>());
        }
        finally { window.Close(); }
    });

    [Fact]
    public void Parametros_UsanLateralSinDesbordamientoYLaEliminacionRequiereConfirmacion()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, SICAFIN.Tests.Desktop.ViewModels.ContabilidadFase8Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.CatalogosGestionar, SICAFIN.Domain.Seguridad.Permisos.ContabilidadRegistrar), nav, FechaFija.Defecto, new DialogService(mediator, nav));
        var proceso = Proceso(); vm.AbrirParametrosProcesoCommand.Execute(proceso);
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.True(dialog.UseDrawer);
        var view = new CatalogoDialogView { DataContext = dialog };
        using var surface = new DrawerSurface { Child = view };
        var window = new Window { Width = 900, Height = 800, Content = new Grid { Children = { surface } } };
        try
        {
            window.Show(); surface.Configure(true, window.ClientSize); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var scroll = Assert.Single(view.GetVisualDescendants().OfType<ScrollViewer>(), s => s.Name == "FormScroll");
            Assert.InRange(scroll.Extent.Width - scroll.Viewport.Width, -1, 1);
            Assert.Single(view.GetVisualDescendants().OfType<TextBlock>(), t =>
                t.IsEffectivelyVisible && t.Text == "Proceso: " + proceso.Nombre);

            vm.EditarParametroProcesoCommand.Execute(proceso.Parametros[0]);
            Assert.True(vm.EsEdicionParametroProceso); Assert.Equal(proceso.Parametros[0].Nombre, vm.NombreParametroProceso);
            vm.NuevoParametroProcesoCommand.Execute(null);
            Assert.False(vm.EsEdicionParametroProceso); Assert.Empty(vm.NombreParametroProceso);
            vm.QuitarParametroProcesoCommand.Execute(proceso.Parametros[0]);
            var confirmation = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
            confirmation.CancelCommand.Execute(null);
            Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is QuitarParametroProceso);
        }
        finally { window.Close(); }
    });

    [Fact]
    public void Cierre_NoSeEjecutaAntesDeConfirmar()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, SICAFIN.Tests.Desktop.ViewModels.ContabilidadFase8Datos.Sesion(), nav, FechaFija.Defecto, Substitute.For<IDialogService>());
        vm.EjecutarCierreCommand.Execute(null);
        var confirmation = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        confirmation.CancelCommand.Execute(null);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ProcesarCierreDiarioSistema);
    });
}
