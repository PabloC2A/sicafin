using MediatR;
using NSubstitute;
using SICAFIN.Application.Caja.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Desktop.ViewModels.Ventanilla;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class CajaCalidadFase10Datos
{
    public static SesionActual Sesion(params string[] permisos)
    {
        var s = new SesionActual();
        s.Iniciar(new SesionDto(Guid.NewGuid(), "valeria.rios", "Valeria Ríos", Guid.NewGuid(), "Cajero", permisos.Length == 0 ? [Permisos.AhorrosOperar] : permisos, new(2026, 11, 15, 8, 0, 0)));
        return s;
    }
    public static TurnoCajaDto Turno() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new(2026, 11, 15, 8, 0, 0), "denis.ruiz", 500m, 650m, "Abierto", null, null, null, null, []) { OperadorUsuario = "valeria.rios" };
    public static void Catalogos(IMediator m)
    {
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CajaDto>>.Exitoso([new(Guid.NewGuid(), "Caja central", null, Guid.NewGuid(), true, null, null)]));
        m.Send(Arg.Any<ListarPersonal>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<PersonalDto>>.Exitoso([new(Guid.NewGuid(), "Valeria", "Ríos", "Valeria Ríos", "1710034065", "0991234567", null, Guid.NewGuid(), false, "Cajera", null, Guid.NewGuid(), true)]));
    }
}

