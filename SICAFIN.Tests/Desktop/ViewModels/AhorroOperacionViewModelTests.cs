using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Desktop.ViewModels;

public sealed class AhorroOperacionViewModelTests
{
    private static CuentaAhorroDto Cuenta(string estado = "Activa", decimal saldo = 1000m) => new(
        Id: Guid.NewGuid(),
        NumeroCuenta: "AHO-01-000001",
        ClienteId: Guid.NewGuid(),
        ProductoAhorroId: Guid.NewGuid(),
        SucursalId: Guid.NewGuid(),
        TasaPactada: 3.5m,
        Saldo: saldo,
        Estado: estado,
        FechaApertura: new DateOnly(2026, 1, 10),
        FechaUltimoInteres: new DateOnly(2026, 9, 1),
        PlazoDias: null,
        FechaVencimiento: null,
        Movimientos: []);

    private static MedioPagoDto Efectivo() => new(
        Id: Guid.NewGuid(), Nombre: "Efectivo", Descripcion: null, EsEfectivo: true, Orden: 1, Activo: true);

    private static MedioPagoDto Transferencia() => new(
        Id: Guid.NewGuid(), Nombre: "Transferencia", Descripcion: null, EsEfectivo: false, Orden: 2, Activo: true);

    private static TurnoCajaDto Turno() => new(
        Id: Guid.NewGuid(), CajaId: Guid.NewGuid(), PersonalId: Guid.NewGuid(),
        AperturaEn: new DateTime(2026, 9, 28, 8, 0, 0), AbiertoPor: "cajero1",
        SaldoInicial: 500m, SaldoSistema: 500m, Estado: "Abierto",
        CierreEn: null, CerradoPor: null, SaldoConteo: null, Diferencia: null, Movimientos: []);

    private static AhorroOperacionViewModel CrearOperacion(
        IMediator mediador, NavigationStore navigationStore, CuentaAhorroDto cuenta, MedioPagoDto medio,
        TurnoCajaDto? turno)
    {
        var vm = new AhorroOperacionViewModel(mediador, AhorroFase5Datos.Sesion(), navigationStore);
        vm.Cuenta = cuenta;
        vm.MediosPago.Add(medio);
        vm.MedioPagoId = medio.Id;
        vm.TurnoActivo = turno;
        return vm;
    }

