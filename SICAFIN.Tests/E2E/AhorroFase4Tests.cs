using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Tests.E2E;

public sealed class AhorroFase4Tests : E2EJourneyTest
{
    private static async Task Confirmar(NavigationStore nav, AhorroSolicitudesViewModel vm)
    {
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        for (var i = 0; i < 1000 && vm.IsBusy; i++) await Task.Delay(10);
        Assert.False(vm.IsBusy);
        Assert.False(vm.HayErrorOperacion, vm.ErrorOperacion);
        Assert.False(vm.HayErrorCarga, vm.ErrorCarga);
    }

    [Fact]
    public async Task Bandeja_ApruebaDeshaceActivaConCargo_YFichaConservaSaldoYCaja()
    {
        var mundo = await MundoLogueadoAsync("ahorro-fase4");
        var producto = await Send(mundo, new CrearProductoAhorro("Ahorro fase 4", "Vista", 0m, mundo.Usuario,
            SaldoMinimoApertura: 20m, RetieneImpuesto: false, NombreCorto: "F401"));
        Exitoso(producto, "Crear producto");
        var cargo = await Send(mundo, new CrearCargo("Activación fase 4", 2.50m, "Ahorro", "ActivacionCuenta",
            mundo.Usuario, CuentaIngresoCodigo: "5.4.90.05.10"));
        Exitoso(cargo, "Crear cargo");
        Exitoso(await Send(mundo, new AsociarCargoAProductoAhorro(producto.Valor, cargo.Valor, mundo.Usuario)), "Asociar cargo");
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turnoId = await TurnoAbiertoAsync(mundo, 100m);
        var solicitud = await Send(mundo, new SolicitarCuentaAhorro(socio, producto.Valor, mundo.Usuario));
        Exitoso(solicitud, "Solicitar cuenta");
        using var scope = mundo.Boot.Services.CreateScope();
        var services = scope.ServiceProvider;
        var vm = services.GetRequiredService<AhorroSolicitudesViewModel>(); await vm.CargaActual;
        var nav = services.GetRequiredService<NavigationStore>();
        await vm.AprobarCommand.ExecuteAsync(Assert.Single(vm.Solicitudes)); await Confirmar(nav, vm);
        Assert.True(Assert.Single(vm.Solicitudes).EstaAprobada);
        await vm.DeshacerAprobacionCommand.ExecuteAsync(vm.Solicitudes[0]); await Confirmar(nav, vm);
        Assert.True(Assert.Single(vm.Solicitudes).EstaPendiente);
        await vm.AprobarCommand.ExecuteAsync(vm.Solicitudes[0]); await Confirmar(nav, vm);
        var fila = Assert.Single(vm.Solicitudes);
        vm.PrepararActivacionCommand.Execute(fila); vm.DepositoInicial = 20m;
        vm.MedioPagoSeleccionado = vm.MediosPago.Single(m => m.EsEfectivo);
        await vm.ActivarSolicitudCommand.ExecuteAsync(null); await Confirmar(nav, vm);
        Assert.Null(vm.SolicitudSeleccionada);

        var cuenta = await Send(mundo, new ObtenerCuentaAhorro(fila.Cuenta.NumeroCuenta));
        Exitoso(cuenta, "Consultar activación persistida");
        Assert.True(cuenta.Valor.EstaActiva); Assert.Equal(17.50m, cuenta.Valor.Saldo);
        Assert.Equal(17.50m, cuenta.Valor.SaldoDisponible);
        var turno = await Send(mundo, new ObtenerTurnoDelOperador());
        Assert.Equal(turnoId, turno.Valor!.Id); Assert.Equal(120m, turno.Valor.SaldoSistema);
        var ficha = services.GetRequiredService<AhorroFichaViewModel>();
        ficha.CargarPorNumero(cuenta.Valor.NumeroCuenta); await ficha.CargaActual;
        Assert.Equal(cuenta.Valor.Id, ficha.Cuenta!.Id);
        Assert.Equal(17.50m, ficha.Cuenta.Saldo);
        Assert.Contains(ficha.Movimientos, m => m.Tipo == "Deposito" && m.Monto == 20m);
        Assert.Contains(ficha.Movimientos, m => m.Tipo == "Cargo" && m.Monto == 2.50m);
        Assert.All(ficha.Movimientos, m => Assert.NotEqual("—", m.FechaValorTexto));
        await vm.ActualizarCommand.ExecuteAsync(null);
        Assert.Empty(vm.Solicitudes); Assert.True(vm.MostrarVacio);
    }
}
