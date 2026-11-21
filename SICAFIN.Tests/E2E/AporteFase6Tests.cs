using SICAFIN.Desktop.Presentation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.ViewModels.Captaciones.Ahorros;
using SICAFIN.Desktop.ViewModels.Captaciones.Aportes;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.E2E;

public sealed class AporteFase6Tests : E2EJourneyTest
{
    private static async Task Confirmar(NavigationStore nav, ViewModelBase vm)
    {
        Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel).ConfirmCommand.Execute(null);
        for (var i = 0; i < 1000 && vm.IsBusy; i++) await Task.Delay(10);
        Assert.False(vm.IsBusy); Assert.Null(nav.CurrentModalViewModel);
    }
    [Fact]
    public async Task AperturaCompraRepartoPagoEnAhorroVentanillaYCierre_PersistenEnAmbasFichas()
    {
        var mundo = await MundoLogueadoAsync("aporte-fase6");
        var producto = await Send(mundo, new CrearProductoAporte("Certificados fase 6", 10m, mundo.Usuario)); Exitoso(producto, "Producto aporte");
        var productoAhorro = await Send(mundo, new CrearProductoAhorro("Vista fase 6", "Vista", 0m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "F601")); Exitoso(productoAhorro, "Producto ahorro");
        var socio = await SocioActivoAsync(mundo, "1101010104"); var turnoId = await TurnoAbiertoAsync(mundo, 1000m);
        var ahorro = await Send(mundo, new AbrirCuentaAhorro(socio, productoAhorro.Valor, mundo.Usuario)); Exitoso(ahorro, "Abrir ahorro");
        var titular = await Send(mundo, new ConsultarCliente(socio)); Exitoso(titular, "Titular");
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider; var nav = services.GetRequiredService<NavigationStore>();
        var apertura = services.GetRequiredService<AporteAperturaViewModel>(); await apertura.CargaActual; apertura.Socio = titular.Valor.AOperativo(); apertura.ProductoId = producto.Valor;
        await apertura.RegistrarCommand.ExecuteAsync(null); await Confirmar(nav, apertura); Assert.False(apertura.RegistrarCommand.CanExecute(null));
        var cuentas = await Send(mundo, new ListarCuentasAporte(socio)); Exitoso(cuentas, "Consultar aporte creado"); var cuenta = Assert.Single(cuentas.Valor);
        var parametros = new AporteCuentaParams(cuenta.NumeroCuenta, socio);
        var compra = services.GetRequiredService<AporteCompraViewModel>(); compra.Inicializar(parametros); await compra.CargaActual; compra.Certificados = 5;
        await compra.ConfirmarCommand.ExecuteAsync(null); await Confirmar(nav, compra);
        Assert.True(compra.DatosReciboDisponibles); Assert.Equal(50m, compra.Cuenta!.Total); Assert.Equal("Compra", compra.UltimoMovimiento!.Tipo); Assert.Equal(Guid.Empty, compra.IdUltimoMovimiento);
        var ficha = services.GetRequiredService<AporteFichaViewModel>(); ficha.CargarPorSocio(socio); await ficha.CargaActual;
        var mantenimiento = services.GetRequiredService<AporteMantenimientoViewModel>(); mantenimiento.Inicializar(parametros); await mantenimiento.CargaActual;
        mantenimiento.Ejercicio = 2025; mantenimiento.MontoTotalExcedentes = 12m;
        await mantenimiento.DistribuirExcedentesCommand.ExecuteAsync(null); await Confirmar(nav, mantenimiento);
        Assert.Equal(12m, mantenimiento.Cuenta!.ExcedentePorPagar);
        var fila = Assert.Single(mantenimiento.CuentasConExcedente);
        var contabilidad = mundo.Sesion with { Permisos = [Permisos.ContabilidadRegistrar] };
        var excedentes = await Send(mundo, new ListarCuentasConExcedente(), contabilidad);
        Exitoso(excedentes, "identificar el titular desde excedentes");
        Assert.Equal(titular.Valor.NombreCompleto, Assert.Single(excedentes.Valor).Titular);
        var ventanilla = mundo.Sesion with { Permisos = [Permisos.AhorrosOperar] };
        Assert.Contains((await Send(mundo, new ListarCuentasConExcedente(), ventanilla)).Errores, e => e.Codigo == "FORBIDDEN");
        services.GetRequiredService<SICAFIN.Desktop.Services.SesionActual>().Iniciar(mundo.Sesion);
        mantenimiento.PrepararPagoEnAhorroCommand.Execute(fila); await mantenimiento.CargaActual;
        mantenimiento.CuentaAhorroDividendoSeleccionada = mantenimiento.CuentasAhorroParaDividendo.Single(c => c.Id == ahorro.Valor);
        await mantenimiento.PagarDividendoEnAhorroCommand.ExecuteAsync(null); await Confirmar(nav, mantenimiento);
        Assert.Empty(mantenimiento.CuentasConExcedente); Assert.Equal(0m, mantenimiento.Cuenta!.ExcedentePorPagar);
        Assert.Equal(12m, mantenimiento.UltimoAhorroAcreditado!.Saldo);
        var caja = await Send(mundo, new ObtenerTurnoDelOperador()); Assert.Equal(1050m, caja.Valor!.SaldoSistema);
        await ficha.BuscarCommand.ExecuteAsync(null); Assert.Equal(0m, ficha.Cuenta!.ExcedentePorPagar);
        Assert.Contains(ficha.Movimientos, m => m.Tipo == "PagoDividendo" && m.Total == 12m);
        Assert.Contains(ficha.Movimientos, m => m.Tipo == "Dividendo" && m.Ejercicio == 2025 && m.FechaValor.Year == 2026);
        var fichaAhorro = services.GetRequiredService<AhorroFichaViewModel>(); fichaAhorro.CargarPorNumero(mantenimiento.UltimoAhorroAcreditado.NumeroCuenta); await fichaAhorro.CargaActual;
        Assert.Equal(12m, fichaAhorro.Cuenta!.Saldo); Assert.Contains(fichaAhorro.Movimientos, m => m.Tipo == "Dividendo" && m.Monto == 12m && m.Descripcion!.Contains(cuenta.NumeroCuenta, StringComparison.Ordinal));
        mantenimiento.Ejercicio = 2026; mantenimiento.MontoTotalExcedentes = 10m;
        await mantenimiento.DistribuirExcedentesCommand.ExecuteAsync(null); await Confirmar(nav, mantenimiento);
        await mantenimiento.PagarDividendoCommand.ExecuteAsync(Assert.Single(mantenimiento.CuentasConExcedente)); await Confirmar(nav, mantenimiento);
        Assert.Empty(mantenimiento.CuentasConExcedente);
        await mantenimiento.LiquidarCommand.ExecuteAsync(null); await Confirmar(nav, mantenimiento);
        Assert.Equal("Cerrada", mantenimiento.Cuenta!.Estado); Assert.Equal(0m, mantenimiento.Cuenta.Total);
        await ficha.BuscarCommand.ExecuteAsync(null); Assert.Equal("Cerrada", ficha.Cuenta!.Estado); Assert.False(ficha.PuedeOperar);
        caja = await Send(mundo, new ObtenerTurnoDelOperador()); Assert.Equal(turnoId, caja.Valor!.Id); Assert.Equal(990m, caja.Valor.SaldoSistema);
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        Assert.True(asientos.Count >= 6); Assert.All(asientos, a => Assert.True(a.EstaBalanceado));
        var final = await Send(mundo, new ListarCuentasAporte(socio)); Assert.Equal("Cerrada", Assert.Single(final.Valor).Estado);
    }
}