    [Fact]
    public async Task Confirmar_SinCuenta_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, AhorroFase5Datos.Sesion(), navigationStore);

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal("Sin cuenta cargada para operar.", navigationStore.MensajeNotificacion);
    }

    [Fact]
    public async Task Confirmar_CuentaInactiva_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(estado: "Cerrada"), Efectivo(), Turno());
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Contains("No admite movimientos", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmar_MontoInvalido_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Efectivo(), Turno());
        vm.MontoOperacion = 0m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "El monto de la transacción debe ser mayor a $ 0.00.",
            Assert.Single(vm.GetErrors("MontoOperacion")));
        Assert.False(vm.ConfirmarCommand.CanExecute(null));
    }

    [Fact]
    public async Task Confirmar_EfectivoSinTurno_BloqueaPorReglaDeVentanilla()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Efectivo(), turno: null);
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Contains("no tiene un turno abierto asignado", navigationStore.MensajeNotificacion);
        Assert.Contains("otro cajero", navigationStore.MensajeNotificacion);
        await mediador.DidNotReceive().Send(Arg.Any<SICAFIN.Application.Ahorros.Comandos.DepositarAhorro>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Confirmar_NoEfectivoSinReferencia_MuestraErrorInline()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Transferencia(), turno: null);
        vm.MontoOperacion = 100m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Equal(
            "Para pagos sin efectivo escriba el número de referencia o comprobante.",
            Assert.Single(vm.GetErrors("Referencia")));
    }

    [Fact]
    public async Task Confirmar_RetiroConSaldoInsuficiente_MuestraError()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(saldo: 50m), Efectivo(), Turno());
        vm.EsDeposito = false;
        vm.MontoOperacion = 100m;

        Assert.True(vm.SaldoInsuficiente);

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.Contains("Saldo insuficiente", navigationStore.MensajeNotificacion, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Confirmar_DepositoValido_PideConfirmacionExplicita()
    {
        var mediador = Substitute.For<IMediator>();
        using var navigationStore = new NavigationStore();
        var vm = CrearOperacion(mediador, navigationStore, Cuenta(), Efectivo(), Turno());
        vm.MontoOperacion = 200m;

        await vm.ConfirmarCommand.ExecuteAsync(null);

        Assert.IsType<ConfirmationDialogViewModel>(navigationStore.CurrentModalViewModel);
    }

    [Fact]
    public async Task Inicializar_CargaCuentaMediosYTurno()
    {
        var cuenta = Cuenta();
        var efectivo = Efectivo();
        var turno = Turno();
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([efectivo, Transferencia()]));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        using var navigationStore = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, AhorroFase5Datos.Sesion(), navigationStore);

        vm.Inicializar(new AhorroOperacionParams("AHO-01-000001", EsDeposito: true));
        await vm.CargaActual;

        Assert.Equal("Depositar", vm.Titulo);
        Assert.NotNull(vm.Cuenta);
        Assert.Equal(efectivo.Id, vm.MedioPagoId);
        Assert.Equal("Turno de caja abierto", vm.TurnoTexto);
    }
    [Theory]
    [InlineData(true, "Depositar")]
    [InlineData(false, "Retirar")]
    public void Inicializar_SinCuenta_ConservaModoYEsperaSeleccion(bool deposito, string titulo)
    {
        var mediador = Substitute.For<IMediator>();
        using var store = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, AhorroFase5Datos.Sesion(), store);
        vm.Inicializar(new AhorroOperacionParams(string.Empty, deposito));
        Assert.Equal(titulo, vm.Titulo);
        Assert.False(vm.TieneCuenta);
        Assert.False(vm.MostrarFormulario);
        Assert.False(vm.ConfirmarCommand.CanExecute(null));
        Assert.Empty(mediador.ReceivedCalls());
    }

    [Fact]
    public async Task Buscar_AlSalir_IgnoraRespuestaTardiaSinPublicarCuenta()
    {
        var respuesta = new TaskCompletionSource<Resultado<CuentaAhorroDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var mediador = Substitute.For<IMediator>();
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(respuesta.Task);
        using var store = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, AhorroFase5Datos.Sesion(), store);
        vm.NumeroCuentaBusqueda = "AHO-01-000001";
        var consulta = vm.BuscarCuentaCommand.ExecuteAsync(null);
        vm.Desactivar();
        respuesta.SetResult(Resultado<CuentaAhorroDto>.Exitoso(Cuenta()));
        await consulta;
        Assert.Null(vm.Cuenta);
        Assert.False(vm.IsBusy);
        Assert.False(store.HayNotificacionAbierta);
        await mediador.DidNotReceive().Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Buscar_DesdeMenu_CargaContextoRealYConservaRetiro()
    {
        var mediador = Substitute.For<IMediator>();
        var cuenta = Cuenta();
        var efectivo = Efectivo();
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Exitoso(cuenta));
        mediador.Send(Arg.Any<ListarMediosPago>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<IReadOnlyList<MedioPagoDto>>.Exitoso([efectivo]));
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<TurnoCajaDto?>.Exitoso(Turno()));
        using var store = new NavigationStore();
        var vm = new AhorroOperacionViewModel(mediador, AhorroFase5Datos.Sesion(), store);
        vm.Inicializar(new AhorroOperacionParams(string.Empty, false));
        vm.NumeroCuentaBusqueda = "  AHO-01-000001  ";
        await vm.BuscarCuentaCommand.ExecuteAsync(null);
        Assert.Equal("Retirar", vm.Titulo);
        Assert.Same(cuenta, vm.Cuenta);
        Assert.True(vm.MostrarFormulario);
        Assert.Equal(efectivo.Id, vm.MedioPagoId);
        Assert.NotNull(vm.TurnoActivo);
        await mediador.Received(1).Send(Arg.Is<ObtenerCuentaAhorro>(q => q.NumeroCuenta == "AHO-01-000001"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DepositoConfirmado_SiFallaConsulta_NoMuestraSaldoAnteriorComoActual()
    {
        var mediador = Substitute.For<IMediator>();
        var movimientoId = Guid.NewGuid();
        mediador.Send(Arg.Any<SICAFIN.Application.Ahorros.Comandos.DepositarAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Exitoso(movimientoId));
        mediador.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<CuentaAhorroDto>.Fallido(DomainError.Invalid("No disponible")));
        using var store = new NavigationStore();
        var turno = Turno();
        mediador.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        var vm = CrearOperacion(mediador, store, Cuenta(), Efectivo(), turno);
        vm.MontoOperacion = 100m;
        await vm.ConfirmarCommand.ExecuteAsync(null);
        Assert.IsType<ConfirmationDialogViewModel>(store.CurrentModalViewModel).ConfirmCommand.Execute(null);
        Assert.True(vm.MostrarRecibo);
        Assert.False(vm.DatosReciboDisponibles);
        Assert.False(vm.MostrarCabeceraCuenta);
        Assert.Equal(Guid.Empty, vm.IdUltimoMovimiento);
        Assert.Empty(vm.CodigoRecibo);
        Assert.Contains("operación se registró", store.MensajeNotificacion);
        vm.NuevaOperacionCommand.Execute(null);
        Assert.Null(vm.Cuenta);
        Assert.False(vm.MostrarFormulario);
        await mediador.Received(1).Send(Arg.Any<SICAFIN.Application.Ahorros.Comandos.DepositarAhorro>(), Arg.Any<CancellationToken>());
    }

}
