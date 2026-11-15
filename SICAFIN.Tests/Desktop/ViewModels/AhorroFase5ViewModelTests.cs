using MediatR;
using NSubstitute;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.Desktop.ViewModels;

internal static class AhorroFase5Datos
{
    public static SesionActual Sesion(params string[] permisos)
    {
        var sesion = new SesionActual();
        sesion.Iniciar(new SesionDto(Guid.NewGuid(), "cajero", "Cajero", Guid.NewGuid(), "Pruebas",
            permisos.Length == 0 ? [Permisos.AhorrosOperar, Permisos.AhorrosCorregir, Permisos.AhorrosBloquear, Permisos.ContabilidadRegistrar] : permisos, DateTime.UtcNow));
        return sesion;
    }

    public static CuentaAhorroDto Cuenta(string numero = "AHO-01-000001") => new(Guid.NewGuid(), numero, Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), 0m, 100m, "Activa", new(2026, 10, 3), new(2026, 10, 3), null, null, [], SaldoDisponible: 100m);
    public static TurnoCajaDto Turno() => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), DateTime.UtcNow, "cajero",
        100m, 100m, "Abierto", null, null, null, null, []);
    public static async Task Confirmar(NavigationStore nav)
    {
        var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        dialogo.ConfirmCommand.Execute(null);
        await Task.Yield();
    }
}

