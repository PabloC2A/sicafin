using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MediatR;
using SICAFIN.Application.Ahorros.Comandos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Inicio;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Tests.E2E;

public sealed class InicioFinancieroTests : E2EJourneyTest
{
    [Fact]
    public async Task ResumenCompleto_ConsolidaCuentas_CapitalYReversion_SinConfundirAprobadoConDesembolsado()
    {
        var mundo = await MundoLogueadoAsync("inicio-financiero");
        var vacio = await Send(mundo, new ObtenerResumenInicio()); Exitoso(vacio, "Resumen vacío");
        Assert.Equal(0m, vacio.Valor.AhorroTotal); Assert.Empty(vacio.Valor.EstadosCredito);
        var socio = await SocioActivoAsync(mundo, "1101010104");
        var turno = await TurnoAbiertoAsync(mundo, 1000m);
        var hoy = DateOnly.FromDateTime((await Send(mundo, new ObtenerTurnoDelOperador())).Valor!.AperturaEn);
        FijarFecha(mundo, hoy);
        var medio = await Db(mundo, db => db.MediosPago.Where(m => m.EsEfectivo).Select(m => m.Id).FirstAsync());
        var ahorro = await Send(mundo, new CrearProductoAhorro("Ahorro Inicio", "Vista", 0m, mundo.Usuario, RetieneImpuesto: false, NombreCorto: "INI"));
        Exitoso(ahorro, "Producto ahorro");
        Exitoso(await Send(mundo, new AbrirCuentaAhorro(socio, ahorro.Valor, mundo.Usuario, 100m, medio, turno)), "Primera cuenta");
        Exitoso(await Send(mundo, new AbrirCuentaAhorro(socio, ahorro.Valor, mundo.Usuario, 50m, medio, turno)), "Segunda cuenta");
        var producto = await Send(mundo, new CrearProductoCredito("Crédito Inicio", 12m, 100m, 5000m, 12, mundo.Usuario)); Exitoso(producto, "Producto crédito");
        async Task<Guid> Aprobado()
        {
            var c = await Send(mundo, new SolicitarCredito(socio, producto.Valor, 100m, 2, mundo.Usuario)); Exitoso(c, "Solicitud");
            Exitoso(await Send(mundo, new RegistrarVerificacionBuro(c.Valor, "Revisión Inicio", 720, null, 650, mundo.Usuario)), "Buró");
            Exitoso(await Send(mundo, new AprobarCredito(c.Valor, mundo.Usuario)), "Aprobar"); return c.Valor;
        }
        var credito = await Aprobado(); await Aprobado();
        Exitoso(await Send(mundo, new DesembolsarCredito(credito, medio, mundo.Usuario, turno)), "Desembolso");
        Exitoso(await Send(mundo, new PagarCuota(credito, 20m, medio, mundo.Usuario, turno)), "Pago");
        var resumen = await Send(mundo, new ObtenerResumenInicio()); Exitoso(resumen, "Resumen con operaciones");
        Assert.Equal(150m, resumen.Valor.AhorroTotal); Assert.Equal(2, resumen.Valor.CuentasActivas);
        var ranking = await Send(mundo, new ListarMayoresAhorrosInicio());
        Exitoso(ranking, "Ranking nominal autorizado");
        Assert.Equal(150m, Assert.Single(ranking.Valor).Saldo);
        var soloAgregados = mundo.Sesion with { Permisos = [Permisos.InicioInstitucional] };
        var agregado = await Send(mundo, new ObtenerResumenInicio(), soloAgregados);
        Exitoso(agregado, "Resumen sin ranking");
        var contenido = System.Text.Json.JsonSerializer.Serialize(agregado.Valor);
        Assert.DoesNotContain("E2E", contenido, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(socio.ToString(), contenido, StringComparison.OrdinalIgnoreCase);
        Assert.Contains((await Send(mundo, new ListarMayoresAhorrosInicio(), soloAgregados)).Errores,
            e => e.Codigo == "FORBIDDEN");
        var soloReportes = mundo.Sesion with { Permisos = [Permisos.ReportesVer] };
        Assert.Contains((await Send(mundo, new ObtenerResumenInicio(), soloReportes)).Errores, e => e.Codigo == "FORBIDDEN");
        Assert.Contains((await Send(mundo, new ListarMovimientosCaja(hoy, hoy), soloReportes)).Errores, e => e.Codigo == "FORBIDDEN");
        Exitoso(await Send(mundo, new ListarMovimientosCaja(hoy, hoy), soloAgregados), "Flujo institucional");
        // Un mes de interés de 100 al 12 % anual = 1; los otros 19 del pago amortizan capital.
        Assert.Equal(81m, resumen.Valor.CapitalPendiente); Assert.Equal(19m, resumen.Valor.CapitalPagadoCronograma);
        Assert.Equal(2, resumen.Valor.EstadosCredito.Sum(e => e.Cantidad));
        Assert.Equal(81m, Assert.Single(resumen.Valor.CapitalPorProducto).Monto);
        Assert.Equal("Al día", Assert.Single(resumen.Valor.CalidadCapital).Etiqueta);
        Assert.Equal(100m, Assert.Single(resumen.Valor.Desembolsos).Monto);
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider;
        services.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        using var nav = new NavigationStore(); var vm = new InicioViewModel(services.GetRequiredService<IMediator>(), nav, services.GetRequiredService<IFechaOperativa>(), services.GetRequiredService<SesionActual>());
        await vm.CargaActual;
        Assert.Equal("$150.00", vm.Complementarios.AhorroTotal); Assert.Equal("$81.00", vm.Complementarios.CarteraTotal);
        Assert.Equal("19.0 %", vm.Complementarios.PorcentajeRecuperacion); Assert.Equal(12, vm.Complementarios.Desembolsos.Length);
        Exitoso(await Send(mundo, new ReversarPagoCredito(credito, "Corrección de prueba", mundo.Usuario, turno)), "Reversar");
        var reversion = await Send(mundo, new ObtenerResumenInicio()); Exitoso(reversion, "Resumen tras reversión");
        Assert.Equal(100m, reversion.Valor.CapitalPendiente); Assert.Equal(0m, reversion.Valor.CapitalPagadoCronograma);
        var vencimiento = await Db(mundo, db => db.Creditos.Where(c => c.Id == credito).SelectMany(c => c.Cuotas)
            .OrderBy(q => q.Vencimiento).Select(q => q.Vencimiento).FirstAsync());
        FijarFecha(mundo, vencimiento);
        var venceHoy = await Send(mundo, new ObtenerResumenInicio()); Exitoso(venceHoy, "Cuota que vence hoy");
        Assert.Equal("Al día", Assert.Single(venceHoy.Valor.CalidadCapital).Etiqueta);
        FijarFecha(mundo, vencimiento.AddDays(1));
        var atraso = await Send(mundo, new ObtenerResumenInicio()); Exitoso(atraso, "Resumen con cuota vencida");
        Assert.Equal("Con atraso", Assert.Single(atraso.Valor.CalidadCapital).Etiqueta);
        Assert.Equal(100m, Assert.Single(atraso.Valor.CalidadCapital).Monto);
        var rechazo = await Send(mundo, new ObtenerResumenInicio(), mundo.Sesion with { Permisos = [Permisos.ClientesConsultar] });
        Assert.False(rechazo.EsExitoso); Assert.Contains(rechazo.Errores, e => e.Codigo == "FORBIDDEN");
        vm.Desactivar();
    }
}
