using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.Views.Configuracion.Catalogos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class GeneralCatalogosTests
{
    [Fact]
    public Task ConsultaFallida_NoMuestraDatosAnterioresComoVigentes()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        await vm.CargaActual;
        var dto = new ConfiguracionDto(Guid.NewGuid(), "MONEDA", "USD", null, true);
        vm.ConfiguracionesGenerales.Add(new ConfiguracionPresentacion(dto, "Moneda", "USD"));
        mediator.Send(Arg.Any<ListarConfiguraciones>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ConfiguracionDto>>.Fallido(DomainError.Invalid("Consulta rechazada")));

        await vm.CargarConfiguracionesGeneralesCommand.ExecuteAsync(null);

        Assert.Empty(vm.ConfiguracionesGenerales);
        Assert.Contains("parámetros generales", vm.ErrorConsulta);
        Assert.Contains("Consulta rechazada", nav.MensajeNotificacion);
    });

    [Theory]
    [InlineData(700)]
    [InlineData(1280)]
    public void Parametros_SeAjustanConValoresLargosYConservanSuBoton(double width)
        => HeadlessAvalonia.Ejecutar(() =>
    {
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(Substitute.For<IMediator>(), new SesionActual(), nav,
            FechaFija.Defecto, Substitute.For<IDialogService>());
        var dto = new ConfiguracionDto(Guid.NewGuid(), "NOMBRE_CAJA", "Institución financiera con un nombre extenso para verificar el ajuste del texto", "Descripción del parámetro institucional que ocupa varias líneas.", true);
        var item = new ConfiguracionPresentacion(dto, "Nombre de la institución", dto.Valor);
        vm.ConfiguracionesGenerales.Add(item);
        var view = new GeneralCatalogosView { DataContext = vm };
        var scroll = new ScrollViewer { Content = view };
        var window = new Window { Width = width, Height = 850, Content = scroll };
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.InRange(scroll.Extent.Width - scroll.Viewport.Width, -1, 1);
            var action = Assert.Single(view.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.EditarConfiguracionCommand && b.IsEffectivelyVisible);
            Assert.Same(item, action.CommandParameter);
            Assert.Equal(32, action.Bounds.Width);
            Assert.Equal(32, action.Bounds.Height);
        }
        finally { window.Close(); }
    });

    [Theory]
    [InlineData("DIAS_GRACIA_MORA", "-1")]
    [InlineData("DIAS_GRACIA_MORA", "366")]
    [InlineData("DIAS_GRACIA_MORA", "1.5")]
    [InlineData("INICIO_ANIO_FISCAL", "13-01")]
    [InlineData("MONEDA", " ")]
    public Task Modal_RechazaValoresInvalidosSinGuardar(string key, string value)
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        var dto = new ConfiguracionDto(Guid.NewGuid(), key, "10", null, true);
        vm.EditarConfiguracionCommand.Execute(new ConfiguracionPresentacion(dto, "Parámetro", dto.Valor));
        var dialog = Assert.IsType<CatalogoDialogViewModel>(nav.CurrentModalViewModel);
        Assert.False(dialog.UseDrawer);
        vm.ValorConfiguracion = value;
        await vm.ConfirmarConfiguracionCommand.ExecuteAsync(null);
        Assert.False(string.IsNullOrWhiteSpace(vm.ErrorConfiguracion));
        Assert.Same(dialog, nav.CurrentModalViewModel);
        Assert.Equal("10", vm.ValorOriginalConfiguracion);
        Assert.DoesNotContain(mediator.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ActualizarConfiguracion);
        vm.ValorConfiguracion = "30";
        Assert.Null(vm.ErrorConfiguracion);
        dialog.CancelarCommand.Execute(null);
        Assert.Null(nav.CurrentModalViewModel);
    });

    [Fact]
    public Task Guardar_ConservaLaClaveYActualizaElListadoConElValorValidado()
        => HeadlessAvalonia.EjecutarAsync(async () =>
    {
        var mediator = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new ConfiguracionCatalogosViewModel(mediator, new SesionActual(), nav,
            FechaFija.Defecto, new DialogService(mediator, nav));
        var dto = new ConfiguracionDto(Guid.NewGuid(), "DIAS_GRACIA_MORA", "10", "Descripción", true);
        mediator.Send(Arg.Any<ActualizarConfiguracion>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(dto.Id));
        mediator.Send(Arg.Any<ListarConfiguraciones>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ConfiguracionDto>>.Exitoso([dto with { Valor = "30" }]));
        vm.EditarConfiguracionCommand.Execute(new ConfiguracionPresentacion(dto, "Días de gracia para mora", dto.Valor));
        vm.ValorConfiguracion = " 30 ";
        await vm.ConfirmarConfiguracionCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<ActualizarConfiguracion>(c => c.Clave == dto.Clave && c.Valor == "30"), Arg.Any<CancellationToken>());
        Assert.Null(nav.CurrentModalViewModel);
        Assert.Equal("30", Assert.Single(vm.ConfiguracionesGenerales).ValorVisible);
        Assert.Equal("10", dto.Valor);
    });
}
