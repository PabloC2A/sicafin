using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class AhorrosCalidadFase7Datos
{
    public static MedioPagoDto Banco() => new(Guid.NewGuid(), "Transferencia bancaria", null, false, 1, true);
    public static void Preparar(IMediator m, CuentaAhorroDto cuenta, MedioPagoDto medio)
    {
        m.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
        m.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([medio]));
        m.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(null));
        m.Send(Arg.Any<ConsultarSocioOperativo>(), Arg.Any<CancellationToken>()).Returns(Resultado<SocioOperativoDto>.Exitoso((SociosFase6Datos.Cliente() with { Id = cuenta.ClienteId }).AOperativo()));
        m.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([cuenta]));
        m.Send(Arg.Any<ListarProductosAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoAhorroDto>>.Exitoso([
            new(cuenta.ProductoAhorroId, "Ahorro familiar", null, "Vista", 2m, 0m, null, true, Estado: "Activo")]));
        m.Send(Arg.Any<ListarCargosCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CargoCuentaAhorroDto>>.Exitoso([]));
        m.Send(Arg.Any<ListarCargos>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CargoDto>>.Exitoso([]));
    }
}

public sealed class AhorrosCalidadFase7Tests
{
    [Fact]
    public async Task Solicitud_NoApruebaDesdeUnaConfirmacionDeLaSesionAnterior()
    {
        var m = Substitute.For<IMediator>(); var cuenta = AhorroFase5Datos.Cuenta() with { Estado = "PendienteAprobacion" };
        AhorrosCalidadFase7Datos.Preparar(m, cuenta, AhorrosCalidadFase7Datos.Banco());
        m.Send(Arg.Any<ListarSolicitudesCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([cuenta]));
        using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion(SICAFIN.Domain.Seguridad.Permisos.AhorrosAprobar);
        var vm = new AhorroSolicitudesViewModel(m, sesion, nav); await vm.CargaActual;
        await vm.AprobarCommand.ExecuteAsync(Assert.Single(vm.Solicitudes));
        var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        sesion.Iniciar(sesion.Sesion! with { }); modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AprobarCuentaAhorro);
    }

    [Fact]
    public void DpfVencido_NoLiquidaConLaConfirmacionDeOtraSesion()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion();
        var cuenta = AhorroFase5Datos.Cuenta() with { PlazoDias = 90, FechaApertura = FechaFija.Defecto.Hoy.AddDays(-91), FechaVencimiento = FechaFija.Defecto.Hoy.AddDays(-1) };
        var vm = new AhorroFichaViewModel(m, sesion, nav, FechaFija.Defecto, new DialogService(m, nav)) { Cuenta = cuenta };
        vm.LiquidarDpfCommand.Execute(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        sesion.Iniciar(sesion.Sesion! with { }); modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is LiquidarDpf);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsultaDeOperacion_DeOtraSesionNoPublicaCuentaNiError(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); var cuenta = AhorroFase5Datos.Cuenta(); AhorrosCalidadFase7Datos.Preparar(m, cuenta, AhorrosCalidadFase7Datos.Banco());
        var pendiente = new TaskCompletionSource<Resultado<CuentaAhorroDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion(); var vm = new AhorroOperacionViewModel(m, sesion, nav);
        vm.NumeroCuentaBusqueda = cuenta.NumeroCuenta; var carga = vm.BuscarCuentaCommand.ExecuteAsync(null);
        sesion.Iniciar(sesion.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("fallo tardío"));
        else pendiente.SetResult(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
        await carga;
        Assert.Null(vm.Cuenta); Assert.False(vm.HayErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmacionDeDeposito_NoSirveTrasReactivarOAutenticarDeNuevo(bool cambiarSesion)
    {
        var m = Substitute.For<IMediator>(); var cuenta = AhorroFase5Datos.Cuenta(); var medio = AhorrosCalidadFase7Datos.Banco(); AhorrosCalidadFase7Datos.Preparar(m, cuenta, medio);
        using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion(); var vm = new AhorroOperacionViewModel(m, sesion, nav);
        vm.Inicializar(new(cuenta.NumeroCuenta, true)); await vm.CargaActual;
        vm.MontoOperacion = 15m; vm.MedioPagoId = medio.Id; vm.Referencia = "TRX-0824";
        await vm.ConfirmarCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (cambiarSesion) sesion.Iniciar(sesion.Sesion! with { });
        else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is DepositarAhorro);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ficha_UnaConsultaAnteriorNoSustituyeCuentaOTitularActual(bool titularPendiente)
    {
        var m = Substitute.For<IMediator>(); var primera = AhorroFase5Datos.Cuenta(); var segunda = AhorroFase5Datos.Cuenta("AHO-01-000002");
        var medio = AhorrosCalidadFase7Datos.Banco(); AhorrosCalidadFase7Datos.Preparar(m, segunda, medio);
        var pendiente = new TaskCompletionSource<Resultado<CuentaAhorroDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var titular = new TaskCompletionSource<Resultado<SocioOperativoDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (titularPendiente)
        {
            m.Send(Arg.Is<ObtenerCuentaAhorro>(q => q.NumeroCuenta == primera.NumeroCuenta), Arg.Any<CancellationToken>()).Returns(Resultado<CuentaAhorroDto>.Exitoso(primera));
            m.Send(Arg.Is<ConsultarSocioOperativo>(q => q.ClienteId == primera.ClienteId), Arg.Any<CancellationToken>()).Returns(titular.Task);
        }
        else m.Send(Arg.Is<ObtenerCuentaAhorro>(q => q.NumeroCuenta == primera.NumeroCuenta), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        using var nav = new NavigationStore(); var vm = new AhorroFichaViewModel(m, AhorroFase5Datos.Sesion(), nav, FechaFija.Defecto, new DialogService(m, nav));
        vm.CargarPorNumero(primera.NumeroCuenta); var anterior = vm.CargaActual;
        vm.CargarPorNumero(segunda.NumeroCuenta); await vm.CargaActual;
        if (titularPendiente) titular.SetResult(Resultado<SocioOperativoDto>.Exitoso((SociosFase6Datos.Cliente() with { Id = primera.ClienteId }).AOperativo()));
        else pendiente.SetResult(Resultado<CuentaAhorroDto>.Exitoso(primera));
        await anterior;
        Assert.Equal(segunda.Id, vm.Cuenta?.Id); Assert.Equal(segunda.ClienteId, vm.SocioTitular?.Id);
        Assert.All(vm.CuentasDelSocio, c => Assert.Equal(segunda.ClienteId, c.ClienteId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfirmacionDeTransferencia_SeInvalidaConLaVidaOSesion(bool cambiarSesion)
    {
        var m = Substitute.For<IMediator>(); var origen = AhorroFase5Datos.Cuenta(); var destino = AhorroFase5Datos.Cuenta("AHO-01-000002");
        using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion();
        var vm = new AhorroTransferenciaViewModel(m, sesion, nav) { CuentaOrigen = origen, CuentaDestino = destino, Monto = 10m };
        await vm.ConfirmarCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (cambiarSesion) sesion.Iniciar(sesion.Sesion! with { });
        else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is TransferirEntreCuentasAhorro);
    }

    [Fact]
    public async Task Capitalizacion_NoSeEjecutaDesdeUnaSesionAnteriorDelMismoUsuario()
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var sesion = AhorroFase5Datos.Sesion();
        var vm = new AhorroMantenimientoViewModel(m, sesion, nav) { Cuenta = AhorroFase5Datos.Cuenta() };
        await vm.CapitalizarCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        sesion.Iniciar(sesion.Sesion! with { }); modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is CapitalizarInteresConRetencion);
    }

    [Fact]
    public void SelectorDeLibreta_NoEntregaLaSeleccionDespuesDeCerrar()
    {
        using var nav = new NavigationStore(); var cuenta = AhorroFase5Datos.Cuenta(); var seleccionadas = 0;
        var vm = new LibretaSelectorViewModel([cuenta], true, nav, _ => seleccionadas++) { Seleccionada = cuenta };
        nav.ShowModal(vm); nav.CloseModal(); vm.ContinuarCommand.Execute(null);
        Assert.Equal(0, seleccionadas);
    }
}
