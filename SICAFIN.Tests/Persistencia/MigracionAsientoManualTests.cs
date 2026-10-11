using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Una base con plan de cuentas y asientos ya registrados sobrevive a la migración que agrega la bandera de asiento
/// manual a las cuentas y la agencia a los asientos: las cuentas siguen admitiendo asientos manuales (el valor de
/// una columna nueva no puede ser el <c>false</c> por defecto de la plataforma) y los asientos quedan sin agencia.
/// </summary>
public sealed class MigracionAsientoManualTests
{
    private const string EsquemaAnterior = "20261010005233_CargosDeAhorroPorProductoYCuenta";

    [Fact]
    public async Task CuentasYAsientosExistentes_AlMigrar_ConservanElAsientoManualYQuedanSinAgencia()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            var cuentaId = Guid.CreateVersion7();
            var asientoId = Guid.CreateVersion7();
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("PermiteAsientoManual", await BaseMigrableTemporal.ColumnasAsync(antes, "CuentasContables"));
                Assert.DoesNotContain("SucursalId", await BaseMigrableTemporal.ColumnasAsync(antes, "AsientosContables"));
                await InsertarAsync(antes, cuentaId, asientoId);
            }

            await using (var despues = new SicafinDbContext(options))
            {
                await despues.Database.MigrateAsync();

                var cuenta = await despues.CuentasContables.AsNoTracking().SingleAsync(c => c.Id == cuentaId);
                Assert.True(cuenta.PermiteAsientoManual);

                var asiento = await despues.AsientosContables.AsNoTracking().SingleAsync(a => a.Id == asientoId);
                Assert.Null(asiento.SucursalId);
                Assert.True(asiento.EsManual);
                Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
            }
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaLasColumnasSinPerderLasFilas()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            var cuentaId = Guid.CreateVersion7();
            var asientoId = Guid.CreateVersion7();
            await using (var contexto = new SicafinDbContext(options))
            {
                await contexto.Database.MigrateAsync();
                await InsertarAsync(contexto, cuentaId, asientoId);

                await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

                Assert.DoesNotContain("PermiteAsientoManual", await BaseMigrableTemporal.ColumnasAsync(contexto, "CuentasContables"));
                Assert.DoesNotContain("SucursalId", await BaseMigrableTemporal.ColumnasAsync(contexto, "AsientosContables"));
                Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS Value FROM CuentasContables WHERE Codigo = '1.1.01.05.05'").SingleAsync());

                await contexto.Database.MigrateAsync();
            }

            await using var final = new SicafinDbContext(options);
            Assert.True((await final.CuentasContables.AsNoTracking().SingleAsync(c => c.Id == cuentaId)).PermiteAsientoManual);
        });
    }

    private static async Task InsertarAsync(SicafinDbContext contexto, Guid cuentaId, Guid asientoId)
    {
        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO CuentasContables (Id, Activa, Codigo, CreadoEn, Nivel, Nombre, Posteable, Tipo) " +
            "VALUES ({0}, 1, '1.1.01.05.05', '2026-01-01 00:00:00', 5, 'EFECTIVO', 1, 'Activo')",
            cuentaId.ToString().ToUpperInvariant());

        await contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO AsientosContables (Id, CreadoEn, Detalle, EsReversado, EsReverso, Estado, Fecha, Numero, Origen, Tipo) " +
            "VALUES ({0}, '2026-01-01 00:00:00', 'Asiento previo', 0, 0, 'Publicado', '2026-01-01', 1, 'MANUAL', 'Diario')",
            asientoId.ToString().ToUpperInvariant());
    }
}
