using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class AporteFase6Datos
{
    public static SesionActual Sesion(params string[] permisos)
    {
        var s = new SesionActual();
        s.Iniciar(new SesionDto(Guid.NewGuid(), "cajero", "Prueba", Guid.NewGuid(), "Prueba",
            permisos.Length == 0 ? [Permisos.AhorrosOperar, Permisos.AhorrosConsultar, Permisos.ContabilidadRegistrar] : permisos, DateTime.UtcNow)); return s;
    }
    public static CuentaAporteDto Cuenta() => new(Guid.NewGuid(), "APO-01-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 10m, 5, 50m, "Activa", new(2026, 10, 3), []);
    public static FilaExcedenteDto Fila() => new(Guid.NewGuid(), "APO-01-000001", Guid.NewGuid(), 5, 12m);
    public static CuentaAhorroDto Ahorro(Guid cliente) => new(Guid.NewGuid(), "AHO-01-000001", cliente, Guid.NewGuid(), Guid.NewGuid(), 0m, 100m, "Activa", new(2026, 10, 3), new(2026, 10, 3), null, null, [], SaldoDisponible: 100m);
}

public sealed class AporteFase6ViewModelTests
{
    [Fact]
    public async Task ContabilidadSinPermisoDeAhorros_NoAbreSelectorDeLibretas()
    {
        var mediador = Substitute.For<IMediator>();
        using var nav = new NavigationStore();
        var vm = new AporteMantenimientoViewModel(mediador, AporteFase6Datos.Sesion(Permisos.ContabilidadRegistrar), nav, FechaFija.Defecto);
        var fila = AporteFase6Datos.Fila();
        vm.CuentasConExcedente.Add(fila);

        vm.PrepararPagoEnAhorroCommand.Execute(fila);

        Assert.True(vm.MostrarPermisoLibretasRequerido);
        Assert.False(vm.PuedePagarDividendoEnAhorro);
        Assert.Null(vm.CuentaExcedenteSeleccionada);
        await mediador.DidNotReceive().Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Selector_CambioDeSocio_DescartaRespuestaAnteriorYExigeElegirDestino()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var a = AporteFase6Datos.Fila(); var b = AporteFase6Datos.Fila();
        var primera = new TaskCompletionSource<Resultado<IReadOnlyList<CuentaAhorroDto>>>();
        mediator.Send(Arg.Is<ListarCuentasAhorro>(q => q.ClienteId == a.ClienteId), Arg.Any<CancellationToken>()).Returns(primera.Task);
        var destinoB = AporteFase6Datos.Ahorro(b.ClienteId);
        mediator.Send(Arg.Is<ListarCuentasAhorro>(q => q.ClienteId == b.ClienteId), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([destinoB, AporteFase6Datos.Ahorro(a.ClienteId), destinoB with { FechaVencimiento = new(2027, 1, 1) }]));
        var vm = new AporteMantenimientoViewModel(mediator, AporteFase6Datos.Sesion(), nav, FechaFija.Defecto);
        vm.CuentasConExcedente.Add(a); vm.CuentasConExcedente.Add(b);
        vm.PrepararPagoEnAhorroCommand.Execute(a); var cargaA = vm.CargaActual;
        vm.PrepararPagoEnAhorroCommand.Execute(b); await vm.CargaActual;
        primera.SetResult(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([AporteFase6Datos.Ahorro(a.ClienteId)])); await cargaA;
        Assert.Equal(b, vm.CuentaExcedenteSeleccionada); Assert.Equal(destinoB, Assert.Single(vm.CuentasAhorroParaDividendo));
        Assert.Null(vm.CuentaAhorroDividendoSeleccionada); Assert.False(vm.PagarDividendoEnAhorroCommand.CanExecute(null));
        vm.CuentaAhorroDividendoSeleccionada = destinoB; Assert.True(vm.PagarDividendoEnAhorroCommand.CanExecute(null));
    }

    [Fact]
    public async Task Selector_Error_NoSePresentaComoAusenciaDeLibretas()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        mediator.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Fallido(DomainError.Invalid("Sin conexión")));
        var vm = new AporteMantenimientoViewModel(mediator, AporteFase6Datos.Sesion(), nav, FechaFija.Defecto);
        var fila = AporteFase6Datos.Fila(); vm.CuentasConExcedente.Add(fila); vm.PrepararPagoEnAhorroCommand.Execute(fila); await vm.CargaActual;
        Assert.True(vm.HayErrorCuentasAhorro); Assert.False(vm.MostrarSinCuentasAhorroParaDividendo);
        Assert.False(vm.PagarDividendoEnAhorroCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DividendoEnAhorro_NoSeReenviaSiFallaLaRecarga(bool rechazo)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var fila = AporteFase6Datos.Fila(); var ahorro = AporteFase6Datos.Ahorro(fila.ClienteId);
        mediator.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([ahorro]));
        mediator.Send(Arg.Any<ListarCuentasConExcedente>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaExcedenteDto>>.Exitoso([fila]), Resultado<IReadOnlyList<FilaExcedenteDto>>.Fallido(DomainError.Invalid("Recarga caída")));
        mediator.Send(Arg.Any<PagarDividendoACuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<decimal>.Exitoso(12m));
        if (rechazo) mediator.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<CuentaAhorroDto>.Fallido(DomainError.Invalid("Consulta caída")));
        else mediator.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns<Task<Resultado<CuentaAhorroDto>>>(_ => throw new InvalidOperationException("Caída"));
        var vm = new AporteMantenimientoViewModel(mediator, AporteFase6Datos.Sesion(), nav, FechaFija.Defecto); vm.CuentasConExcedente.Add(fila);
        vm.PrepararPagoEnAhorroCommand.Execute(fila); await vm.CargaActual; vm.CuentaAhorroDividendoSeleccionada = ahorro;
        await vm.PagarDividendoEnAhorroCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        await mediator.Received(1).Send(Arg.Is<PagarDividendoACuentaAhorro>(c => c.CuentaAporteId == fila.CuentaId && c.CuentaAhorroId == ahorro.Id), Arg.Any<CancellationToken>());
        Assert.True(vm.HayErrorExcedentes); Assert.Null(vm.CuentaExcedenteSeleccionada); Assert.Null(vm.UltimoAhorroAcreditado);
    }

    [Fact]
    public async Task Dividendo_CambioDeMontoTrasRevisar_ExigeActualizar()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var fila = AporteFase6Datos.Fila(); var ahorro = AporteFase6Datos.Ahorro(fila.ClienteId);
        mediator.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([ahorro]));
        mediator.Send(Arg.Any<ListarCuentasConExcedente>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<FilaExcedenteDto>>.Exitoso([fila with { ExcedentePorPagar = 24m }]));
        var vm = new AporteMantenimientoViewModel(mediator, AporteFase6Datos.Sesion(), nav, FechaFija.Defecto); vm.CuentasConExcedente.Add(fila);
        vm.PrepararPagoEnAhorroCommand.Execute(fila); await vm.CargaActual; vm.CuentaAhorroDividendoSeleccionada = ahorro;
        await vm.PagarDividendoEnAhorroCommand.ExecuteAsync(null); Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        await mediator.DidNotReceive().Send(Arg.Any<PagarDividendoACuentaAhorro>(), Arg.Any<CancellationToken>()); Assert.True(vm.HayErrorExcedentes);
    }

    [Fact]
    public async Task CompraPersistida_ConsultaFalla_NoUsaOtraCuentaNiFabricaComprobante()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var cuenta = AporteFase6Datos.Cuenta();
        mediator.Send(Arg.Any<ComprarCertificados>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(cuenta.Id));
        mediator.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([AporteFase6Datos.Cuenta()]));
        var vm = new AporteCompraViewModel(mediator, AporteFase6Datos.Sesion(), nav) { Cuenta = cuenta, Referencia = " REF ", Banco = " Banco " };
        var medio = Guid.NewGuid(); vm.MediosPago.Add(new(medio, "Transferencia", null, false, 1, true)); vm.MedioPagoId = medio;
        await vm.ConfirmarCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.Referencia = "OTRA"; vm.Certificados = 50; dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        await mediator.Received(1).Send(Arg.Is<ComprarCertificados>(c => c.CuentaId == cuenta.Id && c.Certificados == 1 && c.Referencia == "REF" && c.Banco == "Banco" && c.TurnoId == null), Arg.Any<CancellationToken>());
        Assert.True(vm.MostrarRecibo); Assert.False(vm.DatosReciboDisponibles); Assert.False(vm.MostrarCabeceraCuenta); Assert.Null(vm.UltimoMovimiento); Assert.Equal(Guid.Empty, vm.IdUltimoMovimiento);
        object? destino = null; nav.NavegacionSolicitada += (_, p) => destino = p;
        vm.NuevaOperacionCommand.Execute(null); Assert.Equal(cuenta.ClienteId, destino); Assert.True(vm.MostrarRecibo);
    }

    [Fact]
    public async Task SoloConsulta_NoPermiteMutacionesDirectas()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var sesion = AporteFase6Datos.Sesion(Permisos.AhorrosConsultar);
        var vm = new AporteMantenimientoViewModel(mediator, sesion, nav, FechaFija.Defecto) { Cuenta = AporteFase6Datos.Cuenta(), MontoTotalExcedentes = 12m };
        var fila = AporteFase6Datos.Fila(); vm.CuentasConExcedente.Add(fila);
        await vm.LiquidarCommand.ExecuteAsync(null); await vm.DistribuirExcedentesCommand.ExecuteAsync(null); await vm.PagarDividendoCommand.ExecuteAsync(fila);
        vm.PrepararPagoEnAhorroCommand.Execute(fila); await vm.PagarDividendoEnAhorroCommand.ExecuteAsync(null);
        Assert.Empty(mediator.ReceivedCalls()); Assert.Null(nav.CurrentModalViewModel);
    }
}
