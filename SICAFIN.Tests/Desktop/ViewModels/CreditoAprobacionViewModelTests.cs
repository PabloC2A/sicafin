using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditoAprobacionViewModelTests
{
    private static CreditoDto Credito(string estado) => new(
        Id: Guid.NewGuid(), NumeroCredito: "CRE-01-000123", ClienteId: Guid.NewGuid(),
        ProductoCreditoId: Guid.NewGuid(), MontoSolicitado: 5000m, MontoAprobado: 5000m,
        TasaAnual: 15.60m, PlazoMeses: 24, Estado: estado,
        FechaSolicitud: new DateOnly(2026, 3, 1), FechaAprobacion: null,
        FechaDesembolso: null, SaldoCapital: 5000m,
        Cuotas: [], Garantes: [], Garantias: [], Transacciones: []);

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static TurnoCajaDto Turno() => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0), AbiertoPor: "cajero1",
        SaldoInicial: 500m, SaldoSistema: 500m, Estado: "Abierto",
        CierreEn: null, CerradoPor: null, SaldoConteo: null, Diferencia: null, Movimientos: []);

    private static CreditoAprobacionViewModel CrearAprobacion(
        IMediator mediador, NavigationStore navigationStore, CreditoDto credito, TurnoCajaDto? turno)
    {
        var vm = new CreditoAprobacionViewModel(mediador, CreditoFase7Datos.Sesion(), navigationStore);
        vm.Credito = credito;
        vm.MediosPago.Add(Efectivo());
        vm.MedioPagoDesembolsoId = vm.MediosPago[0].Id;
        vm.TurnoActivo = turno;
        return vm;
    }

    [Theory]
    [InlineData("Solicitado", true)]
    [InlineData("Aprobado", false)]
    [InlineData("Activo", false)]
    public void PuedeAprobar_SoloSolicitado_EvaluaCorrectamente(string estado, bool esperado)
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito(estado), Turno());

        Assert.Equal(esperado, vm.PuedeAprobar);
        Assert.Equal(estado == "Aprobado", vm.PuedeDesembolsar);
    }

    [Fact]
    public async Task Aprobar_SinCredito_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = new CreditoAprobacionViewModel(mediador, CreditoFase7Datos.Sesion(), navigationStore);

        await vm.AprobarCommand.ExecuteAsync(null);

        Assert.Equal("Elija un crédito para aprobar.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Aprobar_EstadoNoSolicitado_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Activo"), Turno());

        await vm.AprobarCommand.ExecuteAsync(null);

        Assert.Contains("Solo se aprueban operaciones en estado 'Solicitado'", navigationStore.MensajeNotificacion,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Aprobar_Solicitado_ExitoConfirmaAprobacion()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<AprobarCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Solicitado"), Turno());

        await vm.AprobarCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<AprobarCredito>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Contains("aprobada con éxito", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rechazar_SinMotivo_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Solicitado"), Turno());
        vm.MotivoRechazo = "   ";

        await vm.RechazarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Indique por qué se rechaza.",
            Assert.Single(vm.GetErrors("MotivoRechazo")));
        Assert.False(vm.RechazarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Rechazar_BotonSeRehabilitaAlCorregirMotivo()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Solicitado"), Turno());
        vm.MotivoRechazo = "   ";

        await vm.RechazarCommand.ExecuteAsync(null);
        vm.MotivoRechazo = "Capacidad de pago insuficiente";

        Assert.True(vm.RechazarCommand.CanExecute(null));
        Assert.False(vm.HasErrors);
    }

    [Fact]
    public async Task Rechazar_ConMotivo_ExitoConfirmaRechazo()
    {
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<RechazarCredito>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Solicitado"), Turno());
        vm.MotivoRechazo = "Capacidad de pago insuficiente";

        await vm.RechazarCommand.ExecuteAsync(null);

        var confirmacion = Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
        await mediador.DidNotReceive().Send(Arg.Any<RechazarCredito>(), Arg.Any<CancellationToken>());
        confirmacion.ConfirmCommand.Execute(null);
        for (var i = 0; i < 100 && string.IsNullOrWhiteSpace(navigationStore.MensajeNotificacion); i++)
            await Task.Delay(10);

        Assert.Contains("rechazada", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Desembolsar_EfectivoSinTurno_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Aprobado"), turno: null);

        Assert.True(vm.NecesitaTurnoDesembolso);

        await vm.DesembolsarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Para entregar efectivo en ventanilla se necesita un turno de caja abierto.",
            navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Desembolsar_Valido_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearAprobacion(mediador, navigationStore, Credito("Aprobado"), Turno());

        await vm.DesembolsarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }
}
