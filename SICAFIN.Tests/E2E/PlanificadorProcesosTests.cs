using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

public sealed class PlanificadorProcesosTests : E2EJourneyTest
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OcurrenciaPersistida_NoSeDuplicaTrasRevisarReiniciarORecuperarPermisos(bool failure)
    {
        var mundo = await MundoLogueadoAsync("planificador-persistido");
        var list = await Send(mundo, new ListarProcesosProgramados());
        foreach (var job in list.Valor)
            Exitoso(await Send(mundo, new ActualizarProcesoProgramado(job.Id, "* * * * *", null, job.Nombre == "BALANCE-DIARIO", mundo.Usuario)), "Configurar programación");
        var service = mundo.Boot.Services.GetRequiredService<PlanificadorProcesos>();
        var session = mundo.Boot.Services.GetRequiredService<SesionActual>();
        if (failure) session.Iniciar(mundo.Sesion with { Permisos = [Permisos.ContabilidadRegistrar] });
        var local = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Local); var now = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
        await service.RevisarAsync(now);
        session.Iniciar(mundo.Sesion);
        await service.RevisarAsync(now.AddSeconds(15));
        using var scope = mundo.Boot.Services.CreateScope(); var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var history = await db.EjecucionesProceso.AsNoTracking().ToListAsync();
        var row = Assert.Single(history); Assert.Equal(failure ? "Fallo" : "Ok", row.Estado.ToString());
        var path = db.Database.GetDbConnection().DataSource;
        using var restarted = new PlanificadorProcesos(mundo.Boot.Services.GetRequiredService<IProcesosProgramados>(), session,
            mundo.Boot.Services.GetRequiredService<ILogger<PlanificadorProcesos>>(), path);
        await restarted.RevisarAsync(now.AddSeconds(25));
        Assert.Equal(1, await db.EjecucionesProceso.CountAsync()); Assert.Equal(0, await db.AsientosContables.CountAsync());
        session.Iniciar(mundo.Sesion with { Permisos = [Permisos.ClientesConsultar] });
        await restarted.RevisarAsync(now.AddMinutes(1)); Assert.Equal(1, await db.EjecucionesProceso.CountAsync());
    }
}
