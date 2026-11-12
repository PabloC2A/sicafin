using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Tests.E2E;

public sealed class AhorroFase5Tests : E2EJourneyTest
{
    private static async Task Confirmar(NavigationStore nav, ViewModelBase vm)
    {
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        for (var i = 0; i < 1000 && vm.IsBusy; i++) await Task.Delay(10);
        Assert.False(vm.IsBusy);
        Assert.Null(nav.CurrentModalViewModel);
    }

    [Fact]
    public async Task Frontend_DineroCorreccionesFondosCargosActividadYCierre_PersistenConCajaYContabilidad()
    {
        var mundo = await MundoLogueadoAsync("ahorro-fase5");
        var producto = await Send(mundo, new CrearProductoAhorro("Ahorro fase 5", "Vista", 0m, mundo.Usuario,
            RetieneImpuesto: false, NombreCorto: "F501")); Exitoso(producto, "Producto");
        Exitoso(await Send(mundo, new SICAFIN.Application.Contabilidad.Comandos.CrearMapeoActividadFinanciera(
            SICAFIN.Domain.Contabilidad.ActividadFinanciera.PasivoTransferencia, "2.5.90.90.10", mundo.Usuario)), "Pasivo de transferencias");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 1000m);
        var a = await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, mundo.Usuario)); Exitoso(a, "Origen");
        var b = await Send(mundo, new AbrirCuentaAhorro(socio, producto.Valor, mundo.Usuario)); Exitoso(b, "Destino");
        var cargo = await Send(mundo, new CrearCargo("Cargo fase 5", 5m, "Ahorro", "Manual", mundo.Usuario,
            CuentaIngresoCodigo: "5.4.90.05.10")); Exitoso(cargo, "Cargo");
        var cuentas = await Send(mundo, new ListarCuentasAhorro(socio));
        var origen = cuentas.Valor.Single(c => c.Id == a.Valor); var destino = cuentas.Valor.Single(c => c.Id == b.Valor);
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider;
        var nav = services.GetRequiredService<NavigationStore>();

        var deposito = services.GetRequiredService<AhorroOperacionViewModel>();
        deposito.Inicializar(new(origen.NumeroCuenta, true)); await deposito.CargaActual; deposito.MontoOperacion = 100m;
        await deposito.ConfirmarCommand.ExecuteAsync(null); await Confirmar(nav, deposito);
        Assert.True(deposito.DatosReciboDisponibles); Assert.Equal(100m, deposito.Cuenta!.Saldo);
        var retiro = services.GetRequiredService<AhorroOperacionViewModel>();
        retiro.Inicializar(new(origen.NumeroCuenta, false)); await retiro.CargaActual; retiro.MontoOperacion = 20m;
        await retiro.ConfirmarCommand.ExecuteAsync(null); await Confirmar(nav, retiro);
        Assert.True(retiro.DatosReciboDisponibles); Assert.Equal(80m, retiro.Cuenta!.Saldo);

        var ficha = services.GetRequiredService<AhorroFichaViewModel>(); ficha.CargarPorNumero(origen.NumeroCuenta); await ficha.CargaActual;
        ficha.MovimientoSeleccionado = ficha.Movimientos.Single(m => m.Id == retiro.IdUltimoMovimiento);
        ficha.MotivoCorreccion = "Importe digitado incorrectamente"; ficha.MostrarAjusteMonto = true; ficha.NuevoMontoCorreccion = 15m;
        await ficha.AjustarMovimientoCommand.ExecuteAsync(null); await Confirmar(nav, ficha);
        Assert.Equal(85m, ficha.Cuenta!.Saldo); Assert.True(ficha.Movimientos.Single(m => m.Id == retiro.IdUltimoMovimiento).Reversado);
        ficha.MovimientoSeleccionado = ficha.Movimientos.Single(m => m.Tipo == "Retiro" && !m.Reversado);
        ficha.MotivoCorreccion = "Retiro no correspondía";
        await ficha.DeshacerMovimientoCommand.ExecuteAsync(null); await Confirmar(nav, ficha); Assert.Equal(100m, ficha.Cuenta!.Saldo);

        var transferencia = services.GetRequiredService<AhorroTransferenciaViewModel>();
        transferencia.Inicializar(new(origen.NumeroCuenta)); await transferencia.CargaActual;
        transferencia.NumeroCuentaDestino = destino.NumeroCuenta; await transferencia.BuscarDestinoCommand.ExecuteAsync(null);
        transferencia.Monto = 30m; transferencia.Concepto = "Traslado fase 5";
        await transferencia.ConfirmarCommand.ExecuteAsync(null); await Confirmar(nav, transferencia);
        Assert.True(transferencia.MostrarRecibo); Assert.Equal(70m, transferencia.CuentaOrigen!.Saldo); Assert.Equal(30m, transferencia.CuentaDestino!.Saldo);
        var salida = transferencia.CuentaOrigen.Movimientos.Single(m => m.Tipo == "TransferenciaSalida");
        var entrada = transferencia.CuentaDestino.Movimientos.Single(m => m.Tipo == "TransferenciaEntrada");
        Assert.Equal(transferencia.OperacionId, salida.OperacionId); Assert.Equal(salida.OperacionId, entrada.OperacionId);

        await ficha.BuscarCommand.ExecuteAsync(null);
        ficha.MontoRetencion = 10m; ficha.MotivoRetencion = "Respaldo fase 5";
        await ficha.RetenerFondosCommand.ExecuteAsync(null); await Confirmar(nav, ficha);
        Assert.Equal(70m, ficha.Cuenta!.Saldo); Assert.Equal(60m, ficha.Cuenta.SaldoDisponible);
        await ficha.LiberarFondosCommand.ExecuteAsync(Assert.Single(ficha.RetencionesFondos)); await Confirmar(nav, ficha);
        Assert.Equal(70m, ficha.Cuenta!.SaldoDisponible); Assert.False(Assert.Single(ficha.RetencionesFondos).Vigente);
        ficha.AlcanceBloqueoSeleccionado = ficha.AlcancesBloqueo.Single(x => x.Valor == "Debitos"); ficha.MotivoBloqueo = "Control fase 5";
        await ficha.BloquearCuentaCommand.ExecuteAsync(null); await Confirmar(nav, ficha); Assert.False(ficha.PuedeRetirar);
        await ficha.DesbloquearCuentaCommand.ExecuteAsync(null); await Confirmar(nav, ficha); Assert.True(ficha.PuedeRetirar);

        ficha.CargoCuentaSeleccionado = ficha.CargosDisponiblesCuenta.Single(c => c.Id == cargo.Valor);
        await ficha.AsignarCargoCuentaCommand.ExecuteAsync(null);
        ficha.PagarCargoCuentaCommand.Execute(Assert.Single(ficha.CargosCuenta)); await Confirmar(nav, ficha);
        Assert.Equal(65m, ficha.Cuenta!.Saldo); Assert.Equal("Pagado", Assert.Single(ficha.CargosCuenta).Estado);

        var mantenimiento = services.GetRequiredService<AhorroMantenimientoViewModel>();
        mantenimiento.CargarPorNumero(origen.NumeroCuenta); await mantenimiento.CargaActual;
        mantenimiento.MarcarInactivaCommand.Execute(null); await Confirmar(nav, mantenimiento); Assert.Equal("Inactiva", mantenimiento.Cuenta!.Actividad);
        mantenimiento.MarcarDormidaCommand.Execute(null); await Confirmar(nav, mantenimiento); Assert.Equal("Dormida", mantenimiento.Cuenta!.Actividad);
        mantenimiento.DeclararAbandonoCommand.Execute(null); await Confirmar(nav, mantenimiento);
        Assert.Equal("Cerrada", mantenimiento.Cuenta!.Estado); Assert.Equal("Abandonada", mantenimiento.Cuenta.Actividad); Assert.Equal(0m, mantenimiento.Cuenta.Saldo);

        mantenimiento.CargarPorNumero(destino.NumeroCuenta); await mantenimiento.CargaActual;
        mantenimiento.RetirarSaldoAlCerrar = true; mantenimiento.CerrarCommand.Execute(null); await Confirmar(nav, mantenimiento);
        Assert.Equal("Cerrada", mantenimiento.Cuenta!.Estado); Assert.Equal(0m, mantenimiento.Cuenta.Saldo);
        var turno = await Send(mundo, new ObtenerTurnoDelOperador()); Exitoso(turno, "Caja final");
        Assert.Equal(turnoId, turno.Valor!.Id); Assert.Equal(1070m, turno.Valor.SaldoSistema);
        var persistidas = await Send(mundo, new ListarCuentasAhorro(socio));
        Assert.All(persistidas.Valor, c => { Assert.Equal("Cerrada", c.Estado); Assert.Equal(0m, c.Saldo); });
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        Assert.True(asientos.Count >= 9); Assert.All(asientos, a => Assert.True(a.EstaBalanceado));
        Assert.Contains(asientos, a => a.OrigenId == origen.Id); Assert.Contains(asientos, a => a.OrigenId == destino.Id);
        Assert.Contains(persistidas.Valor.Single(c => c.Id == origen.Id).Movimientos, m => m.Tipo == "Abandono" && m.Monto == 65m);
    }
}
