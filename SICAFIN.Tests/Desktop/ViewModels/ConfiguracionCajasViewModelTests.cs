using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Cajas;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class ConfiguracionCajasViewModelTests
{
    [Fact]
    public void NuevoEquipo_AbreModalYPermiteCancelarYReabrir()
    {
        using var nav = new NavigationStore();
        var vm = CrearConfiguracion(Substitute.For<IMediator>(), nav);
        vm.AbrirFormularioCommand.Execute(null);
        var dialogo = Assert.IsType<EquipoRegistroViewModel>(nav.CurrentModalViewModel);
        Assert.Same(vm, dialogo.Padre);
        dialogo.CancelarCommand.Execute(null);
        Assert.Null(nav.CurrentModalViewModel);
        vm.AbrirFormularioCommand.Execute(null);
        Assert.IsType<EquipoRegistroViewModel>(nav.CurrentModalViewModel);
    }
    private static CajaDto Caja() => new(
        Id: Guid.NewGuid(), Nombre: "Caja 01", Descripcion: null, SucursalId: Guid.NewGuid(),
        Activa: true, VigenteDesde: null, VigenteHasta: null);

    private static ConfiguracionCajasViewModel CrearConfiguracion(
        IMediator mediador, NavigationStore navigationStore, IReadOnlyList<CajaDto>? cajas = null)
    {
        mediador.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso(cajas ?? []));
        return new ConfiguracionCajasViewModel(mediador, new SesionActual(), navigationStore);
    }

    private static async Task EsperarCargaAsync(ConfiguracionCajasViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Cajas.Count == 0 && vm.Aviso is null; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Cargar_SinCajas_AvisaVacio()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearConfiguracion(mediador, navigationStore, cajas: []);
        await EsperarCargaAsync(vm);

        Assert.Empty(vm.Cajas);
        Assert.Equal("No hay equipos registrados.", vm.Aviso);
    }

    [Fact]
    public async Task CrearCaja_SinNombre_InformaErrorEnPantalla()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearConfiguracion(mediador, navigationStore);
        vm.NombreNuevaCaja = "   ";

        await vm.CrearCajaCommand.ExecuteAsync(null);

        Assert.Equal("Escriba el nombre del equipo.", vm.Error);
    }

    [Fact]
    public async Task CrearCaja_Valida_ConfirmaYCierraFormulario()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<CrearCaja>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearConfiguracion(mediador, navigationStore, [Caja()]);
        await EsperarCargaAsync(vm);
        vm.MostrarFormulario = true;
        vm.NombreNuevaCaja = "Caja 02";
        vm.SucursalId = Guid.NewGuid();

        await vm.CrearCajaCommand.ExecuteAsync(null);

        await mediador.Received(1).Send(Arg.Any<CrearCaja>(), Arg.Any<CancellationToken>());
        Assert.False(vm.MostrarFormulario);
    }

    [Fact]
    public async Task DesactivarCaja_SinSeleccion_InformaErrorEnPantalla()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearConfiguracion(mediador, navigationStore);

        await vm.DesactivarCajaCommand.ExecuteAsync(null);

        Assert.Equal("Elija un equipo para desactivar.", vm.Error);
    }

    [Fact]
    public async Task DesactivarCaja_Valida_LimpiaSeleccionYConfirma()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<DesactivarCaja>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearConfiguracion(mediador, navigationStore, [Caja()]);
        await EsperarCargaAsync(vm);
        vm.CajaSeleccionada = vm.Cajas[0];

        await vm.DesactivarCajaCommand.ExecuteAsync(null);

        var modal =
            Assert.IsType<SICAFIN.Desktop.ViewModels.Dialogs.ConfirmationDialogViewModel>(navigationStore
                .CurrentModalViewModel);
        modal.ConfirmCommand.Execute(null);

        for (int i = 0; i < 50 && vm.CajaSeleccionada is not null; i++)
        {
            await Task.Delay(25);
        }

        await mediador.Received(1).Send(Arg.Any<DesactivarCaja>(), Arg.Any<CancellationToken>());
        Assert.Null(vm.CajaSeleccionada);
    }
}
