using SICAFIN.Desktop.Presentation;
using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Comandos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Application.Productos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AportesCalidadFase8Tests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Compra_ConsultaDeOtraSesionNoPublicaCuentaNiError(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var s = AporteFase6Datos.Sesion(); var cuenta = AporteFase6Datos.Cuenta();
        var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CuentaAporteDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new AporteCompraViewModel(m, s, nav); vm.Inicializar(new(cuenta.NumeroCuenta, cuenta.ClienteId));
        s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("respuesta tardía"));
        else pendiente.SetResult(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([cuenta]));
        await vm.CargaActual;
        Assert.Null(vm.Cuenta); Assert.False(vm.HayErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Compra_ConfirmacionNoSobreviveReactivacionOSesion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = AporteFase6Datos.Sesion();
        var vm = new AporteCompraViewModel(m, s, nav) { Cuenta = AporteFase6Datos.Cuenta(), Referencia = "TRX-1024" };
        var medio = AhorrosCalidadFase7Datos.Banco(); vm.MediosPago.Add(medio); vm.MedioPagoId = medio.Id;
        await vm.ConfirmarCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is ComprarCertificados);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Apertura_ConfirmacionNoUsaOtroSocioOSesion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = AporteFase6Datos.Sesion();
        m.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        var vm = new AporteAperturaViewModel(m, s, nav, new DialogService(m, nav)); await vm.CargaActual;
        vm.Socio = SociosFase6Datos.Cliente().AOperativo();
        var producto = new ProductoAporteDto(Guid.NewGuid(), "Capital social", null, 10m, 1, true);
        vm.Productos.Add(producto); vm.ProductoId = producto.Id;
        await vm.RegistrarCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else vm.Socio = vm.Socio with { Id = Guid.NewGuid() };
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is AbrirCuentaAporte);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ficha_ConsultaTardiaNoReemplazaCuentaDeLaNuevaBusqueda(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = AporteFase6Datos.Sesion();
        var anterior = AporteFase6Datos.Cuenta(); var actual = AporteFase6Datos.Cuenta() with { NumeroCuenta = "APO-01-000002" };
        var pendiente = new TaskCompletionSource<Resultado<CuentaAporteDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Is<ObtenerCuentaAporte>(q => q.NumeroCuenta == anterior.NumeroCuenta), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        m.Send(Arg.Is<ObtenerCuentaAporte>(q => q.NumeroCuenta == actual.NumeroCuenta), Arg.Any<CancellationToken>()).Returns(Resultado<CuentaAporteDto>.Exitoso(actual));
        m.Send(Arg.Any<ListarCuentasAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<CuentaAporteDto>>.Exitoso([actual]));
        m.Send(Arg.Any<ListarProductosAporte>(), Arg.Any<CancellationToken>()).Returns(Resultado<IReadOnlyList<ProductoAporteDto>>.Exitoso([]));
        var titular = (SociosFase6Datos.Cliente() with { Id = actual.ClienteId }).AOperativo();
        m.Send(Arg.Any<ConsultarSocioOperativo>(), Arg.Any<CancellationToken>()).Returns(Resultado<SocioOperativoDto>.Exitoso(titular));
        var vm = new AporteFichaViewModel(m, s, nav, new DialogService(m, nav));
        vm.CargarPorNumero(anterior.NumeroCuenta); var primera = vm.CargaActual;
        vm.CargarPorNumero(actual.NumeroCuenta); await vm.CargaActual;
        if (excepcion) pendiente.SetException(new InvalidOperationException("consulta anterior")); else pendiente.SetResult(Resultado<CuentaAporteDto>.Exitoso(anterior));
        await primera;
        Assert.Equal(actual.Id, vm.Cuenta?.Id); Assert.False(vm.HayErrorConsulta); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dividendo_DestinoTardioNoPublicaDatosDeOtraSesion(bool excepcion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = AporteFase6Datos.Sesion();
        var fila = AporteFase6Datos.Fila(); var pendiente = new TaskCompletionSource<Resultado<IReadOnlyList<CuentaAhorroDto>>>(TaskCreationOptions.RunContinuationsAsynchronously);
        m.Send(Arg.Any<ListarCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(pendiente.Task);
        var vm = new AporteMantenimientoViewModel(m, s, nav, FechaFija.Defecto); vm.CuentasConExcedente.Add(fila);
        vm.PrepararPagoEnAhorroCommand.Execute(fila); s.Iniciar(s.Sesion! with { });
        if (excepcion) pendiente.SetException(new InvalidOperationException("destino anterior")); else pendiente.SetResult(Resultado<IReadOnlyList<CuentaAhorroDto>>.Exitoso([AporteFase6Datos.Ahorro(fila.ClienteId)]));
        await vm.CargaActual;
        Assert.False(vm.CargandoCuentasAhorro); Assert.Empty(vm.CuentasAhorroParaDividendo); Assert.Null(vm.CuentaAhorroDividendoSeleccionada); Assert.False(vm.HayErrorCuentasAhorro); Assert.False(nav.HayNotificacionAbierta);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Distribucion_ConfirmacionNoSobreviveReactivacionOSesion(bool sesion)
    {
        var m = Substitute.For<IMediator>(); using var nav = new NavigationStore(); var s = AporteFase6Datos.Sesion();
        var vm = new AporteMantenimientoViewModel(m, s, nav, FechaFija.Defecto) { MontoTotalExcedentes = 1250m };
        await vm.DistribuirExcedentesCommand.ExecuteAsync(null); var modal = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        if (sesion) s.Iniciar(s.Sesion! with { }); else { vm.Desactivar(); vm.Activar(); }
        modal.ConfirmCommand.Execute(null);
        Assert.DoesNotContain(m.ReceivedCalls(), c => c.GetArguments().FirstOrDefault() is DistribuirExcedentes);
    }
}
