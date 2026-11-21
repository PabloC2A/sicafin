using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

public sealed class MigracionRevisionSeguridadUsuarioTests
{
    [Fact]
    public Task CuentaExistente_ConservaAccesoYRechazaUnaEscrituraConRevisionAntigua() =>
        BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            var rol = Rol.Crear("Operador", [Permisos.AhorrosConsultar]);
            var id = Guid.CreateVersion7();
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync("20261114131707_AjustesDeProvisionIntradia");
                antes.Roles.Add(rol);
                await antes.SaveChangesAsync();
                await BaseMigrableTemporal.InsertarAsync(antes, "Usuarios", ("Id", id), ("Codigo", "operador"),
                    ("Nombres", "Operador anterior"), ("RolId", rol.Id), ("Activo", 1), ("Bloqueado", 0),
                    ("HashClave", "hash-de-prueba"), ("Salt", "sal-de-prueba"), ("CreadoEn", "2026-10-03 00:00:00"));
            }

            await using var anterior = new SicafinDbContext(options);
            await anterior.Database.MigrateAsync();
            var leida = await anterior.Usuarios.SingleAsync(u => u.Id == id);
            Assert.Equal(Guid.Empty, leida.RevisionSeguridad);
            Assert.Equal(rol.Id, leida.RolId);
            Assert.True(leida.PuedeAcceder);

            await using var nuevo = new SicafinDbContext(options);
            var actual = await nuevo.Usuarios.SingleAsync(u => u.Id == id);
            actual.RegistrarFalloAcceso();
            await nuevo.SaveChangesAsync();

            leida.RegistrarFalloAcceso();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => anterior.SaveChangesAsync());
            await anterior.Entry(leida).ReloadAsync();
            Assert.Equal(1, leida.IntentosFallidos);

            actual.Bloquear();
            await nuevo.SaveChangesAsync();

            leida.RegistrarAccesoExitoso();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => anterior.SaveChangesAsync());
            var persistida = await nuevo.Usuarios.AsNoTracking().SingleAsync(u => u.Id == id);
            Assert.True(persistida.Bloqueado);
            Assert.Equal(actual.RevisionSeguridad, persistida.RevisionSeguridad);
            Assert.Null(persistida.UltimoAcceso);
        });
}
