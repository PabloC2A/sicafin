using Avalonia.Controls;
using Avalonia.Threading;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Domain.Common;
using SICAFIN.Desktop.Controls;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class RiesgoCatalogosTests
{
    private static readonly string[] TableNames = ["CanastasTable", "RangosTable"];
    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Tablas_SeAjustanALaVentanaYOcultanEncabezadosCuandoNoHayDatos(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        var canasta = new CanastaMoraDto(Guid.NewGuid(), "CAN-01", "Clasificación institucional", "Rangos de atraso", 0);
        vm.CanastasMora.Add(canasta);
        vm.RangosMora.Add(new RangoMoraDto(Guid.NewGuid(), "RAN-01", "Rango sin límite superior", 31, null, 12.5m, canasta.Id));
        var view = new RiesgoCatalogosView { DataContext = vm };
        var window = new Window { Width = width, Height = 900, Content = new ScrollViewer { Content = view } };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            foreach (var name in TableNames)
            {
                var table = view.FindControl<StandardTable>(name)!;
                Assert.True(table.IsVisible);
                var viewport = table.FindControl<ScrollViewer>("TableViewport")!;
                Assert.InRange(viewport.Extent.Width - viewport.Viewport.Width, -1, 1);
            }
            vm.CanastasMora.Clear(); vm.RangosMora.Clear();
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.False(view.FindControl<StandardTable>("CanastasTable")!.IsVisible);
            Assert.False(view.FindControl<StandardTable>("RangosTable")!.IsVisible);
        }
        finally { window.Close(); }
    });

    [Fact]
    public Task CrearRango_RechazaDiasInvertidosYConservaElComandoFinanciero()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        var canasta = new CanastaMoraDto(Guid.NewGuid(), "CAN", "Mora", null, 0);
        vm.CanastasMora.Add(canasta);
        mediator.Send(Arg.Any<CrearRangoMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        mediator.Send(Arg.Any<ListarCanastasMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CanastaMoraDto>>.Exitoso([canasta]));
        mediator.Send(Arg.Any<ListarRangosMora>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<RangoMoraDto>>.Exitoso([]));
        vm.AbrirRangoCommand.Execute(null);
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(dialog.UseDrawer);
        vm.CodigoRango = " RAN-01 "; vm.NombreRango = " Rango de prueba ";
        vm.DiasDesdeRango = 31; vm.DiasHastaRango = 10; vm.ProvisionRango = 12.5m;
        await vm.ConfirmarRangoCommand.ExecuteAsync(null);
        Assert.True(vm.HasErrors); Assert.Same(dialog, nav.CurrentModalViewModel);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CrearRangoMora);
        vm.DiasHastaRango = 60;
        await vm.ConfirmarRangoCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<CrearRangoMora>(r => r.Codigo == "RAN-01" && r.Nombre == "Rango de prueba"
            && r.DiasDesde == 31 && r.DiasHasta == 60 && r.ProvisionPorcentaje == 12.5m && r.CanastaId == canasta.Id), Arg.Any<CancellationToken>());
        Assert.Null(nav.CurrentModalViewModel);
    });

    [Fact]
    public Task EditarProvision_UsaElModalExistenteYRechazaPorcentajesInvalidos()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        var rango = new RangoMoraDto(Guid.NewGuid(), "RAN-01", "Rango de prueba", 31, 60, 12.5m, Guid.NewGuid());
        vm.EditarProvisionCommand.Execute(rango);
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(dialog.UseDrawer);
        vm.ProvisionRango = 101;
        await vm.ConfirmarRangoCommand.ExecuteAsync(null);
        Assert.True(vm.HasErrors); Assert.Same(dialog, nav.CurrentModalViewModel);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ActualizarProvisionRango);
        dialog.CancelarCommand.Execute(null);
        Assert.Null(nav.CurrentModalViewModel);
    });
}
