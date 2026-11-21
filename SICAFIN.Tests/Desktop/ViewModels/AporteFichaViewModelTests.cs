using MediatR;
using NSubstitute;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AporteFichaViewModelTests
{
    [Fact]
    public async Task ConsultarNumeroSinListaPrevia_AbreCuentaYConservaTitularAnteNumeroInexistente()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var socio = Titular(); var cuenta = Cuenta() with { ClienteId = socio.Id };
        mediator.Send(Arg.Any<ObtenerCuentaAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAporteDto>.Exitoso(cuenta));
        mediator.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([cuenta]));
        mediator.Send(Arg.Any<ConsultarSocioOperativo>(), Arg.Any<CancellationToken>()).Returns(Resultado<SocioOperativoDto>.Exitoso(socio.AOperativo()));
        mediator.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        var vm = CrearFicha(mediator, nav);
        Assert.Empty(vm.CuentasDelSocio);
        vm.CargarPorNumero(cuenta.NumeroCuenta); await vm.CargaActual;
        Assert.Equal(cuenta.Id, vm.Cuenta?.Id); Assert.Equal(socio.Id, vm.SocioTitular?.Id);
        mediator.Send(Arg.Any<ObtenerCuentaAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAporteDto>.Fallido(DomainError.NotFound("Cuenta de aportes", "APO-01-999999")));
        vm.CargarPorNumero("APO-01-999999"); await vm.CargaActual;
        Assert.Equal(cuenta.Id, vm.Cuenta?.Id); Assert.Equal(socio.Id, vm.SocioTitular?.Id);
        Assert.True(vm.HayErrorConsulta); Assert.False(vm.PuedeOperar); vm.Desactivar();
    }

    private static CuentaAporteDto Cuenta() => new(
        Id: Guid.NewGuid(), NumeroCuenta: "APO-01-000001", ClienteId: Guid.NewGuid(),
        ProductoAporteId: Guid.NewGuid(), SucursalId: Guid.NewGuid(), ValorNominal: 10m,
        Certificados: 50, Total: 500m, Estado: "Activa",
        FechaApertura: new DateOnly(2026, 2, 1), Movimientos: []);

    private static ClienteDto Titular() => new(
        Id: Guid.NewGuid(), NumeroCliente: "CLI-01-000042", NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula", Nombres: "María", Apellidos: "Pérez",
        NombreCompleto: "María Pérez", FechaNacimiento: null, Genero: null, Estado: "Activo",
        Calle: null, Numero: null, Ciudad: "Quito", Provincia: "Pichincha",
        Telefono: null, Email: null, Celular: null, SucursalId: Guid.NewGuid(), OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5), Observaciones: null,
        FechaAprobacion: null, AprobadoPorUsuarioId: null, FechaRechazo: null,
        RechazadoPorUsuarioId: null, MotivoRechazo: null, FechaCierre: null,
        CerradoPorUsuarioId: null, MotivoCierre: null, Historial: [],
        Identificadores: [], Direcciones: [], Familiares: [],
        CreadoEn: DateTime.UtcNow);

    private static AporteFichaViewModel CrearFicha(
        IMediator mediador, NavigationStore navigationStore, IDialogService? dialogos = null)
        => new(mediador, AporteFase6Datos.Sesion(), navigationStore,
            dialogos ?? Substitute.For<IDialogService>());

    [Fact]
    public async Task Buscar_NumeroVacio_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.BusquedaNumeroCuenta = "   ";

        await vm.BuscarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Ingrese un número de cuenta de aportes o seleccione un socio con la lupa.",
            Assert.Single(vm.GetErrors("BusquedaNumeroCuenta")));
        Assert.False(vm.BuscarCommand.CanExecute(null));
    }

    [Fact]
    public async Task CargarPorSocio_Exito_PueblaCuentaYTitular()
    {
        var cuenta = Cuenta();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([cuenta]));
        mediador.Send(Arg.Any<ConsultarSocioOperativo>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<SocioOperativoDto>.Exitoso(Titular().AOperativo()));
        mediador.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.CargarPorSocio(Guid.NewGuid());
        for (int i = 0; i < 200 && vm.Cuenta is null; i++)
        {
            await Task.Delay(25);
        }

        Assert.NotNull(vm.Cuenta);
        Assert.Equal(cuenta.NumeroCuenta, vm.Cuenta.NumeroCuenta);
        Assert.Equal("María Pérez", vm.SocioTitular?.NombreCompleto);
        Assert.True(vm.PuedeOperar);
    }

    [Fact]
    public async Task CargarPorSocio_SinCuentas_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = CrearFicha(mediador, navigationStore);
        vm.CargarPorSocio(Guid.NewGuid());
        for (int i = 0; i < 200 && !navigationStore.HayNotificacionAbierta; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal(
            "El socio seleccionado no posee cuentas de aportación registradas.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public void AbrirSelectorSocio_PideDialogoAlServicio()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var dialogos = Substitute.For<IDialogService>();
        var vm = CrearFicha(mediador, navigationStore, dialogos);

        vm.AbrirSelectorSocioCommand.Execute(null);

        dialogos.Received(1).MostrarSelectorSocio(Arg.Any<Action<SocioOperativoDto>>(), Arg.Any<string>());
    }
}
