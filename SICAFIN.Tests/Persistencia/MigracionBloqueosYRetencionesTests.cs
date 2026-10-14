using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Los bloqueos y las retenciones de fondos llegan a una base con cuentas y roles: las cuentas empiezan sin bloqueos ni
/// retenciones, y el permiso de bloquear lo reciben el Administrador y el Gerente (una sola vez), no el Cajero.
/// </summary>
public sealed class MigracionBloqueosYRetencionesTests
{
    private const string EsquemaAnterior = "20261014141706_EstadoDeProducto";

    private static readonly Guid Cuenta = Guid.Parse("00000000-0000-0000-0000-0000000000A1");

    [Fact]
    public async Task LasCuentasExistentes_EmpiezanSinBloqueosNiRetenciones()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("BloqueoDeCreditos", await BaseMigrableTemporal.ColumnasAsync(antes, "CuentasAhorro"));
                await BaseMigrableTemporal.InsertarAsync(antes, "CuentasAhorro",
                    ("Id", Cuenta), ("NumeroCuenta", "AHO-01-000001"), ("Estado", "Activa"));
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var columnas = await BaseMigrableTemporal.ColumnasAsync(despues, "CuentasAhorro");
            Assert.Contains("BloqueoDeCreditos", columnas);
            Assert.Contains("BloqueoDeDebitos", columnas);
            Assert.Contains("MotivoBloqueoDeCreditos", columnas);
            Assert.Contains("MotivoBloqueoDeDebitos", columnas);

            var fila = await despues.Database.SqlQueryRaw<string>(
                "SELECT BloqueoDeCreditos || '|' || BloqueoDeDebitos AS Value FROM CuentasAhorro").SingleAsync();
            Assert.Equal("0|0", fila);
            Assert.Equal(0, await despues.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM RetencionDeFondos").SingleAsync());
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
        });
    }

    [Fact]
    public async Task ElPermisoDeBloquear_LoRecibenAdministradorYGerenteUnaSolaVez()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await InsertarRolAsync(antes, "Administrador", ["clientes.crear", "ahorros.operar"]);
                await InsertarRolAsync(antes, "Gerente", ["ahorros.operar", "ahorros.bloquear"]);
                await InsertarRolAsync(antes, "Cajero", ["ahorros.operar", "ahorros.corregir"]);
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            var roles = await despues.Roles.AsNoTracking().ToDictionaryAsync(r => r.Nombre);
            Assert.Contains("ahorros.bloquear", roles["Administrador"].Permisos);
            Assert.Single(roles["Gerente"].Permisos, p => p == "ahorros.bloquear");
            Assert.DoesNotContain("ahorros.bloquear", roles["Cajero"].Permisos);
            Assert.Contains("clientes.crear", roles["Administrador"].Permisos);
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaElPermisoYLasColumnasSinPerderLasCuentas()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await BaseMigrableTemporal.InsertarAsync(contexto, "CuentasAhorro",
                ("Id", Cuenta), ("NumeroCuenta", "AHO-01-000001"), ("Estado", "Activa"));
            await InsertarRolAsync(contexto, "Administrador", ["ahorros.operar"]);
            await contexto.Database.MigrateAsync();

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            Assert.DoesNotContain("BloqueoDeCreditos", await BaseMigrableTemporal.ColumnasAsync(contexto, "CuentasAhorro"));
            Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM CuentasAhorro").SingleAsync());
            var permisos = await contexto.Database.SqlQueryRaw<string>(
                "SELECT Permisos AS Value FROM Roles WHERE Nombre = 'Administrador'").SingleAsync();
            Assert.DoesNotContain("ahorros.bloquear", permisos);
            Assert.Contains("ahorros.operar", permisos);
        });
    }

    private static Task<int> InsertarRolAsync(SicafinDbContext contexto, string nombre, string[] permisos) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO Roles (Id, Activo, CreadoEn, Nombre, Permisos) VALUES ({0}, 1, '2026-01-01 00:00:00', {1}, {2})",
            Guid.CreateVersion7().ToString().ToUpperInvariant(), nombre,
            "[" + string.Join(",", permisos.Select(p => $"\"{p}\"")) + "]");
}
