using MediatR;
using NSubstitute;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class LibroDiarioViewModelTests
{
    private static LineaDiarioDto Linea(int numero, decimal debe, decimal haber, Guid? asientoId = null, string detalle = "Depósito de prueba") => new(
        Fecha: new DateOnly(2026, 9, 1),
        Numero: numero,
        Tipo: "Manual",
        Detalle: detalle,
        CuentaCodigo: "1.1.01.05.05",
        CuentaNombre: "EFECTIVO OFICINA",
        Debe: debe,
        Haber: haber,
        AsientoId: asientoId ?? Guid.NewGuid());

    private static LibroDiarioViewModel CrearViewModel(
        IMediator mediador, NavigationStore navigationStore, IServicioReportes? reportes = null)
        => new(mediador, ContabilidadFase8Datos.Sesion(), reportes ?? Substitute.For<IServicioReportes>(), navigationStore, FechaFija.Defecto);

    [Fact]
    public async Task ConsultarAsync_SinFechas_MuestraErrorInlineYNoConsulta()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Desde = null;

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija la fecha de inicio.",
            Assert.Single(vm.GetErrors("Desde")));
        Assert.Empty(vm.Diario);
        Assert.False(vm.ConsultarCommand.CanExecute(null));
    }

    [Fact]
    public async Task ConsultarAsync_DesdeMayorQueHasta_MuestraErrorInlineYNoConsulta()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Desde = new DateTime(2026, 9, 30);
        vm.Hasta = new DateTime(2026, 9, 1);

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal(
            "La fecha fin no puede ser anterior al inicio.",
            Assert.Single(vm.GetErrors("Desde")));
        Assert.Empty(vm.Diario);
    }

    [Fact]
    public async Task ConsultarAsync_ConsultaExitosa_PoblacionDeDiarioYTotales()
    {
        var lineas = new[] { Linea(1, 100m, 0m), Linea(1, 0m, 100m) };
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso(lineas));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Desde = new DateTime(2026, 9, 1);
        vm.Hasta = new DateTime(2026, 9, 30);

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal(2, vm.Diario.Count);
        Assert.Equal(100m, vm.TotalDebe);
        Assert.Equal(100m, vm.TotalHaber);
        Assert.False(navigationStore.HayNotificacionAbierta);
    }

    [Fact]
    public async Task ConsultarAsync_ConsultaFallida_MuestraErrorYDejaDiarioVacio()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Fallido(
                new DomainError("PERIODO_CERRADO", "El período consultado está cerrado.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Desde = new DateTime(2026, 9, 1);
        vm.Hasta = new DateTime(2026, 9, 30);

        await vm.ConsultarCommand.ExecuteAsync(null);

        Assert.Equal("El período consultado está cerrado.", navigationStore.MensajeNotificacion);
        Assert.Empty(vm.Diario);
    }

    [Fact]
    public async Task ReversarAsync_SinLineaSeleccionada_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Seleccionada = null;
        vm.MotivoReverso = "Error de digitación";

        await vm.ReversarCommand.ExecuteAsync(null);

        Assert.Equal("Elija un registro para anular.", navigationStore.MensajeNotificacion);
        Assert.False(navigationStore.IsModalOpen);
    }

    [Fact]
    public async Task ReversarAsync_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Seleccionada = Linea(1, 100m, 0m);
        vm.MotivoReverso = "   ";

        await vm.ReversarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Indique por qué se anula.",
            Assert.Single(vm.GetErrors("MotivoReverso")));
        Assert.False(navigationStore.IsModalOpen);
        Assert.False(vm.ReversarCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReversarAsync_ConDatosValidos_MuestraConfirmacion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        await vm.CargaActual;
        mediador.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso([Linea(42, 100m, 0m)]));
        await vm.ConsultarCommand.ExecuteAsync(null);
        vm.Seleccionada = vm.Diario[0];
        vm.MotivoReverso = "Error de digitación";

        await vm.ReversarCommand.ExecuteAsync(null);

        Assert.True(navigationStore.IsModalOpen);
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        Assert.Contains("42", dialogo.Message);
    }

    private static async Task EsperarDiarioAsync(LibroDiarioViewModel vm, int lineasEsperadas)
    {
        for (int i = 0; i < 200 && vm.TotalItems != lineasEsperadas; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Diario_PaginaOchoLineas_DeDiez()
    {
        var lineas = Enumerable.Range(1, 10).Select(i => Linea(i, 100m, 0m)).ToList();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso(lineas));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        await EsperarDiarioAsync(vm, lineasEsperadas: 10);

        Assert.Equal(10, vm.Diario.Count);
        Assert.Equal(2, vm.TotalPages);
        Assert.Equal(8, vm.DisplayedItems.Count);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(2, vm.DisplayedItems.Count);
    }

    [Fact]
    public async Task Diario_Busqueda_FiltraPorDetalle()
    {
        var lineas = Enumerable.Range(1, 9).Select(i => Linea(i, 100m, 0m)).ToList();
        lineas.Add(Linea(10, 50m, 0m, detalle: "ARRIENDO OFICINA"));
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ConsultarLibroDiario>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<LineaDiarioDto>>.Exitoso(lineas));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        await EsperarDiarioAsync(vm, lineasEsperadas: 10);

        vm.SearchText = "arriendo";

        Assert.Equal(1, vm.TotalItems);
        Assert.Equal(10, vm.DisplayedItems[0].Numero);
    }
}
