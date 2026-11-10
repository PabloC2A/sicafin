using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class FinancierosCatalogosTests
{
    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Pestanas_MuestranDatosCompletosSinDesbordamiento(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        vm.Monedas.Add(new MonedaDto(Guid.NewGuid(), "USD", "Dólar estadounidense", 8, 0.00000001m, true));
        vm.Fondos.Add(new FondoDto(Guid.NewGuid(), "Fondo institucional", "Descripción del fondo", false));
        var grupo = new GrupoImpuestoDto(Guid.NewGuid(), "Retenciones", "Grupo de prueba", true,
            [new TramoImpuestoDto("Tarifa de prueba", 10, new DateOnly(2026, 1, 1), null, "1.1.01", "2.1.01")]);
        vm.GruposImpuestos.Add(grupo);
        var view = new FinancierosCatalogosView { DataContext = vm };
        var window = new Window { Width = width, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var tabs = view.FindControl<TabControl>("FinancialTabs")!;
            var monedas = view.FindControl<StandardTable>("MonedasTable")!;
            var viewport = monedas.FindControl<ScrollViewer>("TableViewport")!;
            Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            var header = Assert.IsType<Grid>(monedas.Header);
            var row = Assert.IsType<Grid>(monedas.GetVisualDescendants().OfType<Border>()
                .Single(b => b.Classes.Contains("data-row")).Child);
            Assert.True(header.ColumnDefinitions[1].ActualWidth > header.ColumnDefinitions[2].ActualWidth);
            Assert.True(header.ColumnDefinitions[1].ActualWidth < monedas.Bounds.Width * 0.5);
            for (var column = 0; column < 5; column++)
            {
                var h = header.Children.Single(c => Grid.GetColumn(c) == column);
                var r = row.Children.Single(c => Grid.GetColumn(c) == column);
                var hx = h.TranslatePoint(new Avalonia.Point(column >= 2 ? h.Bounds.Width / 2 : 0, 0), monedas)!.Value.X;
                var rx = r.TranslatePoint(new Avalonia.Point(column >= 2 ? r.Bounds.Width / 2 : 0, 0), monedas)!.Value.X;
                Assert.InRange(Math.Abs(hx - rx), 0, 1);
                Assert.InRange(Math.Abs(h.Bounds.Center.Y - header.Children[0].Bounds.Center.Y), 0, 1);
            }

            tabs.SelectedIndex = 1; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            viewport = view.FindControl<StandardTable>("FondosTable")!.FindControl<ScrollViewer>("TableViewport")!;
            Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            tabs.SelectedIndex = 2; Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var action = Assert.Single(view.GetVisualDescendants().OfType<Button>(),
                b => b.IsEffectivelyVisible && b.Command == vm.GestionarTarifaCommand);
            Assert.Same(grupo, action.CommandParameter);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "Sin fecha final");
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(), t => t.IsEffectivelyVisible && t.Text == "2.1.01");
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task CuentasImpuesto_ConsultaFallida_InformaErrorYDescartaDatosAnteriores()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        await vm.CargaActual;
        mediator.Send(Arg.Any<ListarMonedas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MonedaDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarFondos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FondoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ListarGruposImpuestos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<GrupoImpuestoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<SICAFIN.Application.Contabilidad.Consultas.ListarPlanCuentas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaDto>>.Fallido(DomainError.Invalid("Consulta no disponible")));
        vm.CuentasImpuesto.Add(new CuentaDto(Guid.NewGuid(), "1", "Anterior", "Activo", 1, true, null, true));

        await vm.CargarCatalogosFinancierosCommand.ExecuteAsync(null);

        Assert.Empty(vm.CuentasImpuesto);
        Assert.Contains("cuentas para impuestos", vm.ErrorConsulta);
        Assert.Contains("Consulta no disponible", nav.MensajeNotificacion);
    });

    [Fact]
    public Task Moneda_ValidaElMultiploYConservaOchoDecimalesEnElComando()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        mediator.Send(Arg.Any<CrearMoneda>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        vm.AbrirMonedaCommand.Execute(null);
        var modal = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(modal.UseDrawer);
        vm.CodigoMoneda = " USD "; vm.NombreMoneda = " Dólar "; vm.DecimalesMoneda = 8; vm.MultiploMoneda = 0;
        await vm.ConfirmarMonedaCommand.ExecuteAsync(null);
        Assert.Same(modal, nav.CurrentModalViewModel);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CrearMoneda);
        vm.MultiploMoneda = 0.00000001m;
        await vm.ConfirmarMonedaCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<CrearMoneda>(c => c.Codigo == "USD" && c.Decimales == 8 && c.Multiplo == 0.00000001m), Arg.Any<CancellationToken>());
    });

    [Fact]
    public Task Tarifa_MantieneValidacionesYConfirmacionAntesDeGuardar()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        var grupo = new GrupoImpuestoDto(Guid.NewGuid(), "Grupo de prueba", null, true, []);
        vm.GestionarTarifaCommand.Execute(grupo);
        var drawer = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.True(drawer.UseDrawer);
        vm.CuentaDebeTarifa = new CuentaDto(Guid.NewGuid(), "1.1.01", "Cuenta debe", "Activo", 3, true, null, true);
        vm.CuentaHaberTarifa = new CuentaDto(Guid.NewGuid(), "2.1.01", "Cuenta haber", "Pasivo", 3, true, null, true);
        vm.PorcentajeTarifaImpuesto = 101;
        await vm.ConfirmarTarifaImpuestoCommand.ExecuteAsync(null);
        Assert.Same(drawer, nav.CurrentModalViewModel);
        vm.PorcentajeTarifaImpuesto = 10;
        vm.VigenteHastaTarifa = vm.VigenteDesdeTarifa!.Value.AddDays(-1);
        await vm.ConfirmarTarifaImpuestoCommand.ExecuteAsync(null);
        Assert.Same(drawer, nav.CurrentModalViewModel);
        vm.VigenteHastaTarifa = null;
        await vm.ConfirmarTarifaImpuestoCommand.ExecuteAsync(null);
        var confirmation = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        Assert.Contains(confirmation.Details, d => d.Value == "1.1.01");
        confirmation.CancelCommand.Execute(null);
        Assert.Null(nav.CurrentModalViewModel);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AgregarTramoImpuesto or CambiarTarifaImpuesto);
    });
}
