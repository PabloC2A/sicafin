using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Configuracion.Catalogos;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.E2E;

public sealed class ProcesosFase9Tests : E2EJourneyTest
{
    [Fact]
    public async Task ProductoConDevengo_ProcesoPorPeriodoIdempotente_CierreConBitacoraYPersistencia()
    {
        var mundo = await MundoLogueadoAsync("procesos-fase9");
        var producto = await Send(mundo, new CrearProductoCredito("Devengo fase 9", 12m, 100m, 5000m, 24, mundo.Usuario, DevengaInteres: true)); Exitoso(producto, "Crear producto con devengo");
        var catalogo = await Send(mundo, new ListarProductosCredito(false)); Exitoso(catalogo, "Consultar opción de devengo"); Assert.True(catalogo.Valor.Single(p => p.Id == producto.Valor).DevengaInteres);
        var socio = await SocioActivoAsync(mundo, "1101010104"); var turno = await TurnoAbiertoAsync(mundo, 1000m);
        var solicitud = await Send(mundo, new SolicitarCredito(socio, producto.Valor, 120m, 6, mundo.Usuario)); Exitoso(solicitud, "Solicitud");
        Exitoso(await Send(mundo, new RegistrarVerificacionBuro(solicitud.Valor, "Evidencia fase 9", 720, null, 650, mundo.Usuario)), "Buró");
        Exitoso(await Send(mundo, new AprobarCredito(solicitud.Valor, mundo.Usuario)), "Aprobación");
        var efectivo = await Db(mundo, db => db.MediosPago.Where(m => m.EsEfectivo).Select(m => m.Id).FirstAsync());
        Exitoso(await Send(mundo, new DesembolsarCredito(solicitud.Valor, efectivo, mundo.Usuario, turno)), "Desembolso");
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider;
        var vm = services.GetRequiredService<ConfiguracionCatalogosViewModel>(); await vm.CargaActual; vm.ActivarTab(3);
        var nav = services.GetRequiredService<NavigationStore>();
        async Task Confirmar()
        {
            await ContabilidadFase8Datos.Confirmar(Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel), () => vm.Ocupado);
        }
        vm.AnioDevengo = 2026; vm.MesDevengo = 11;
        var asientosAntes = await Db(mundo, db => db.AsientosContables.CountAsync());
        vm.GenerarDevengoCommand.Execute(null); await Confirmar();
        Assert.Null(vm.ErrorDevengo); Assert.Contains("1 registros", vm.ResultadoDevengo);
        var devengo = await Db(mundo, db => db.DevengosInteres.AsNoTracking().SingleAsync());
        Assert.Equal(solicitud.Valor, devengo.CreditoId); Assert.Equal(11, devengo.Mes); Assert.True(devengo.Monto > 0);
        vm.GenerarDevengoCommand.Execute(null); await Confirmar();
        Assert.Contains("0 registros", vm.ResultadoDevengo); Assert.Equal(1, await Db(mundo, db => db.DevengosInteres.CountAsync()));
        Assert.Equal(asientosAntes, await Db(mundo, db => db.AsientosContables.CountAsync()));
        vm.EjecutarCierreCommand.Execute(null); await Confirmar();
        Assert.Null(vm.ErrorCierre); Assert.Contains("Cargos cobrados:", vm.ResultadoCierre);
        var fila = vm.Tablero.Elementos.Single(p => p.Nombre == "CIERRE-DIARIO"); Assert.Equal("Ok", fila.UltimoEstado);
        await vm.AbrirHistorialProcesoCommand.ExecuteAsync(fila);
        var corrida = Assert.Single(vm.Historial.Elementos); Assert.Equal("Ok", corrida.Estado); Assert.NotNull(corrida.Fin);
        var historial = await Send(mundo, new ListarEjecucionesProceso(fila.ProcesoId)); Exitoso(historial, "Historial persistido"); Assert.Equal(corrida.Id, Assert.Single(historial.Valor).Id);
        var asientos = await Db(mundo, db => db.AsientosContables.Include(a => a.Partidas).AsNoTracking().ToListAsync()); Assert.All(asientos, a => Assert.True(a.EstaBalanceado));
        vm.Desactivar();
    }
}
