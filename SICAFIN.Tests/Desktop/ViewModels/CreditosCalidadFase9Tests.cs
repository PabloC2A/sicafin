using SICAFIN.Desktop.Presentation;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Creditos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class CreditosCalidadFase9Tests
{
    [Theory]
    [InlineData("aprobar", false)]
    [InlineData("aprobar", true)]
    [InlineData("rechazar", false)]
    [InlineData("rechazar", true)]
    [InlineData("desembolsar", false)]
    [InlineData("desembolsar", true)]
    public async Task Aprobacion_ConfirmacionNoSobreviveReactivacionOSesion(string accion, bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CreditoFase7Datos.Sesion();
        var vm = new CreditoAprobacionViewModel(m, s, nav) { Credito = CreditoFase7Datos.Credito(accion == "desembolsar" ? "Aprobado" : "Solicitado"), MotivoRechazo = "Ingresos insuficientes" };
        var medio = AhorrosCalidadFase7Datos.Banco(); vm.MediosPago.Add(medio); vm.MedioPagoDesembolsoId = medio.Id;
        if (accion == "aprobar") await vm.AprobarCommand.ExecuteAsync(null);
        else if (accion == "rechazar") await vm.RechazarCommand.ExecuteAsync(null);
        else await vm.DesembolsarCommand.ExecuteAsync(null);
        var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.Empty(m.ReceivedCalls());
    }

    [Theory]
    [InlineData("aprobacion", false)]
    [InlineData("aprobacion", true)]
    [InlineData("ficha", false)]
    [InlineData("ficha", true)]
    [InlineData("cobranza", false)]
    [InlineData("cobranza", true)]
    public async Task ConsultaDeOtraSesion_NoPublicaCreditoNiError(string pantalla, bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CreditoFase7Datos.Sesion(); var credito = CreditoFase7Datos.Credito();
        var pendiente = new TaskCompletionSource<Resultado<CreditoDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerCredito>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var aprobacion = new CreditoAprobacionViewModel(m, s, nav);
        var ficha = new CreditoFichaViewModel(m, s, Substitute.For<SICAFIN.Application.Reporting.IServicioReportes>(), nav, Substitute.For<IDialogService>());
        var cobranza = new CreditoCobranzaViewModel(m, s, nav);
        Task carga;
        if (pantalla == "aprobacion") { aprobacion.Inicializar(new(credito.Id)); carga = aprobacion.CargaActual; }
        else if (pantalla == "ficha") { ficha.CargarPorId(credito.Id); carga = ficha.CargaActual; }
        else { cobranza.Inicializar(new(credito.Id)); carga = cobranza.CargaActual; }
        s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("respuesta tardía")); else pendiente.SetResult(Resultado<CreditoDto>.Exitoso(credito));
        await carga;
        Assert.Null(aprobacion.Credito); Assert.Null(ficha.Credito); Assert.Null(cobranza.Credito);
        Assert.False(aprobacion.HayErrorCarga); Assert.False(ficha.HayErrorCarga); Assert.False(cobranza.HayErrorCarga); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cobro_ConfirmacionNoSobreviveReactivacionOSesion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CreditoFase7Datos.Sesion();
        var vm = new CreditoCobranzaViewModel(m, s, nav) { Credito = CreditoFase7Datos.Credito("Activo"), MontoCobro = 20m, Referencia = "TRX-1024" };
        var medio = AhorrosCalidadFase7Datos.Banco(); vm.MediosPago.Add(medio); vm.MedioPagoId = medio.Id;
        await vm.ConfirmarCobroCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null); Assert.Empty(m.ReceivedCalls());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetiroDeGarante_ConfirmacionNoSobreviveSesionOCambioDeIdaYVuelta(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CreditoFase7Datos.Sesion();
        var vm = CreditoFase7Datos.Cartera(m, nav, s); await vm.CargaActual;
        var credito = CreditoFase7Datos.Credito() with { Garantes = [new(Guid.NewGuid(), "Lucía Andrade", "1710034065", 100m)] }; vm.Credito = credito;
        await vm.Garantes.RetirarGaranteCommand.ExecuteAsync(Assert.Single(vm.Garantes.FilasGarantes)); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Credito = CreditoFase7Datos.Credito(); vm.Credito = credito; }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is RetirarGarante);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GestionYReestructuras_TardiasNoPublicanDatosNiErroresEnOtraSesion(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CreditoFase7Datos.Sesion();
        var vm = CreditoFase7Datos.Cartera(m, nav, s); await vm.CargaActual; var credito = CreditoFase7Datos.Credito("Activo"); vm.Credito = credito;
        var g = new TaskCompletionSource<Resultado<GestionCarteraDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var r = new TaskCompletionSource<Resultado<IReadOnlyList<SolicitudReestructuraDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerGestionCartera>(), Arg.Any<CancellationToken>()).Returns(g.Task);
        m.Send(Arg.Any<ListarSolicitudesReestructura>(), Arg.Any<CancellationToken>()).Returns(r.Task);
        var gestion = vm.GestionCredito.CargarGestionAsync(CancellationToken.None); var solicitudes = vm.Reestructura.CargarSolicitudesAsync(CancellationToken.None);
        s.Iniciar(s.Sesion! with { });
        if (excepcion) { g.SetException(new InvalidOperationException("gestión anterior")); r.SetException(new InvalidOperationException("reestructura anterior")); }
        else { g.SetResult(Resultado<GestionCarteraDto>.Exitoso(new(credito.Id, null, "Anterior", [], [], [], []))); r.SetResult(Resultado<IReadOnlyList<SolicitudReestructuraDto>>.Exitoso([new(Guid.NewGuid(), credito.Id, "ExtensionPlazo", 3, 0, null, "Acuerdo", "Solicitada", "operador", new(2026, 11, 15))])); }
        await Task.WhenAll(gestion, solicitudes);
        Assert.Null(vm.GestionCredito.Gestion); Assert.Empty(vm.Reestructura.Solicitudes); Assert.Null(vm.Reestructura.ErrorSolicitudes); Assert.False(nav.HayNotificacionAbierta);
    }

    [Fact]
    public async Task Solicitud_SelectorAnteriorNoAgregaGaranteAOtroSolicitante()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = CreditoFase7Datos.Sesion(); var d = Substitute.For<IDialogService>();
        m.Send(Arg.Any<ListarProductosCredito>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoCreditoDto>>.Exitoso([]));
        Action<SocioOperativoDto>? seleccionar = null;
        d.When(x => x.MostrarSelectorSocio(Arg.Any<Action<SocioOperativoDto>>(), Arg.Any<string?>())).Do(c => seleccionar = c.Arg<Action<SocioOperativoDto>>());
        var vm = new CreditoSolicitudViewModel(m, s, nav, d); await vm.CargaActual; vm.SocioSolicitante = SociosFase6Datos.Cliente().AOperativo();
        vm.AbrirSelectorGaranteCommand.Execute(null); vm.SocioSolicitante = vm.SocioSolicitante with { Id = Guid.NewGuid() };
        Assert.NotNull(seleccionar); seleccionar(SociosFase6Datos.Cliente("Andrés").AOperativo()); Assert.Empty(vm.Garantes);
    }
    [Fact]
    public async Task Gestion_SoloConsultaNoOfreceNiEnviaMutaciones()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = CreditoFase7Datos.Cartera(m, nav, CreditoFase7Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.CreditosConsultar));
        await vm.CargaActual; vm.Credito = CreditoFase7Datos.Credito("Activo"); m.ClearReceivedCalls();
        var g = vm.GestionCredito; g.BuroFuente = "Central crediticia"; g.BuroScore = 710;
        g.PausaDesde = new(2026, 11, 15); g.PausaHasta = new(2026, 12, 15); g.MotivoPausa = "Acuerdo de pago";
        g.CarteraOrigenId = Guid.NewGuid(); g.CarteraDestinoId = Guid.NewGuid(); g.MotivoReasignacionCartera = "Redistribución";
        Assert.False(g.RegistrarBuroCommand.CanExecute(null)); Assert.False(g.RegistrarPausaCommand.CanExecute(null));
        Assert.False(g.ReasignarCarteraCommand.CanExecute(null)); Assert.False(g.AnularCargoCreditoCommand.CanExecute(0));
        await g.RegistrarBuroCommand.ExecuteAsync(null); await g.RegistrarPausaCommand.ExecuteAsync(null);
        await g.ReasignarCarteraCommand.ExecuteAsync(null); await g.AnularCargoCreditoCommand.ExecuteAsync(0);
        await g.ExonerarCargoCreditoCommand.ExecuteAsync(0); await g.AplicarCargoCreditoCommand.ExecuteAsync(null); await g.ReasignarOficialCommand.ExecuteAsync(null);
        Assert.Empty(m.ReceivedCalls()); Assert.Null(nav.CurrentModalViewModel);
    }

    [Theory]
    [InlineData("Desembolso", SICAFIN.Domain.Creditos.MomentoCargoCredito.Desembolso)]
    [InlineData("Cuota", SICAFIN.Domain.Creditos.MomentoCargoCredito.Cuota)]
    [InlineData("Vencimiento", SICAFIN.Domain.Creditos.MomentoCargoCredito.Vencimiento)]
    public async Task Cargo_EnvioConservaElCodigoDeCadaMomento(string codigo, SICAFIN.Domain.Creditos.MomentoCargoCredito esperado)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = CreditoFase7Datos.Cartera(m, nav); await vm.CargaActual;
        var credito = CreditoFase7Datos.Credito("Activo"); vm.Credito = credito; var g = vm.GestionCredito;
        var cargo = new SICAFIN.Application.Catalogos.Dtos.CargoDto(Guid.NewGuid(), "Gestión de cobranza", 5m, "Credito", "Vencimiento", false, null, true);
        g.CargosCatalogo.Add(cargo); g.CargoCreditoCatalogoId = cargo.Id; g.CargoCreditoMonto = 5m; g.CargoCreditoCuota = 1; g.CargoCreditoMomento = codigo;
        m.Send(Arg.Any<AplicarCargoCredito>(), Arg.Any<CancellationToken>()).Returns(Resultado<int>.Fallido(DomainError.Invalid("Operación rechazada")));
        await g.AplicarCargoCreditoCommand.ExecuteAsync(null);
        await m.Received(1).Send(Arg.Is<AplicarCargoCredito>(c => c.CreditoId == credito.Id && c.Momento == esperado && c.CuotaNumero == (codigo == "Cuota" ? 1 : (int?)null)), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cargo_CambiarDeCuotaAVencimientoRetiraElErrorQueYaNoAplica()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var vm = CreditoFase7Datos.Cartera(m, nav); await vm.CargaActual;
        vm.Credito = CreditoFase7Datos.Credito("Activo"); var g = vm.GestionCredito;
        var cargo = new SICAFIN.Application.Catalogos.Dtos.CargoDto(Guid.NewGuid(), "Cobranza", 5m, "Credito", "Vencimiento", false, null, true);
        g.CargosCatalogo.Add(cargo); g.CargoCreditoCatalogoId = cargo.Id; g.CargoCreditoMonto = 5m; g.CargoCreditoMomento = "Cuota";
        await g.AplicarCargoCreditoCommand.ExecuteAsync(null); Assert.False(g.AplicarCargoCreditoCommand.CanExecute(null));
        g.CargoCreditoMomento = "Vencimiento"; Assert.True(g.AplicarCargoCreditoCommand.CanExecute(null)); Assert.False(g.HasErrors);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AplicarCargoCredito);
    }

}
