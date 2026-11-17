using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Common;
using SICAFIN.Application.Inicio;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Domain.Caja;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

public sealed class ProyeccionCajaPersistenciaTests : E2EJourneyTest
{
    private static readonly int[] DiasHistoria = [30, 15, 1];
    [Fact]
    public async Task InicioProyectaConFechaOperativaPersistida_SinCambiarSaldoMovimientosNiAsientos()
    {
        var mundo = await MundoLogueadoAsync("proyeccion-caja");
        var id = await TurnoAbiertoAsync(mundo, 1000m);
        var actual = (await Send(mundo, new ObtenerTurnoDelOperador())).Valor!;
        var hoy = DateOnly.FromDateTime(actual.AperturaEn); FijarFecha(mundo, hoy);
        await Db(mundo, async db =>
        {
            foreach (var d in DiasHistoria)
            {
                var turno = TurnoCaja.Abrir(actual.CajaId, actual.PersonalId, 1000m, mundo.Usuario,
                    aperturaEn: hoy.AddDays(-d).ToDateTime(new TimeOnly(8, 0)));
                turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, 150m, mundo.Usuario, fechaValor: hoy.AddDays(-d));
                turno.RegistrarMovimiento(TipoMovimientoCaja.Salida, 50m, mundo.Usuario, fechaValor: hoy.AddDays(-d));
                turno.Cerrar(1100m, mundo.Usuario); db.TurnosCaja.Add(turno);
            }
            await db.SaveChangesAsync(); return true;
        });
        var operador = mundo.Sesion with { Permisos = [Permisos.AhorrosOperar] };
        var resumen = await Send(mundo, new ObtenerHistorialProyeccionInicio(id), operador);
        Exitoso(resumen, "Historial propio");
        Assert.Equal(DiasHistoria.Select(d => hoy.AddDays(-d)), resumen.Valor.Select(d => d.Fecha));
        Assert.All(resumen.Valor, d => Assert.Equal(100m, d.Neto));
        Assert.Contains((await Send(mundo, new ObtenerHistorialProyeccionInicio(id),
            operador with { Codigo = "otro-operador" })).Errores, e => e.Codigo == "FORBIDDEN");
        Assert.Contains((await Send(mundo, new ObtenerHistorialProyeccionInicio(id),
            operador with { Permisos = [Permisos.ReportesVer] })).Errores, e => e.Codigo == "FORBIDDEN");

        var asientosAntes = await Db(mundo, db => db.AsientosContables.CountAsync());
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider;
        services.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        var m = services.GetRequiredService<IMediator>();
        var historial = await m.Send(new ListarTurnos(actual.CajaId)); Exitoso(historial, "Historial de la caja");
        var movimiento = historial.Valor.SelectMany(t => t.Movimientos).First(x => x.Tipo == "Entrada");
        Assert.NotEqual(DateOnly.FromDateTime(movimiento.Fecha), movimiento.FechaValor);
        using var nav = new NavigationStore(); var vm = new InicioViewModel(m, nav, services.GetRequiredService<IFechaOperativa>(), services.GetRequiredService<SesionActual>());
        await vm.CargaActual; Assert.Equal("$1,070.00", vm.Complementarios.SaldoProyectado);
        await vm.RecargarCommand.ExecuteAsync(null); Assert.Equal("$1,070.00", vm.Complementarios.SaldoProyectado);
        var persistido = await services.GetRequiredService<SicafinDbContext>().TurnosCaja.AsNoTracking().SingleAsync(t => t.Id == id);
        Assert.Equal(1000m, persistido.SaldoSistema); Assert.Single(persistido.Movimientos);
        Assert.Equal(asientosAntes, await Db(mundo, db => db.AsientosContables.CountAsync()));
        Assert.False(services.GetRequiredService<SicafinDbContext>().ChangeTracker.HasChanges()); vm.Desactivar();
    }
}
