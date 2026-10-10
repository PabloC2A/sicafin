using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Los cargos del catálogo que ya existían (de clientes, créditos o ahorros, con los momentos de siempre) tienen que
/// sobrevivir a la migración de los cargos de ahorro: pasan a monto fijo, sin calendario ni cuenta de ingreso propia.
/// </summary>
public sealed class MigracionCargosAhorroTests
{
    private const string EsquemaAnterior = "20261009194316_RetencionImpuestoPorProductoYCuenta";

    private static readonly Guid Inscripcion = Guid.CreateVersion7();
    private static readonly Guid MantenimientoAhorro = Guid.CreateVersion7();

    private static Task<int> InsertarCargoAsync(SicafinDbContext contexto, Guid id, string nombre, string aplicaA, string momento) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO Cargos (Id, Activo, AplicaA, CreadoEn, EsMulta, Momento, Monto, Nombre) " +
            "VALUES ({0}, 1, {1}, '2026-01-01 00:00:00', 0, {2}, '5.00', {3})",
            id.ToString().ToUpperInvariant(), aplicaA, momento, nombre);

    [Fact]
    public async Task CargosExistentes_PasanAMontoFijoSinCalendario()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("TipoCalculo", await BaseMigrableTemporal.ColumnasAsync(antes, "Cargos"));
                await InsertarCargoAsync(antes, Inscripcion, "Inscripción", "Cliente", "Inscripcion");
                await InsertarCargoAsync(antes, MantenimientoAhorro, "Mantenimiento", "Ahorro", "Manual");
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
            var cargos = await despues.Cargos.AsNoTracking().ToListAsync();
            Assert.Equal(2, cargos.Count);
            Assert.All(cargos, c =>
            {
                Assert.Equal(TipoCalculoCargo.Fijo, c.TipoCalculo);
                Assert.Equal(5m, c.Monto);
                Assert.Null(c.MesCobro);
                Assert.Null(c.DiaCobro);
                Assert.Null(c.Intervalo);
                Assert.Null(c.CuentaIngresoCodigo);
                Assert.True(c.Activo);
            });
            Assert.Equal(MomentoCargo.Inscripcion, cargos.Single(c => c.Id == Inscripcion).Momento);
            Assert.Equal(AplicaCargoA.Ahorro, cargos.Single(c => c.Id == MantenimientoAhorro).AplicaA);

            // Las tablas nuevas nacen vacías y utilizables.
            Assert.Equal(0, await despues.CargosCuentaAhorro.CountAsync());
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaLoNuevoSinPerderLosCargosExistentes()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await InsertarCargoAsync(contexto, Inscripcion, "Inscripción", "Cliente", "Inscripcion");
            await contexto.Database.MigrateAsync();

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            Assert.DoesNotContain("TipoCalculo", await BaseMigrableTemporal.ColumnasAsync(contexto, "Cargos"));
            Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM Cargos WHERE Nombre = 'Inscripción'").SingleAsync());

            await contexto.Database.MigrateAsync();
            Assert.Equal(TipoCalculoCargo.Fijo,
                (await contexto.Cargos.AsNoTracking().SingleAsync(c => c.Id == Inscripcion)).TipoCalculo);
        });
    }
}
