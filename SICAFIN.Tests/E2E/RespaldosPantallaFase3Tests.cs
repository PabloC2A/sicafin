using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.ViewModels.Configuracion;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Respaldo;

namespace SICAFIN.Tests.E2E;

public sealed class RespaldosPantallaFase3Tests : E2EJourneyTest
{
    [Fact]
    public async Task CrearPrepararYCancelarDesdePantalla_ConservaLaBaseAislada()
    {
        var mundo = await MundoLogueadoAsync("respaldos-pantalla-fase3");
        using var scope = mundo.Boot.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var usuarios = await db.Usuarios.CountAsync();
        var asientos = await db.AsientosContables.CountAsync();
        var vm = scope.ServiceProvider.GetRequiredService<RespaldosViewModel>();
        var servicio = scope.ServiceProvider.GetRequiredService<GestorRespaldosLocales>();

        await vm.CrearCommand.ExecuteAsync(null);
        Assert.Null(vm.Error);
        var respaldo = Assert.Single(vm.Respaldos);
        Assert.True(File.Exists(respaldo.Ruta));
        Assert.False(vm.MostrarVacio);
        vm.SeleccionarCommand.Execute(respaldo);
        vm.RecuperarCommand.Execute(null);
        Assert.False(servicio.HayRecuperacionPendiente);
        Assert.True(vm.RevisandoRecuperacion);
        vm.ClaveRecuperacion = ClaveAdmin;
        await vm.ConfirmarRecuperacionCommand.ExecuteAsync(null);
        Assert.Empty(vm.ClaveRecuperacion);
        Assert.True(vm.RecuperacionPendiente);
        Assert.True(servicio.HayRecuperacionPendiente);
        await vm.CancelarRecuperacionCommand.ExecuteAsync(null);
        Assert.False(vm.RecuperacionPendiente);
        Assert.False(servicio.HayRecuperacionPendiente);
        Assert.Equal(usuarios, await db.Usuarios.CountAsync());
        Assert.Equal(asientos, await db.AsientosContables.CountAsync());
        vm.Desactivar();
    }
}
