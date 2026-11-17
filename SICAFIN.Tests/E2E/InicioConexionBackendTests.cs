using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Inicio;
using SICAFIN.Domain.Clientes;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

public sealed class InicioConexionBackendTests : E2EJourneyTest
{
    [Fact]
    public async Task Inicio_LeePadronCompletoPorPipelineReal_SinModificarLosSocios()
    {
        var mundo = await MundoLogueadoAsync("inicio-paginado");
        using var scope = mundo.Boot.Services.CreateScope();
        var servicios = scope.ServiceProvider;
        servicios.GetRequiredService<SesionActual>().Iniciar(mundo.Sesion);
        var db = servicios.GetRequiredService<SicafinDbContext>();
        var sucursal = await db.Sucursales.Select(s => s.Id).FirstAsync();
        for (var i = 1; i <= 205; i++)
            db.Clientes.Add(Cliente.Crear($"CLI-01-{i:000000}", $"QA{i:000000}", TipoDocumento.Pasaporte,
                "Socio", $"Prueba {i}", sucursal, new DateOnly(2026, 10, 3), mundo.Usuario));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        using var nav = new NavigationStore();
        var vm = new InicioViewModel(servicios.GetRequiredService<IMediator>(), nav,
            servicios.GetRequiredService<IFechaOperativa>(), servicios.GetRequiredService<SesionActual>());
        await vm.CargaActual;
        Assert.Null(vm.ErrorConsulta);
        Assert.Equal("205", vm.TotalSociosTablero);
        Assert.Equal("205", vm.Pendientes);
        Assert.Equal(205, vm.PuntosAltas.Sum(p => p.Valor));
        Assert.True(vm.TieneFlujo);
        Assert.Equal("Cerrado", vm.TurnoKpi);
        Assert.Equal("$0.00", vm.TotalMoraTablero);
        await vm.RecargarCommand.ExecuteAsync(null);
        Assert.Equal("205", vm.TotalSociosTablero);
        Assert.Equal(205, await db.Clientes.CountAsync(c => c.Estado == EstadoCliente.Pendiente));
        Assert.False(db.ChangeTracker.HasChanges());
    }
}
