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
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class CreditoFase7Datos
{
    public static SesionActual Sesion(params string[] permisos)
    {
        var s = new SesionActual(); s.Iniciar(new SesionDto(Guid.NewGuid(), "operador", "Prueba", Guid.NewGuid(), "Prueba",
            permisos.Length == 0 ? [Permisos.CreditosConsultar, Permisos.CreditosSolicitar, Permisos.CreditosAprobar, Permisos.CreditosDesembolsar, Permisos.AhorrosOperar] : permisos, DateTime.UtcNow)); return s;
    }
    public static CreditoDto Credito(string estado = "Solicitado") => new(Guid.NewGuid(), "CRE-01-000001", Guid.NewGuid(), Guid.NewGuid(), 100m, 100m, 0m, 6, estado,
        new(2026, 10, 3), null, null, 100m, [], [], [], []);
    public static TurnoCajaDto Turno() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "operador", 1000m, 1000m, "Abierto", null, null, null, null, []);
    public static CreditoCarteraViewModel Cartera(IMediator mediator, NavigationStore nav, SesionActual? sesion = null)
    {
        mediator.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([]));
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        mediator.Send(Arg.Any<ListarCarteraVencida>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaCarteraDto>>.Exitoso([]));
        return new(mediator, sesion ?? Sesion(), Substitute.For<IServicioReportes>(), nav);
    }
}

