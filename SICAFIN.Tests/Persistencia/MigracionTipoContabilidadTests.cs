using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Una base con productos de ahorro ya creados tiene que sobrevivir a la migración que añade el tipo de contabilidad
/// (columna nueva NOT NULL con valor por defecto Caja) y poder deshacerse sin perder los productos.
/// </summary>
public sealed class MigracionTipoContabilidadTests
{
    private const string EsquemaAnterior = "20261009173942_MapeosRolYActividadFinanciera";

    [Fact]
    public async Task ProductosExistentes_AlMigrar_QuedanConContabilidadDeCaja()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            var id = Guid.CreateVersion7();
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("TipoContabilidad", await BaseMigrableTemporal.ColumnasAsync(antes, "ProductosAhorro"));
                await InsertarProductoAsync(antes, id, "Vista previa");
            }

            await using (var despues = new SicafinDbContext(options))
            {
                await despues.Database.MigrateAsync();

                var producto = await despues.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Id == id);
                Assert.Equal(TipoContabilidadAhorro.Caja, producto.TipoContabilidad);
                Assert.Equal("Vista previa", producto.Nombre);
                Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
            }
        });
    }

    [Fact]
    public async Task MigrarHaciaAtras_QuitaLaColumnaSinPerderLosProductos()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var contexto = new SicafinDbContext(options))
            {
                await contexto.Database.MigrateAsync();
                contexto.ProductosAhorro.Add(ProductoAhorro.Crear("Vista nueva", "VIST", TipoProductoAhorro.Vista, 2m));
                await contexto.SaveChangesAsync();

                await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

                Assert.DoesNotContain("TipoContabilidad", await BaseMigrableTemporal.ColumnasAsync(contexto, "ProductosAhorro"));
                Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                    "SELECT COUNT(*) AS Value FROM ProductosAhorro WHERE Nombre = 'Vista nueva'").SingleAsync());

                await contexto.Database.MigrateAsync();
            }

            await using var final = new SicafinDbContext(options);
            var producto = await final.ProductosAhorro.AsNoTracking().SingleAsync(p => p.Nombre == "Vista nueva");
            Assert.Equal(TipoContabilidadAhorro.Caja, producto.TipoContabilidad);
        });
    }

    private static Task<int> InsertarProductoAsync(SicafinDbContext contexto, Guid id, string nombre) =>
        contexto.Database.ExecuteSqlRawAsync(
            "INSERT INTO ProductosAhorro (Id, Activo, CreadoEn, Nombre, SaldoMinimoApertura, TasaInteresAnual, Tipo) " +
            "VALUES ({0}, 1, '2026-01-01 00:00:00', {1}, '10.00', '2.500', 'Vista')",
            id.ToString().ToUpperInvariant(), nombre);
}
