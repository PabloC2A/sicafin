using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Seguridad.Comandos;
using SICAFIN.Desktop.Bootstrap;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.E2E;

public sealed class InicioActualizacionAdministradorTests : E2EJourneyTest
{
    [Fact]
    public async Task ArranqueConAdministradorLegado_RestauraIndicadoresYRanking_SinCambiarIdentidad()
    {
        var mundo = await MundoLogueadoAsync("inicio-admin-legado");
        using var scope = mundo.Boot.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var anteriores = Permisos.Todos().Except([Permisos.InicioInstitucional, Permisos.InicioMayoresAhorros]).ToArray();
        var json = System.Text.Json.JsonSerializer.Serialize(anteriores);
        await db.Database.ExecuteSqlRawAsync("UPDATE Roles SET Permisos = {0} WHERE Nombre = 'Administrador'", json);
        db.ChangeTracker.Clear();
        scope.ServiceProvider.GetRequiredService<IdentityProvisioningInitializer>().ProvisionIdentity("Development", []);
        var login = await Send(mundo, new AutenticarUsuario("admin", ClaveAdmin));
        Exitoso(login, "autenticar después de actualizar permisos de Inicio");
        Assert.Equal(mundo.Sesion.UsuarioId, login.Valor.UsuarioId);
        Assert.Equal(mundo.Sesion.RolId, login.Valor.RolId);
        Assert.Contains(Permisos.InicioInstitucional, login.Valor.Permisos);
        Assert.Contains(Permisos.InicioMayoresAhorros, login.Valor.Permisos);
        Assert.Equal(anteriores.Length + 2, login.Valor.Permisos.Count);
    }
}
