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
        MontoMaximo: 20000m, PlazoMaximoMeses: 36, RequiereGarante: requiereGarante, Activo: true);

    private static CreditoSolicitudViewModel CrearSolicitud(
        IMediator mediador, NavigationStore navigationStore, ProductoCreditoDto? producto = null)
    {
        mediador.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso(
                producto is null ? [] : [producto]));
        return new CreditoSolicitudViewModel(
            mediador, new SesionActual(), navigationStore, Substitute.For<IDialogService>());
    }

    private static async Task EsperarProductosAsync(CreditoSolicitudViewModel vm)
    {
        for (int i = 0; i < 200 && vm.Productos.Count == 0; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task Registrar_SinSolicitante_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal("Debe seleccionar un socio solicitante.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task Registrar_SinProducto_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, producto: null);
        vm.SocioSolicitante = Socio();

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Debe seleccionar una línea de crédito regulada por la SEPS.",
            navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task Registrar_MontoFueraDeRango_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        vm.SocioSolicitante = Socio();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 999999m;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("El monto debe estar entre", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Registrar_PlazoInvalido_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        vm.SocioSolicitante = Socio();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 5000m;
        vm.PlazoMeses = 99;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("El plazo debe ser de 1 a 36 meses", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Registrar_ProductoExigeGaranteSinGarantes_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto(requiereGarante: true));
        vm.SocioSolicitante = Socio();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 5000m;
        vm.PlazoMeses = 12;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("exige al menos un garante solidario", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Registrar_Valida_NavegaAPrestamos()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SolicitarCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearSolicitud(mediador, navigationStore, Producto());
        vm.SocioSolicitante = Socio();
        await EsperarProductosAsync(vm);
        vm.ProductoId = vm.Productos[0].Id;
        vm.MontoSolicitado = 5000m;
        vm.PlazoMeses = 12;

        await vm.RegistrarCommand.ExecuteAsync(null);

        Assert.Contains("Lista para revisión gerencial", navigationStore.NotificationMessage, StringComparison.Ordinal);
    }
}