public sealed class CajaCalidadFase10Tests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task ConsultaDeTurno_DeOtraSesionNoPublicaDatosNiErrores(bool arqueo, bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CajaCalidadFase10Datos.Sesion();
        var pendiente = new TaskCompletionSource<Resultado<TurnoCajaDto?>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        ConsultaTurnoViewModelBase vm = arqueo ? new CajaArqueoViewModel(m, s, nav) : new VentanillaViewModel(m, s, nav);
        s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("respuesta anterior")); else pendiente.SetResult(Resultado<TurnoCajaDto?>.Exitoso(CajaCalidadFase10Datos.Turno()));
        await vm.CargaActual; Assert.Null(vm.TurnoAbierto); Assert.False(vm.HayErrorCarga); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Apertura_ConfirmacionNoSobreviveSesionOReactivacion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); CajaCalidadFase10Datos.Catalogos(m); using var nav = new NavigationStore(); var s = CajaCalidadFase10Datos.Sesion();
        var vm = new CajaAperturaViewModel(m, s, nav); await vm.CargaActual; vm.FondoInicial = 500m;
        await vm.AbrirCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AbrirTurno);
    }

    [Fact]
    public async Task Apertura_CambioDeEquipoTrasRevisarNoAbreOtraCaja()
    {
        var m = Substitute.For<IMediator>(); CajaCalidadFase10Datos.Catalogos(m); using var nav = new NavigationStore();
        var vm = new CajaAperturaViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual; vm.FondoInicial = 500m;
        await vm.AbrirCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.CajaId = Guid.NewGuid(); dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AbrirTurno);
    }

    [Fact]
    public async Task Apertura_ConfirmacionDeUnUsoYMarcaAplicadaBloqueanReenvio()
    {
        var m = Substitute.For<IMediator>(); CajaCalidadFase10Datos.Catalogos(m); using var nav = new NavigationStore();
        m.Send(Arg.Any<AbrirTurno>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        var vm = new CajaAperturaViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual; vm.FondoInicial = 500m;
        var caja = vm.CajaId; var cajero = vm.CajeroId;
        await vm.AbrirCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.FondoInicial = 1000m; dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        await vm.AbrirCommand.ExecuteAsync(null);
        await m.Received(1).Send(Arg.Is<AbrirTurno>(c => c.CajaId == caja && c.PersonalId == cajero && c.SaldoInicial == 500m), Arg.Any<CancellationToken>());
        Assert.False(vm.AbrirCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cierre_ConfirmacionNoSobreviveSesionOReactivacion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CajaCalidadFase10Datos.Sesion();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(CajaCalidadFase10Datos.Turno()));
        var vm = new CajaArqueoViewModel(m, s, nav); await vm.CargaActual; vm.ConteoFisico = 650m;
        await vm.CerrarCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        dialogo.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CerrarTurno);
    }

    [Theory]
    [InlineData("saldo")]
    [InlineData("turno")]
    [InlineData("cerrado")]
    public async Task Cierre_CambioTrasRevisarExigeActualizarElArqueo(string cambio)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var turno = CajaCalidadFase10Datos.Turno();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        var vm = new CajaArqueoViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual; vm.ConteoFisico = 650m;
        await vm.CerrarCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        var actual = cambio == "saldo" ? turno with { SaldoSistema = 700m } : cambio == "turno" ? turno with { Id = Guid.NewGuid() } : null;
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(actual));
        dialogo.ConfirmCommand.Execute(null);
        Assert.True(vm.HayErrorCarga); Assert.False(vm.CerrarCommand.CanExecute(null));
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CerrarTurno);
    }

    [Fact]
    public async Task Arqueo_ConteoDeUnTurnoNoSeReutilizaEnOtro()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(CajaCalidadFase10Datos.Turno()));
        var vm = new CajaArqueoViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual;
        vm.Denominaciones[0].Cantidad = 6; vm.ConteoFisico = 600m;
        vm.TurnoAbierto = CajaCalidadFase10Datos.Turno();
        Assert.Null(vm.ConteoFisico); Assert.Equal(0m, vm.TotalDenominaciones);
    }

    [Fact]
    public async Task MovimientoAplicado_RecargaFallidaConservaSaldoPeroBloqueaOtroMovimiento()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var turno = CajaCalidadFase10Datos.Turno();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno), Resultado<TurnoCajaDto?>.Fallido(DomainError.Invalid("Sin conexión")));
        m.Send(Arg.Any<RegistrarMovimientoTurno>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(Guid.NewGuid()));
        var vm = new VentanillaViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual; vm.MontoMovimiento = 50m;
        await vm.RegistrarMovimientoCommand.ExecuteAsync(null); vm.MontoMovimiento = 50m;
        await vm.RegistrarMovimientoCommand.ExecuteAsync(null);
        Assert.Same(turno, vm.TurnoAbierto); Assert.True(vm.HayErrorCarga); Assert.False(vm.RegistrarMovimientoCommand.CanExecute(null));
        await m.Received(1).Send(Arg.Any<RegistrarMovimientoTurno>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task MovimientoPendiente_NoAdmiteOtraInvocacionDirecta()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(CajaCalidadFase10Datos.Turno()));
        var pendiente = new TaskCompletionSource<Resultado<Guid>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<RegistrarMovimientoTurno>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new VentanillaViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual; vm.MontoMovimiento = 50m;
        var primera = vm.RegistrarMovimientoCommand.ExecuteAsync(null); await vm.RegistrarMovimientoCommand.ExecuteAsync(null);
        pendiente.SetResult(Resultado<Guid>.Exitoso(Guid.NewGuid())); await primera;
        await m.Received(1).Send(Arg.Any<RegistrarMovimientoTurno>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SoloConsulta_NoAbreNiMueveNiCierraCaja()
    {
        var m = Substitute.For<IMediator>(); CajaCalidadFase10Datos.Catalogos(m); using var nav = new NavigationStore(); var s = CajaCalidadFase10Datos.Sesion(Permisos.AhorrosConsultar);
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(CajaCalidadFase10Datos.Turno()));
        var apertura = new CajaAperturaViewModel(m, s, nav); var caja = new VentanillaViewModel(m, s, nav); var arqueo = new CajaArqueoViewModel(m, s, nav);
        await Task.WhenAll(apertura.CargaActual, caja.CargaActual, arqueo.CargaActual);
        apertura.FondoInicial = 500m; caja.MontoMovimiento = 50m; arqueo.ConteoFisico = 650m;
        Assert.False(apertura.AbrirCommand.CanExecute(null)); Assert.False(caja.RegistrarMovimientoCommand.CanExecute(null)); Assert.False(arqueo.CerrarCommand.CanExecute(null));
        await apertura.AbrirCommand.ExecuteAsync(null); await caja.RegistrarMovimientoCommand.ExecuteAsync(null); await arqueo.CerrarCommand.ExecuteAsync(null);
        Assert.Null(nav.CurrentModalViewModel);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AbrirTurno or CerrarTurno or RegistrarMovimientoTurno);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Historial_RespuestaDeOtraSesionNoPublicaTurnosNiError(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); CajaCalidadFase10Datos.Catalogos(m); using var nav = new NavigationStore(); var s = CajaCalidadFase10Datos.Sesion();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<TurnoCajaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarTurnos>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new CajaHistorialViewModel(m, s, nav); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("historial anterior")); else pendiente.SetResult(Resultado<IReadOnlyList<TurnoCajaDto>>.Exitoso([CajaCalidadFase10Datos.Turno()]));
        await vm.CargaActual; Assert.Empty(vm.Turnos); Assert.False(vm.HayErrorCarga); Assert.False(nav.HayNotificacionAbierta);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CatalogosDeApertura_DeOtraSesionNoPublicanDatosNiErrores(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CajaCalidadFase10Datos.Sesion();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CajaDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarCajas>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new CajaAperturaViewModel(m, s, nav); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("catálogo anterior")); else pendiente.SetResult(Resultado<IReadOnlyList<CajaDto>>.Exitoso([new(Guid.NewGuid(), "Caja antigua", null, Guid.NewGuid(), true, null, null)]));
        await vm.CargaActual;
        Assert.Empty(vm.Cajas); Assert.Empty(vm.Cajeros); Assert.False(vm.HayErrorCarga); Assert.False(vm.AbrirCommand.CanExecute(null)); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task CierreAplicado_NoReenviaYConservaElConteoRevisado()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var turno = CajaCalidadFase10Datos.Turno();
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        m.Send(Arg.Any<CerrarTurno>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(turno.Id));
        var vm = new CajaArqueoViewModel(m, CajaCalidadFase10Datos.Sesion(), nav); await vm.CargaActual; vm.ConteoFisico = 645m;
        await vm.CerrarCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.ConteoFisico = 650m; dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        await vm.CerrarCommand.ExecuteAsync(null);
        await m.Received(1).Send(Arg.Is<CerrarTurno>(c => c.TurnoId == turno.Id && c.SaldoConteo == 645m
            && c.SaldoSistemaRevisado == turno.SaldoSistema), Arg.Any<CancellationToken>());
        Assert.Null(vm.TurnoAbierto); Assert.False(vm.CerrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cierre_ConsultaFallidaNoInformaUnCambioDeTurno()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var turno = CajaCalidadFase10Datos.Turno();
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(
            Resultado<TurnoCajaDto?>.Exitoso(turno),
            Resultado<TurnoCajaDto?>.Fallido(DomainError.Invalid("Sin conexión")),
            Resultado<TurnoCajaDto?>.Exitoso(turno));
        var vm = new CajaArqueoViewModel(mediador, CajaCalidadFase10Datos.Sesion(), nav);
        await vm.CargaActual;
        vm.ConteoFisico = 645m;

        await vm.CerrarCommand.ExecuteAsync(null);
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);

        Assert.Equal("No se pudo actualizar el turno. Vuelve a consultar antes de operar.", vm.ErrorCarga);
        Assert.Same(turno, vm.TurnoAbierto);
        Assert.False(vm.CerrarCommand.CanExecute(null));
        await mediador.DidNotReceive().Send(Arg.Any<CerrarTurno>(), Arg.Any<CancellationToken>());

        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.False(vm.HayErrorCarga);
        Assert.True(vm.CerrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Cierre_ConflictoAlGuardarExigeVolverAConsultar()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var turno = CajaCalidadFase10Datos.Turno();
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        mediador.Send(Arg.Any<CerrarTurno>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(DomainError.Conflict("El saldo del turno cambió.")));
        var vm = new CajaArqueoViewModel(mediador, CajaCalidadFase10Datos.Sesion(), nav);
        await vm.CargaActual;
        vm.ConteoFisico = 645m;

        await vm.CerrarCommand.ExecuteAsync(null);
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);

        Assert.True(vm.HayErrorCarga);
        Assert.False(vm.CerrarCommand.CanExecute(null));
        Assert.Same(turno, vm.TurnoAbierto);
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.False(vm.HayErrorCarga);
        Assert.True(vm.CerrarCommand.CanExecute(null));
    }

}
