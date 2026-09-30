using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditoCarteraViewModelTests
{
    private static CreditoDto Credito(
        Guid? id = null,
        string estado = "Activo",
        IReadOnlyList<GaranteDto>? garantes = null) => new(
        Id: id ?? Guid.NewGuid(),
        NumeroCredito: "CRE-01-000123",
        ClienteId: Guid.NewGuid(),
        ProductoCreditoId: Guid.NewGuid(),
        MontoSolicitado: 5000m,
        MontoAprobado: 5000m,
        TasaAnual: 15.60m,
        PlazoMeses: 24,
        Estado: estado,
        FechaSolicitud: new DateOnly(2026, 3, 1),
        FechaAprobacion: new DateOnly(2026, 3, 5),
        FechaDesembolso: new DateOnly(2026, 3, 6),
        SaldoCapital: 4200m,
        Cuotas: [],
        Garantes: garantes ?? [],
        Garantias: [],
        Transacciones: []);

    private static GaranteDto Garante() => new(
        ClienteId: Guid.NewGuid(), Nombres: "Juan Garante", Cedula: "0923456784", MontoGarantia: 5000m);

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static CreditoCarteraViewModel CrearViewModel(
        IMediator mediador, NavigationStore navigationStore, MedioPagoDto[]? medios = null,
        FilaCarteraDto[]? cartera = null)
    {
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso(medios ?? []));
        mediador.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([]));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediador.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso(cartera ?? []));
        return new CreditoCarteraViewModel(
            mediador, new SesionActual(), Substitute.For<IServicioReportes>(), navigationStore);
    }

    private static async Task EsperarCargaAsync(CreditoCarteraViewModel vm, int mediosEsperados)
    {
        for (int i = 0; i < 200 && vm.MediosPago.Count != mediosEsperados; i++)
        {
            await Task.Delay(25);
        }
    }

    [Theory]
    [InlineData("Activo", true)]
    [InlineData("Vencido", false)]
    [InlineData("Cancelado", false)]
    public void PuedeReestructurar_SegunEstado_EvaluaCorrectamente(string estado, bool esperado)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(estado: estado);

        Assert.Equal(esperado, vm.PuedeReestructurar);
    }

    [Fact]
    public void TieneGarantes_SegunLista_EvaluaCorrectamente()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);

        Assert.False(vm.TieneGarantes);

        vm.Credito = Credito(garantes: [Garante()]);

        Assert.True(vm.TieneGarantes);
    }

    [Fact]
    public async Task SolicitarReestructura_SinCredito_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);

        await vm.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("Consulte un crédito activo primero.", navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task SolicitarReestructura_CreditoNoActivo_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(estado: "Vencido");

        await vm.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("El crédito está en estado 'Vencido'. Solo se reestructuran créditos activos con saldo.",
            navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task SolicitarReestructura_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito();
        vm.MotivoReestructura = "  ";

        await vm.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("Debe ingresar la justificación técnica de la reestructuración.",
            Assert.Single(vm.GetErrors("MotivoReestructura")));
        Assert.False(vm.SolicitarReestructuraCommand.CanExecute(null));
    }

    [Fact]
    public async Task SolicitarReestructura_Exito_MuestraExitoYLimpiaMotivo()
    {
        var credito = Credito();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<SolicitarReestructura>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        mediador.Send(Arg.Any<ListarSolicitudesReestructura>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<SolicitudReestructuraDto>>.Exitoso([]));
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = credito;
        vm.MotivoReestructura = "Pérdida de empleo del socio";

        await vm.SolicitarReestructuraCommand.ExecuteAsync(null);

        Assert.Equal("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).",
            navigationStore.NotificationMessage);
        Assert.Equal(string.Empty, vm.MotivoReestructura);
        Assert.Empty(vm.Solicitudes);
    }

    [Fact]
    public async Task EjecutarGarante_SinGarantes_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(garantes: []);

        await vm.EjecutarGaranteCommand.ExecuteAsync(null);

        Assert.Equal("El crédito no posee garantes solidarios para ejecutar.",
            navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task EjecutarGarante_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.Credito = Credito(garantes: [Garante()]);
        vm.MontoEjecucionGarante = 0m;

        await vm.EjecutarGaranteCommand.ExecuteAsync(null);

        Assert.Equal("El monto a ejecutar debe ser mayor a $ 0.00.",
            Assert.Single(vm.GetErrors("MontoEjecucionGarante")));
        Assert.False(vm.EjecutarGaranteCommand.CanExecute(null));
    }

    [Fact]
    public async Task EjecutarGarante_EfectivoSinTurno_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, medios: [Efectivo()]);
        await EsperarCargaAsync(vm, 1);
        vm.Credito = Credito(garantes: [Garante()]);
        vm.MontoEjecucionGarante = 500m;
        vm.IndiceGarante = 0;
        vm.TurnoActivo = null;

        await vm.EjecutarGaranteCommand.ExecuteAsync(null);

        Assert.Equal("El cobro en efectivo necesita un turno de caja abierto.",
            navigationStore.NotificationMessage);
    }

    [Fact]
    public async Task RechazarSolicitud_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.MotivoRechazo = "  ";

        await vm.RechazarSolicitudCommand.ExecuteAsync(Guid.NewGuid());

        Assert.Equal("Escriba el motivo del rechazo antes de rechazar la solicitud.",
            Assert.Single(vm.GetErrors("MotivoRechazo")));
        Assert.False(navigationStore.IsModalOpen);
        Assert.False(vm.RechazarSolicitudCommand.CanExecute(Guid.NewGuid()));
    }

    [Fact]
    public async Task RechazarSolicitud_ConMotivo_MuestraConfirmacion()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore);
        vm.MotivoRechazo = "Sin sustento técnico";

        await vm.RechazarSolicitudCommand.ExecuteAsync(Guid.NewGuid());

        Assert.True(navigationStore.IsModalOpen);
        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    private static FilaCarteraDto FilaMora(int i) => new(
        CreditoId: Guid.NewGuid(),
        NumeroCredito: $"CRE-01-{i:000000}",
        ClienteId: Guid.NewGuid(),
        SaldoCapital: 1000m + i,
        DiasMora: 30 + i,
        Rango: "31-60",
        TotalAdeudado: 1100m + i);

    private static async Task EsperarCarteraAsync(CreditoCarteraViewModel vm, int filasEsperadas)
    {
        for (int i = 0; i < 200 && vm.TotalItems != filasEsperadas; i++)
        {
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task CarteraVencida_PaginaOchoFilas_DeDiez()
    {
        var filas = Enumerable.Range(1, 10).Select(FilaMora).ToArray();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, cartera: filas);
        await EsperarCarteraAsync(vm, filasEsperadas: 10);

        Assert.Equal(10, vm.TotalItems);
        Assert.Equal(2, vm.TotalPages);
        Assert.Equal(8, vm.DisplayedItems.Count);
        Assert.Equal("CRE-01-000001", vm.DisplayedItems[0].NumeroCredito);

        vm.NextPageCommand.Execute(null);

        Assert.Equal(2, vm.DisplayedItems.Count);
        Assert.Equal("CRE-01-000009", vm.DisplayedItems[0].NumeroCredito);
    }

    [Fact]
    public async Task CarteraVencida_Busqueda_FiltraPorNumero()
    {
        var filas = Enumerable.Range(1, 10).Select(FilaMora).ToArray();
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, cartera: filas);
        await EsperarCarteraAsync(vm, filasEsperadas: 10);

        vm.SearchText = "000002";

        Assert.Equal(1, vm.TotalItems);
        Assert.Single(vm.DisplayedItems);
    }

    [Fact]
    public async Task OrdenarPor_DiasMora_OrdenaAscendenteYDescendente()
    {
        var filas = new[]
        {
            FilaMora(3),
            FilaMora(1),
            FilaMora(2),
        };
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearViewModel(mediador, navigationStore, cartera: filas);
        await EsperarCarteraAsync(vm, filasEsperadas: 3);

        vm.OrdenarPorCommand.Execute("DiasMora");

        Assert.Equal(31, vm.DisplayedItems[0].DiasMora);
        Assert.Equal(33, vm.DisplayedItems[2].DiasMora);

        vm.OrdenarPorCommand.Execute("DiasMora");

        Assert.Equal(33, vm.DisplayedItems[0].DiasMora);
        Assert.False(vm.OrdenAscendente);
    }
}
