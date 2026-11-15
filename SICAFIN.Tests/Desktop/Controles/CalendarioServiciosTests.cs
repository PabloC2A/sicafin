using Avalonia.Automation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class CalendarioServiciosTests
{
    [Fact]
    public void Calendario_PaginacionIntegradaConservaSuFuenteYAcciones()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        for (var i = 0; i < 10; i++)
            vm.Feriados.Add(new FeriadoDto(Guid.NewGuid(), $"Feriado {i}", new DateOnly(2026, 12, 1).AddDays(i), new DateOnly(2026, 12, 1).AddDays(i), null, null, true));
        var view = new CalendarioCatalogosView { DataContext = vm };
        var window = new Window { Width = 1100, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var tabla = view.FindControl<StandardTable>("FeriadosTable")!;
            var pie = Assert.IsType<PaginationControl>(tabla.Footer);
            Assert.Same(vm.PaginadorFeriados, pie.DataContext);
            Assert.True(pie.IsEffectivelyVisible);
            var siguiente = pie.GetVisualDescendants().OfType<Button>().Single(b => ReferenceEquals(b.Command, vm.PaginadorFeriados.NextPageCommand));
            siguiente.Command!.Execute(null);
            Assert.Equal(2, vm.PaginadorFeriados.CurrentPage);
            Assert.Equal(9, vm.PaginadorFeriados.ShowingFrom);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Calendario_AjustaDiasYTablaSinDesbordamiento(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav, FechaFija.Defecto, Substitute.For<IDialogService>());
        vm.Feriados.Add(new FeriadoDto(Guid.NewGuid(), "Feriado institucional", new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 25), null, null, true));
        var view = new CalendarioCatalogosView { DataContext = vm };
        var window = new Window { Width = width, Height = 1000, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var viewport = view.FindControl<StandardTable>("FeriadosTable")!.FindControl<ScrollViewer>("TableViewport")!;
            Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            var days = view.GetVisualDescendants().OfType<CheckBox>().Where(c => c.MinWidth == 104).ToArray();
            Assert.Equal(7, days.Length);
            Assert.All(days, d => Assert.Equal(days[0].Bounds.Width, d.Bounds.Width));
            var action = Assert.Single(view.GetVisualDescendants().OfType<Button>(), b => b.IsEffectivelyVisible && b.Command == vm.DesactivarFeriadoCommand);
            Assert.Equal(vm.Feriados[0].Id, action.CommandParameter);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Servicios_ConservaLosBotonesJuntosYLosValoresLargosSeAjustan(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav, FechaFija.Defecto, Substitute.For<IDialogService>());
        var servicio = new ServicioExternoDto(Guid.NewGuid(), "Servicio institucional", "Otro", "https://example.invalid/" + new string('x', 150), null, false,
            [new PropiedadServicioDto("propiedad_larga", new string('x', 200), false)]);
        vm.ServiciosExternos.Add(servicio);
        vm.ServiciosExternos.Add(servicio with { Id = Guid.NewGuid(), Nombre = "Segundo servicio" });
        vm.ServiciosExternos.Add(servicio with { Id = Guid.NewGuid(), Nombre = "Tercer servicio" });
        var view = new ServiciosCatalogosView { DataContext = vm };
        var scroll = new ScrollViewer { Content = view };
        var window = new Window { Width = width, Height = 900, Content = scroll };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(scroll.Extent.Width - scroll.Viewport.Width, -1, 1);
            var actions = view.GetVisualDescendants().OfType<Button>().Where(b => ReferenceEquals(b.CommandParameter, servicio) && (b.Command == vm.EditarServicioCommand || b.Command == vm.AbrirPropiedadServicioCommand)).ToArray();
            Assert.Equal(2, actions.Length);
            Assert.Same(actions[0].Parent, actions[1].Parent);
            Assert.All(actions, a => Assert.Same(servicio, a.CommandParameter));
            var editar = Assert.Single(actions, a => a.Command == vm.EditarServicioCommand);
            var agregar = Assert.Single(actions, a => a.Command == vm.AbrirPropiedadServicioCommand);
            Assert.Equal(32, editar.Bounds.Width);
            Assert.Equal(32, editar.Bounds.Height);
            Assert.Equal(42, agregar.Bounds.Height);
            var centroEditar = editar.TranslatePoint(new Avalonia.Point(0, editar.Bounds.Height / 2), view)!.Value;
            var centroAgregar = agregar.TranslatePoint(new Avalonia.Point(0, agregar.Bounds.Height / 2), view)!.Value;
            Assert.InRange(Math.Abs(centroEditar.Y - centroAgregar.Y), 0, 1);
            var properties = view.GetVisualDescendants().OfType<Expander>().First();
            properties.IsExpanded = true;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var remove = Assert.Single(properties.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.QuitarPropiedadServicioCommand);
            Assert.Same(servicio.Propiedades[0], remove.CommandParameter);

            var panel = Assert.Single(view.GetVisualDescendants().OfType<SICAFIN.Desktop.Controls.Layout.AdaptiveFieldsGrid>());
            Assert.Equal(width >= 1050 ? 2 : 1, panel.ColumnDefinitions.Count);
            window.Width = 700; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Single(panel.ColumnDefinitions);
            window.Width = 1280; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.Equal(2, panel.ColumnDefinitions.Count);

        }
        finally { window.Close(); }
    });

    [Fact]
    public Task CalendarioYFeriados_ConservanValidacionYConfirmaciones()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav, FechaFija.Defecto, new DialogService(mediator, nav));
        vm.CalendarioLunes = vm.CalendarioMartes = vm.CalendarioMiercoles = vm.CalendarioJueves = vm.CalendarioViernes = vm.CalendarioSabado = vm.CalendarioDomingo = false;
        Assert.False(vm.GuardarCalendarioCommand.CanExecute(null));
        vm.CalendarioLunes = true;
        vm.GuardarCalendarioCommand.Execute(null);
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).CancelCommand.Execute(null);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ActualizarCalendario);
        vm.AbrirFeriadoCommand.Execute(null);
        var modal = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(modal.UseDrawer);
        vm.NombreFeriado = "Prueba"; vm.FechaFeriadoDesde = new DateTime(2026, 12, 25); vm.FechaFeriadoHasta = new DateTime(2026, 12, 24);
        await vm.ConfirmarFeriadoCommand.ExecuteAsync(null);
        Assert.True(vm.HasErrors); Assert.Same(modal, nav.CurrentModalViewModel);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CrearFeriado);
        modal.CancelarCommand.Execute(null);
    });

    [Fact]
    public void PropiedadSecreta_UsaElModalExistenteYSeLimpiaAlCancelar()
        => HeadlessAvalonia.Ejecutar(() =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav, FechaFija.Defecto, new DialogService(mediator, nav));
        var servicio = new ServicioExternoDto(Guid.NewGuid(), "Servicio de prueba", "Otro", "https://example.invalid", null, true, []);
        vm.AbrirPropiedadServicioCommand.Execute(servicio);
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(dialog.UseDrawer);
        vm.PropiedadServicioSecreta = true; vm.ValorPropiedadServicio = "valor-de-prueba";
        var view = new CatalogoDialogView { DataContext = dialog };
        var window = new Window { Width = 640, Height = 800, Content = view };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var field = Assert.Single(view.GetVisualDescendants().OfType<TextBox>(), t => AutomationProperties.GetName(t) == "Valor de propiedad" && t.IsEffectivelyVisible);
            Assert.NotEqual('\0', field.PasswordChar);
            dialog.CancelarCommand.Execute(null);
            Assert.Empty(vm.ValorPropiedadServicio); Assert.Empty(vm.ClavePropiedadServicio);
            Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is DefinirPropiedadServicio);
        }
        finally { window.Close(); }
    });
}
