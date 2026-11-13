using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.ViewModels.Contabilidad;
using SICAFIN.Desktop.ViewModels.Dialogs;
using SICAFIN.Tests.Desktop.ViewModels;

namespace SICAFIN.Tests.E2E;

public sealed class ContabilidadFase8Tests : E2EJourneyTest
{
    [Fact]
    public async Task Manual_CierresPorAgencia_EliminarUltimo_Reverso_BalanceYPeriodo_Persisten()
    {
        var mundo = await MundoLogueadoAsync("contabilidad-fase8"); FijarFecha(mundo, new(2026, 10, 3));
        const string activo = "1.1.01.05.77", pasivo = "2.1.01.35.77";
        Exitoso(await Send(mundo, new CrearCuentaContable(activo, "Activo manual fase 8", true, mundo.Usuario)), "Crear activo");
        Exitoso(await Send(mundo, new CrearCuentaContable(pasivo, "Pasivo manual fase 8", true, mundo.Usuario)), "Crear pasivo");
        using var scope = mundo.Boot.Services.CreateScope(); var services = scope.ServiceProvider;
        var nav = services.GetRequiredService<NavigationStore>();
        async Task Confirmar(Func<bool> ocupado)
        {
            var dialogo = Assert.IsType<ConfirmationDialogViewModel>(nav.CurrentModalViewModel);
            await ContabilidadFase8Datos.Confirmar(dialogo, ocupado); Assert.Null(nav.CurrentModalViewModel);
        }
        async Task<AsientoManualViewModel> Manual(decimal monto)
        {
            var vm = services.GetRequiredService<AsientoManualViewModel>(); await vm.CargaActual; vm.Detalle = "Asiento fase 8";
            vm.Lineas[0].AccountCode = activo; vm.Lineas[0].Debit = monto;
            vm.Lineas[1].AccountCode = pasivo; vm.Lineas[1].Credit = monto; return vm;
        }
        var manual = await Manual(55m); await manual.RegistrarCommand.ExecuteAsync(null);
        Assert.False(manual.RegistrarCommand.CanExecute(null));
        Assert.Single(await Db(mundo, db => db.AsientosContables.AsNoTracking().ToListAsync()));
        var periodo = services.GetRequiredService<PeriodoContableViewModel>(); await periodo.CargaActual;
        var agencia = periodo.SucursalId; Assert.NotEqual(Guid.Empty, agencia);
        periodo.FechaCierre = new(2026, 10, 2); periodo.ComentarioCierre = "Primer cierre";
        await periodo.CerrarAgenciaCommand.ExecuteAsync(null); await Confirmar(() => periodo.IsBusy);
        periodo.FechaCierre = new(2026, 10, 3); periodo.ComentarioCierre = "Segundo cierre";
        await periodo.CerrarAgenciaCommand.ExecuteAsync(null); await Confirmar(() => periodo.IsBusy);
        var historial = services.GetRequiredService<CierresContablesViewModel>(); await historial.CargaActual;
        Assert.Equal(2, historial.Cierres.Count); Assert.Equal(new DateOnly(2026, 10, 3), historial.UltimoCierre!.FechaCierre);
        var anterior = historial.Cierres[1]; Assert.False(historial.EliminarCommand.CanExecute(anterior));
        var rechazoAnterior = await Rejected(mundo.Boot, () => Send(mundo, new EliminarCierreContable(anterior.Id, mundo.Usuario)), "Solo se puede eliminar");
        Assert.False(rechazoAnterior.EsExitoso);
        var bloqueado = await Manual(5m); await bloqueado.RegistrarCommand.ExecuteAsync(null);
        Assert.Single(await Db(mundo, db => db.AsientosContables.AsNoTracking().ToListAsync()));
        historial.EliminarCommand.Execute(historial.UltimoCierre); await Confirmar(() => historial.IsBusy);
        Assert.Equal(anterior.Id, historial.UltimoCierre!.Id);
        await bloqueado.RegistrarCommand.ExecuteAsync(null);
        Assert.Equal(2, await Db(mundo, db => db.AsientosContables.CountAsync()));
        var diario = services.GetRequiredService<LibroDiarioViewModel>(); await diario.CargaActual;
        diario.Seleccionada = diario.Diario.First(l => l.Debe == 55m); var origen = diario.Seleccionada.AsientoId;
        diario.MotivoReverso = "Corrección verificada fase 8"; await diario.ReversarCommand.ExecuteAsync(null); await Confirmar(() => diario.IsBusy);
        Assert.Contains(diario.Diario, l => l.AsientoId == origen && l.EsReversado);
        var balance = services.GetRequiredService<BalanceViewModel>(); await balance.CargaActual;
        Assert.False(balance.HayErrorConsulta); Assert.True(balance.BalanceCuadrado);
        Assert.Equal(5m, balance.TotalDeudor); Assert.Equal(5m, balance.TotalAcreedor);
        await periodo.CerrarPeriodoCommand.ExecuteAsync(null); await Confirmar(() => periodo.IsBusy);
        historial.EliminarCommand.Execute(historial.UltimoCierre); await Confirmar(() => historial.IsBusy); Assert.True(historial.MostrarVacio);
        Assert.False(await Db(mundo, db => db.PeriodosContables.Where(p => p.Anio == 2026 && p.Mes == 10).Select(p => p.Abierto).SingleAsync()));
        var bloqueadoPorMes = await Manual(6m); await bloqueadoPorMes.RegistrarCommand.ExecuteAsync(null);
        Assert.Equal(3, await Db(mundo, db => db.AsientosContables.CountAsync()));
        await periodo.AbrirPeriodoCommand.ExecuteAsync(null); await Confirmar(() => periodo.IsBusy);
        await bloqueadoPorMes.RegistrarCommand.ExecuteAsync(null);
        var asientos = await Db(mundo, db => db.AsientosContables.AsNoTracking().Include(a => a.Partidas).ToListAsync());
        Assert.Equal(4, asientos.Count); Assert.All(asientos, a => Assert.True(a.EstaBalanceado));
        var consulta = await Send(mundo, new ListarCierresContables(agencia)); Exitoso(consulta, "Historial final"); Assert.Empty(consulta.Valor);
        Assert.True(await Db(mundo, db => db.PeriodosContables.Where(p => p.Anio == 2026 && p.Mes == 10).Select(p => p.Abierto).SingleAsync()));
    }
}
