using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// La inactividad llega a una base con cuentas: todas empiezan en actividad normal y se pueden leer (el valor por defecto
/// de la columna es un nombre válido del enum, no una cadena vacía).
/// </summary>
public sealed class MigracionInactividadDeCuentasTests
{
    private const string EsquemaAnterior = "20261014143332_BloqueosYRetencionesDeFondos";

    private static readonly Guid Cuenta = Guid.Parse("00000000-0000-0000-0000-0000000000B1");

    [Fact]
    public async Task LasCuentasExistentes_EmpiezanEnActividadNormal_YSePuedenLeer()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("Actividad", await BaseMigrableTemporal.ColumnasAsync(antes, "CuentasAhorro"));
                await BaseMigrableTemporal.InsertarAsync(antes, "CuentasAhorro",
                    ("Id", Cuenta), ("NumeroCuenta", "AHO-01-000001"), ("Estado", "Activa"),
                    ("FechaApertura", "2026-01-10"), ("FechaUltimoInteres", "2026-01-10"),
                    ("FechaUltimoDevengo", "2026-01-10"));
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            Assert.Contains("Actividad", await BaseMigrableTemporal.ColumnasAsync(despues, "CuentasAhorro"));
            Assert.Equal("Normal", await despues.Database.SqlQueryRaw<string>(
                "SELECT Actividad AS Value FROM CuentasAhorro").SingleAsync());
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaLaColumnaSinPerderLasCuentas()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await BaseMigrableTemporal.InsertarAsync(contexto, "CuentasAhorro",
                ("Id", Cuenta), ("NumeroCuenta", "AHO-01-000001"), ("Estado", "Activa"));
            await contexto.Database.MigrateAsync();

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            Assert.DoesNotContain("Actividad", await BaseMigrableTemporal.ColumnasAsync(contexto, "CuentasAhorro"));
            Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM CuentasAhorro").SingleAsync());
        });
    }
}