public sealed class CreditoFase7ViewModelTests
{
    [Fact]
    public async Task Ficha_BusquedaSinCoincidencia_ConservaContextoPeroBloqueaCobroAnterior()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = new CreditoFichaViewModel(mediator, CreditoFase7Datos.Sesion(), Substitute.For<IServicioReportes>(), nav, Substitute.For<IDialogService>())
        { Credito = CreditoFase7Datos.Credito("Activo"), BusquedaNumeroCredito = "CRE-01-999999" };
        var anterior = vm.Credito;
        await vm.BuscarCommand.ExecuteAsync(null);
        var navegaciones = 0; nav.NavegacionSolicitada += (_, _) => navegaciones++;
        vm.CobrarCommand.Execute(null);
        Assert.Same(anterior, vm.Credito); Assert.True(vm.HayErrorCarga); Assert.False(vm.PuedeCobrar); Assert.Equal(0, navegaciones);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Retiro_UsaIndiceOriginalDeFilaOrdenada_ConservaHistorialYNoReenvia(bool fallaRecarga)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = CreditoFase7Datos.Cartera(mediator, nav); await vm.CargaActual;
        var z = new GaranteDto(Guid.NewGuid(), "Zulu", "1710034065", 100m) { Id = Guid.NewGuid(), IndiceOriginal = 0 };
        var a = new GaranteDto(Guid.NewGuid(), "Ana", "1101010104", 50m) { Id = Guid.NewGuid(), IndiceOriginal = 1 };
        var original = CreditoFase7Datos.Credito() with { Garantes = [z, a] }; vm.Credito = original;
        mediator.Send(Arg.Any<RetirarGarante>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(original.Id));
        mediator.Send(Arg.Any<ObtenerCredito>(), Arg.Any<CancellationToken>()).Returns(fallaRecarga
            ? Resultado<CreditoDto>.Fallido(DomainError.Invalid("Consulta caída")) : Resultado<CreditoDto>.Exitoso(original with { Garantes = [z, a with { Estado = "Retirado" }] }));
        var fila = vm.Garantes.FilasGarantes[0]; Assert.Equal("Ana", fila.Nombres);
        await vm.Garantes.RetirarGaranteCommand.ExecuteAsync(fila); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        await mediator.Received(1).Send(Arg.Is<RetirarGarante>(c => c.CreditoId == original.Id && c.IndiceGarante == 1), Arg.Any<CancellationToken>());
        Assert.Equal(2, vm.Credito!.Garantes.Count);
        if (fallaRecarga) { Assert.True(vm.HayErrorCredito); Assert.False(vm.Garantes.PuedeGestionarGarantes); }
        else { Assert.Equal("Retirado", vm.Credito.Garantes[1].Estado); Assert.Equal("Activo", vm.Credito.Garantes[0].Estado); }
    }
    [Fact]
    public async Task Retiro_CambioDeCreditoTrasRevisar_NoEnviaComando()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = CreditoFase7Datos.Cartera(mediator, nav); await vm.CargaActual;
        vm.Credito = CreditoFase7Datos.Credito() with { Garantes = [new(Guid.NewGuid(), "Ana", "1101010104", 100m)] };
        await vm.Garantes.RetirarGaranteCommand.ExecuteAsync(vm.Garantes.FilasGarantes[0]); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.Credito = CreditoFase7Datos.Credito(); modal.ConfirmCommand.Execute(null);
        await mediator.DidNotReceive().Send(Arg.Any<RetirarGarante>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task AltaGarante_ConservaTipoIdentidadYMontoConfirmados()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = CreditoFase7Datos.Cartera(mediator, nav); await vm.CargaActual;
        vm.Credito = CreditoFase7Datos.Credito(); vm.Garantes.GaranteExterno = true; vm.Garantes.NombresGaranteExterno = "Ana"; vm.Garantes.CedulaGaranteExterno = "1101010104"; vm.Garantes.MontoNuevaGarantia = 50m;
        mediator.Send(Arg.Any<AgregarGarante>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Fallido(DomainError.Invalid("Rechazo de prueba")));
        await vm.Garantes.AgregarGaranteCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.Garantes.NombresGaranteExterno = "Otra"; vm.Garantes.CedulaGaranteExterno = "Otra"; vm.Garantes.MontoNuevaGarantia = 99m; modal.ConfirmCommand.Execute(null);
        await mediator.Received(1).Send(Arg.Is<AgregarGarante>(c => c.MontoGarantia == 50m && c.Nombres == "Ana" && c.Cedula == "1101010104"), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task CobroPersistido_ConsultaLanzaExcepcion_ConservaExitoSinReenvioNiSaldoObsoleto()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var credito = CreditoFase7Datos.Credito("Activo");
        var vm = new CreditoCobranzaViewModel(mediator, CreditoFase7Datos.Sesion(), nav) { Credito = credito, MontoCobro = 20m, Referencia = " REF ", Banco = " Banco " };
        var medio = Guid.NewGuid(); vm.MediosPago.Add(new(medio, "Transferencia", null, false, 1, true)); vm.MedioPagoId = medio;
        mediator.Send(Arg.Any<PagarCuota>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(credito.Id));
        mediator.Send(Arg.Any<ObtenerCredito>(), Arg.Any<CancellationToken>()).Returns<Task<Resultado<CreditoDto>>>(_ => throw new InvalidOperationException("Consulta caída"));
        await vm.ConfirmarCobroCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.PermitirExcedente = true; vm.Referencia = "OTRA"; modal.ConfirmCommand.Execute(null); modal.ConfirmCommand.Execute(null);
        await mediator.Received(1).Send(Arg.Is<PagarCuota>(c => c.Monto == 20m && !c.PermitirExcedente && c.Referencia == "REF" && c.Banco == "Banco" && c.TurnoId == null), Arg.Any<CancellationToken>());
        Assert.True(vm.MostrarRecibo); Assert.True(vm.HayErrorCarga); Assert.False(vm.MostrarCabeceraCredito); Assert.Null(vm.UltimoCobro); Assert.Equal(Guid.Empty, vm.IdUltimoCobro);
    }
    [Fact]
    public async Task Desembolso_TurnoCambiadoTrasRevisar_NoEnviaComando()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = new CreditoAprobacionViewModel(mediator, CreditoFase7Datos.Sesion(), nav) { Credito = CreditoFase7Datos.Credito("Aprobado"), TurnoActivo = CreditoFase7Datos.Turno() };
        var medio = Guid.NewGuid(); vm.MediosPago.Add(new(medio, "Efectivo", null, true, 1, true)); vm.MedioPagoDesembolsoId = medio;
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(CreditoFase7Datos.Turno()));
        await vm.DesembolsarCommand.ExecuteAsync(null); Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        await mediator.DidNotReceive().Send(Arg.Any<DesembolsarCredito>(), Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task SoloConsulta_NoPermiteRetiroNiCobroNiDesembolso()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var sesion = CreditoFase7Datos.Sesion(Permisos.CreditosConsultar);
        var vm = CreditoFase7Datos.Cartera(mediator, nav, sesion); await vm.CargaActual;
        vm.Credito = CreditoFase7Datos.Credito() with { Garantes = [new(Guid.NewGuid(), "Ana", "1101010104", 100m)] };
        await vm.Garantes.RetirarGaranteCommand.ExecuteAsync(vm.Garantes.FilasGarantes[0]);
        var cobranza = new CreditoCobranzaViewModel(mediator, sesion, nav) { Credito = CreditoFase7Datos.Credito("Activo"), MontoCobro = 20m };
        await cobranza.ConfirmarCobroCommand.ExecuteAsync(null);
        var aprobacion = new CreditoAprobacionViewModel(mediator, sesion, nav) { Credito = CreditoFase7Datos.Credito("Aprobado") }; await aprobacion.DesembolsarCommand.ExecuteAsync(null);
        Assert.Null(nav.CurrentModalViewModel); await mediator.DidNotReceive().Send(Arg.Any<RetirarGarante>(), Arg.Any<CancellationToken>()); await mediator.DidNotReceive().Send(Arg.Any<PagarCuota>(), Arg.Any<CancellationToken>());
    }
}
