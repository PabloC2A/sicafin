using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// La migración del devengo diario y de la provisión diaria agrega el interés causado y la fecha de su último devengo a las
/// cuentas, la provisión acumulada a los créditos y la fecha y el ajuste a las provisiones. Su relleno (provisiones mensuales
/// previas datadas a fin de mes, acumulada igual a su suma) se ejecuta sobre una base con datos: aquí se comprueba que el
/// esquema anterior migra sin errores y que el nuevo queda sin migraciones pendientes.
/// </summary>
public sealed class MigracionDevengoYProvisionDiariaTests
{
    private const string EsquemaAnterior = "20261012003857_LibroMovimientosAhorro";

    [Fact]
    public async Task EsquemaAnterior_AlMigrar_AgregaLasColumnasNuevasSinPendientes()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("InteresCausado", await BaseMigrableTemporal.ColumnasAsync(antes, "CuentasAhorro"));
                Assert.DoesNotContain("ProvisionAcumulada", await BaseMigrableTemporal.ColumnasAsync(antes, "Creditos"));
                Assert.DoesNotContain("Ajuste", await BaseMigrableTemporal.ColumnasAsync(antes, "ProvisionesCartera"));
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            Assert.Contains("InteresCausado", await BaseMigrableTemporal.ColumnasAsync(despues, "CuentasAhorro"));
            Assert.Contains("FechaUltimoDevengo", await BaseMigrableTemporal.ColumnasAsync(despues, "CuentasAhorro"));
            Assert.Contains("ProvisionAcumulada", await BaseMigrableTemporal.ColumnasAsync(despues, "Creditos"));
            Assert.Contains("Fecha", await BaseMigrableTemporal.ColumnasAsync(despues, "ProvisionesCartera"));
            Assert.Contains("Ajuste", await BaseMigrableTemporal.ColumnasAsync(despues, "ProvisionesCartera"));
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
        });
    }
}
