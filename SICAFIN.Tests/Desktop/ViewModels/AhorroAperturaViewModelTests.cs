using SICAFIN.Desktop.Presentation;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AhorroAperturaViewModelTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AperturaConfirmada_FichaNoDisponible_NoEligeOtraCuentaNiRepiteAlta(bool excepcion)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = CrearApertura(mediator, nav, ProductoVista()); await vm.CargaActual;
        vm.Socio = Socio().AOperativo();
        mediator.Send(Arg.Any<AbrirCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        if (excepcion)
            mediator.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<Resultado<IReadOnlyList<CuentaAhorroDto>>>(new InvalidOperationException("Fallo ficticio")));
        else mediator.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([Cuenta(Guid.NewGuid())]));
        object? parametro = "Sin navegar";
        nav.NavegacionSolicitada += (_, p) => parametro = p;
        await vm.RegistrarCommand.ExecuteAsync(null);
        Assert.Null(parametro);
        Assert.Contains("La cuenta se creó", nav.MensajeNotificacion);
        Assert.False(vm.RegistrarCommand.CanExecute(null));
        await vm.RegistrarCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Any<AbrirCuentaAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Solicitar_NoRecibeDepositoYNoAbreCuentaDirectamente()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = CrearApertura(mediator, nav, ProductoVista()); await vm.CargaActual;
        vm.Socio = Socio().AOperativo(); vm.DepositoInicial = 50m; vm.EnviarAAprobacion = true;
        nav.PrepararAhorroRegistro(string.Empty, vm.Socio.Id, vm.ProductoId);
        mediator.Send(Arg.Any<SolicitarCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        await vm.RegistrarCommand.ExecuteAsync(null);
        Assert.Contains("al activar", vm.DepositoResumen);
        Assert.Null(nav.ObtenerAhorroRegistro(string.Empty, vm.Socio.Id));
        await mediator.Received(1).Send(Arg.Any<SolicitarCuentaAhorro>(), Arg.Any<CancellationToken>());
        await mediator.DidNotReceive().Send(Arg.Any<AbrirCuentaAhorro>(), Arg.Any<CancellationToken>());
    }
    private static ClienteDto Socio() => new(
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

    private static ProductoAhorroDto ProductoVista() => new(
        Id: Guid.NewGuid(), Nombre: "Ahorro a la vista", Descripcion: null, Tipo: "Vista",
        TasaInteresAnual: 3.5m, SaldoMinimoApertura: 0m, PlazoMeses: null, Activo: true);

    private static CuentaAhorroDto Cuenta(Guid id) => new(
        Id: id, NumeroCuenta: "AHO-01-000001", ClienteId: Guid.NewGuid(),
        ProductoAhorroId: Guid.NewGuid(), SucursalId: Guid.NewGuid(), TasaPactada: 3.5m,
        Saldo: 0m, Estado: "Activa", FechaApertura: new DateOnly(2026, 9, 28),
        FechaUltimoInteres: new DateOnly(2026, 9, 28), PlazoDias: null,
        FechaVencimiento: null, Movimientos: []);

    private static AhorroAperturaViewModel CrearApertura(
        IMediator mediador, NavigationStore navigationStore, ProductoAhorroDto? producto = null)
    {
        mediador.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso(
                producto is null ? [] : [producto]));
        return new AhorroAperturaViewModel(
            mediador, new SesionActual(), navigationStore, FechaFija.Defecto, Substitute.For<IDialogService>());
    }

    private static async Task EsperarProductosAsync(AhorroAperturaViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Productos.Count == 0; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Registrar_SinSocio_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore, ProductoVista());

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija el socio.",
            Assert.Single(vm.GetErrors("Socio")));
        Assert.False(vm.RegistrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Registrar_SinProducto_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore, producto: null);
        vm.Socio = Socio().AOperativo();

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija el tipo de ahorro.",
            Assert.Single(vm.GetErrors("ProductoId")));
    }

    [Fact]
    public async Task Registrar_DepositoNegativo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore, ProductoVista());
        vm.Socio = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.DepositoInicial = -10m;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "El depósito inicial no puede ser negativo.",
            Assert.Single(vm.GetErrors("DepositoInicial")));
    }

    [Fact]
    public async Task Registrar_BotonSeRehabilitaAlCorregirCampos()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore, ProductoVista());

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.False(vm.RegistrarCommand.CanExecute(null));

        vm.Socio = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;

        Assert.True(vm.RegistrarCommand.CanExecute(null));
        Assert.False(vm.HasErrors);
    }

    [Fact]
    public async Task Registrar_CuentaVistaSinDeposito_ExitoNavegaAFicha()
    {
        var nuevaId = Guid.NewGuid();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AbrirCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(nuevaId));
        mediador.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([Cuenta(nuevaId)]));
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore, ProductoVista());
        vm.Socio = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal("Libreta de ahorro creada exitosamente.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Registrar_ErrorNegocio_MuestraMensaje()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AbrirCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(new DomainError("AHORRO_MINIMO",
                "El depósito no cubre el saldo mínimo.")));
        using var navigationStore = new NavigationStore();
        var vm = CrearApertura(mediador, navigationStore, ProductoVista());
        vm.Socio = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal("El depósito no cubre el saldo mínimo.", navigationStore.MensajeNotificacion);
    }
}
