using SICAFIN.Desktop.Presentation;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditoSolicitudViewModelTests
{
    private static ClienteDto Socio(string estado = "Activo") => new(
        Id: Guid.NewGuid(), NumeroCliente: "CLI-01-000042", NumeroDocumento: "1710034065",
        TipoDocumento: "Cédula", Nombres: "María", Apellidos: "Pérez",
        NombreCompleto: "María Pérez", FechaNacimiento: null, Genero: null, Estado: estado,
        Calle: null, Numero: null, Ciudad: "Quito", Provincia: "Pichincha",
        Telefono: null, Email: null, Celular: null, SucursalId: Guid.NewGuid(), OficialId: null,
        FechaIngreso: new DateOnly(2026, 1, 5), Observaciones: null,
        FechaAprobacion: null, AprobadoPorUsuarioId: null, FechaRechazo: null,
        RechazadoPorUsuarioId: null, MotivoRechazo: null, FechaCierre: null,
        CerradoPorUsuarioId: null, MotivoCierre: null, Historial: [],
        Identificadores: [], Direcciones: [], Familiares: [],
        CreadoEn: DateTime.UtcNow);

    private static ProductoCreditoDto Producto(bool requiereGarante = false) => new(
        Id: Guid.NewGuid(), Nombre: "Microcrédito", Descripcion: null,
        TasaInteresAnual: 15.60m, TasaMoraAnual: 3m, MontoMinimo: 500m,
        MontoMaximo: 20000m, PlazoMaximoMeses: 36, RequiereGarante: requiereGarante, Activo: true,
        BaseMoraAnualDias: 365);

    private static CreditoSolicitudViewModel CrearSolicitud(
        IMediator mediador, NavigationStore navigationStore, ProductoCreditoDto? producto = null)
    {
        mediador.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso(
                producto is null ? [] : [producto]));
        return new CreditoSolicitudViewModel(
            mediador, CreditoFase7Datos.Sesion(), navigationStore, Substitute.For<IDialogService>());
    }

    private static async Task EsperarProductosAsync(CreditoSolicitudViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Productos.Count == 0; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Registrar_SinSolicitante_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija el socio.",
            Assert.Single(vm.GetErrors("SocioSolicitante")));
        Assert.Equal("Elija el socio.", vm.ErrorSocioSolicitante);
        await mediador.DidNotReceive().Send(Arg.Any<SolicitarCredito>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Registrar_SinProducto_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, producto: null);
        vm.SocioSolicitante = Socio().AOperativo();

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Elija el tipo de crédito (lista oficial).",
            Assert.Single(vm.GetErrors("ProductoId")));
    }

    [Fact]
    public async Task Registrar_MontoFueraDeRango_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        vm.SocioSolicitante = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 999999m;

        Assert.True(vm.CondicionesFueraDeRango);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains(
            "El monto debe estar entre",
            Assert.IsType<string>(Assert.Single(vm.GetErrors("MontoSolicitado"))),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Registrar_PlazoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        vm.SocioSolicitante = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 5000m;
        vm.PlazoMeses = 99;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains(
            "El plazo debe ser de 1 a 36 meses",
            Assert.IsType<string>(Assert.Single(vm.GetErrors("PlazoMeses"))),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Registrar_ProductoExigeGaranteSinGarantes_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto(requiereGarante: true));
        vm.SocioSolicitante = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 5000m;
        vm.PlazoMeses = 12;

        Assert.True(vm.FaltaGaranteRequerido);

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains(
            "exige al menos un garante solidario",
            Assert.IsType<string>(Assert.Single(vm.GetErrors("Garantes"))),
            StringComparison.Ordinal);
        Assert.Contains(
            "exige al menos un garante solidario",
            vm.ErrorGarantes,
            StringComparison.Ordinal);

        vm.Garantes.Add(new GaranteSolicitudItem(Guid.NewGuid(), "Garante Uno", "0102030405", 5000m));
        Assert.False(vm.FaltaGaranteRequerido);
    }

    [Fact]
    public async Task Registrar_BotonSeDeshabilitaConErroresYSeRehabilitaAlCorregir()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;

        Assert.True(vm.RegistrarCommand.CanExecute(null));

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.False(vm.RegistrarCommand.CanExecute(null));

        vm.SocioSolicitante = Socio().AOperativo();

        Assert.True(vm.RegistrarCommand.CanExecute(null));
        Assert.False(vm.HasErrors);
    }

    [Fact]
    public async Task Registrar_Valida_NavegaAPrestamos()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SolicitarCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        vm.SocioSolicitante = Socio().AOperativo();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 5000m;
        vm.PlazoMeses = 12;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("Lista para revisión gerencial", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }
}