public sealed class AhorroFase5ViewModelTests
{
    [Theory]
    [InlineData(-1,"Vencido")]
    [InlineData(0,"Vence hoy")]
    [InlineData(7,"Vigente")]
    public void Cargo_DistingueVencimientoSegunFechaOperativa(int offset,string expected)
    {
        var corte=new DateOnly(2026,11,14);
        var dto=new CargoCuentaAhorroDto(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),"Emisión de estado de cuenta","FechaEspecifica","Fijo",false,2m,corte.AddDays(offset),null,null,null,2m,0m,0m,"Activo",null,[]);
        var row=new CargoCuentaFila(dto,corte);
        Assert.Equal(expected,row.Situacion);
        Assert.Equal("Activo",row.Estado);
        Assert.True(row.PuedeCobrar);
        Assert.Equal(offset<0?"cancelled":"warning",row.EstadoKind);
    }

    [Fact]
    public async Task Asignacion_ConservaValorPersonalizadoDelContadorAlEntrarEnEstadoOcupado()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        mediator.Send(Arg.Any<AsignarCargoACuentaAhorro>(), Arg.Any<CancellationToken>())
            .Returns(Resultado<Guid>.Fallido(DomainError.Invalid("Rechazo de prueba para conservar el formulario")));
        var vm = new AhorroFichaViewModel(mediator, AhorroFase5Datos.Sesion(), nav, FechaFija.Defecto,
            Substitute.For<IDialogService>()) { Cuenta = AhorroFase5Datos.Cuenta() };
        var cargo = new SICAFIN.Application.Catalogos.Dtos.CargoDto(Guid.NewGuid(), "Cargo", 5m, "Ahorro", "Manual", false, null, true);
        vm.CargosDisponiblesCuenta.Add(cargo); vm.CargoCuentaSeleccionado = cargo; vm.ValorPersonalizadoCargoCuenta = 3m;
        await vm.AsignarCargoCuentaCommand.ExecuteAsync(null);
        await mediator.Received(1).Send(Arg.Is<AsignarCargoACuentaAhorro>(c => c.Valor == 3m), Arg.Any<CancellationToken>());
        Assert.Equal(3m, vm.ValorPersonalizadoCargoCuenta);
    }

    [Theory]
    [InlineData("Normal", true, false, false)]
    [InlineData("Inactiva", false, true, false)]
    [InlineData("Dormida", false, false, true)]
    [InlineData("Abandonada", false, false, false)]
    [InlineData("Desconocida", false, false, false)]
    public void Actividad_SoloOfreceTransicionValida(string actividad, bool inactiva, bool dormida, bool abandono)
    {
        using var nav = new NavigationStore();
        var vm = new AhorroMantenimientoViewModel(Substitute.For<IMediator>(), AhorroFase5Datos.Sesion(), nav)
        { Cuenta = AhorroFase5Datos.Cuenta() with { Actividad = actividad } };
        Assert.Equal(inactiva, vm.MarcarInactivaCommand.CanExecute(null));
        Assert.Equal(dormida, vm.MarcarDormidaCommand.CanExecute(null));
        Assert.Equal(abandono, vm.DeclararAbandonoCommand.CanExecute(null));
    }

    [Fact]
    public async Task SoloConsulta_NoEnviaNingunaMutacionAunqueSeEjecuteDirectamente()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var sesion = AhorroFase5Datos.Sesion(Permisos.AhorrosConsultar);
        var vm = new AhorroMantenimientoViewModel(mediator, sesion, nav) { Cuenta = AhorroFase5Datos.Cuenta(), MontoCargo = 1m };
        vm.MarcarInactivaCommand.Execute(null); vm.CerrarCommand.Execute(null); vm.InteresMensualCommand.Execute(null);
        await vm.CapitalizarCommand.ExecuteAsync(null); await vm.AplicarCargoCommand.ExecuteAsync(null);
        Assert.Null(nav.CurrentModalViewModel); Assert.Empty(mediator.ReceivedCalls());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cierre_ConservaCuentaMedioReferenciaRevisados(bool efectivo)
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var cuenta = AhorroFase5Datos.Cuenta(); var turno = AhorroFase5Datos.Turno();
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(turno));
        mediator.Send(Arg.Any<CerrarCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(cuenta.Id));
        // Consulta posterior rechazada: no debe permitir reenviar el cierre ni aparentar datos actuales.
        mediator.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<CuentaAhorroDto>.Fallido(DomainError.Invalid("Sin conexión")));
        var vm = new AhorroMantenimientoViewModel(mediator, AhorroFase5Datos.Sesion(), nav) { Cuenta = cuenta, TurnoActivo = turno };
        var medioId = Guid.NewGuid(); vm.MediosPago.Add(new(medioId, "Medio prueba", null, efectivo, 1, true));
        vm.MedioPagoId = medioId; vm.RetirarSaldoAlCerrar = true; vm.Referencia = " REF-1 "; vm.Banco = " Banco 1 ";
        vm.CerrarCommand.Execute(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.RetirarSaldoAlCerrar = false; vm.MedioPagoId = Guid.NewGuid(); vm.Referencia = "OTRA";
        dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        await mediator.Received(1).Send(Arg.Is<CerrarCuentaAhorro>(c => c.CuentaId == cuenta.Id && c.RetirarSaldo
            && c.MedioPagoId == medioId && c.TurnoId == (efectivo ? turno.Id : null)
            && c.Referencia == (efectivo ? null : "REF-1") && c.Banco == (efectivo ? null : "Banco 1")), Arg.Any<CancellationToken>());
        Assert.True(vm.HayErrorConsulta); Assert.False(vm.CerrarCommand.CanExecute(null));
    }

    [Fact]
    public async Task ConfirmacionDeActividad_NoAfectaOtraCuentaSeleccionada()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var vm = new AhorroMantenimientoViewModel(mediator, AhorroFase5Datos.Sesion(), nav) { Cuenta = AhorroFase5Datos.Cuenta() };
        vm.MarcarInactivaCommand.Execute(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        vm.Cuenta = AhorroFase5Datos.Cuenta("AHO-01-000002"); dialogo.ConfirmCommand.Execute(null);
        await mediator.DidNotReceive().Send(Arg.Any<MarcarCuentaAhorroInactiva>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TransferenciaPersistida_ConsultaLanzaExcepcion_ConservaOperacionYNoReenvia()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        var id = Guid.NewGuid(); var origen = AhorroFase5Datos.Cuenta(); var destino = AhorroFase5Datos.Cuenta("AHO-01-000002");
        mediator.Send(Arg.Any<TransferirEntreCuentasAhorro>(), Arg.Any<CancellationToken>()).Returns(Resultado<Guid>.Exitoso(id));
        mediator.Send(Arg.Any<ObtenerCuentaAhorro>(), Arg.Any<CancellationToken>()).Returns< Task<Resultado<CuentaAhorroDto>> >(_ => throw new InvalidOperationException("Consulta caída"));
        var vm = new AhorroTransferenciaViewModel(mediator, AhorroFase5Datos.Sesion(), nav)
        { CuentaOrigen = origen, CuentaDestino = destino, Monto = 10m };
        await vm.ConfirmarCommand.ExecuteAsync(null); var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
        dialogo.ConfirmCommand.Execute(null); dialogo.ConfirmCommand.Execute(null);
        Assert.Equal(id, vm.OperacionId); Assert.True(vm.MostrarRecibo); Assert.True(vm.HayErrorConsulta);
        Assert.Equal(origen.NumeroCuenta, vm.OrigenRecibo); Assert.Equal(destino.NumeroCuenta, vm.DestinoRecibo);
        Assert.False(vm.ConfirmarCommand.CanExecute(null));
        await mediator.Received(1).Send(Arg.Any<TransferirEntreCuentasAhorro>(), Arg.Any<CancellationToken>());
        vm.NuevaTransferenciaCommand.Execute(null); Assert.Null(vm.CuentaOrigen); Assert.Null(vm.CuentaDestino);
    }

    [Fact]
    public async Task Efectivo_TurnoCambiadoTrasRevisar_NoEnviaDeposito()
    {
        var mediator = Substitute.For<IMediator>(); using var nav = new NavigationStore();
        mediator.Send(Arg.Any<ObtenerTurnoDelOperador>(), Arg.Any<CancellationToken>()).Returns(Resultado<TurnoCajaDto?>.Exitoso(AhorroFase5Datos.Turno()));
        var vm = new AhorroOperacionViewModel(mediator, AhorroFase5Datos.Sesion(), nav)
        { Cuenta = AhorroFase5Datos.Cuenta(), TurnoActivo = AhorroFase5Datos.Turno(), MontoOperacion = 10m };
        var medio = Guid.NewGuid(); vm.MediosPago.Add(new(medio, "Efectivo", null, true, 1, true)); vm.MedioPagoId = medio;
        await vm.ConfirmarCommand.ExecuteAsync(null); await AhorroFase5Datos.Confirmar(nav);
        await mediator.DidNotReceive().Send(Arg.Any<DepositarAhorro>(), Arg.Any<CancellationToken>());
        Assert.False(vm.MostrarRecibo); Assert.Contains("turno cambió", nav.MensajeNotificacion);
    }

    [Theory]
    [InlineData("Desconocido")]
    [InlineData("Pagado")]
    [InlineData("Exonerado")]
    [InlineData("Inactivo")]
    public void CargoNoActivo_NoOfreceCobroNiConcesiones(string estado)
    {
        var cargo = new CargoCuentaFila(new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Cargo", "Mensual", "Fijo", false, 10m,
            null, 1, 1, 1, 10m, 0m, 0m, estado, null, []), new DateOnly(2026, 11, 14));
        Assert.False(cargo.PuedeCobrar); Assert.False(cargo.PuedeExonerar); Assert.False(cargo.PuedeInactivar);
    }
}
