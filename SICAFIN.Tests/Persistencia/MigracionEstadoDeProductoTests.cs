using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// El estado del producto agrega la marca «desactivado por una persona». Los productos que ya existían la reciben en falso:
/// el sistema no puede saber si uno inactivo se retiró a propósito o nunca se habilitó, así que queda pendiente (el aviso
/// es inofensivo y se resuelve habilitándolo o descartándolo); los activos siguen activos.
/// </summary>
public sealed class MigracionEstadoDeProductoTests
{
    private const string EsquemaAnterior = "20261013222834_CorreccionDeMovimientosDeAhorro";

    private static readonly string[] Tablas = ["ProductosAhorro", "ProductosCredito", "ProductosAporte"];
    private static readonly Guid Activo = Guid.Parse("00000000-0000-0000-0000-0000000000F1");
    private static readonly Guid Inactivo = Guid.Parse("00000000-0000-0000-0000-0000000000F2");

    [Fact]
    public async Task ProductosExistentes_ConservanSuActividadYLosInactivosQuedanPendientes()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                Assert.DoesNotContain("DesactivadoPorUsuario",
                    await BaseMigrableTemporal.ColumnasAsync(antes, "ProductosCredito"));
                await BaseMigrableTemporal.InsertarAsync(antes, "ProductosCredito",
                    ("Id", Activo), ("Nombre", "Activo"), ("Activo", 1));
                await BaseMigrableTemporal.InsertarAsync(antes, "ProductosCredito",
                    ("Id", Inactivo), ("Nombre", "Inactivo"), ("Activo", 0));
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            foreach (var tabla in Tablas)
                Assert.Contains("DesactivadoPorUsuario", await BaseMigrableTemporal.ColumnasAsync(despues, tabla));
            // Activo conserva su valor y la marca de la persona queda en falso para todos.
            var filas = await despues.Database.SqlQueryRaw<string>(
                "SELECT Nombre || '|' || Activo || '|' || DesactivadoPorUsuario AS Value FROM ProductosCredito ORDER BY Nombre")
                .ToListAsync();
            Assert.Equal(["Activo|1|0", "Inactivo|0|0"], filas);
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());

            await despues.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            foreach (var tabla in Tablas)
                Assert.DoesNotContain("DesactivadoPorUsuario", await BaseMigrableTemporal.ColumnasAsync(despues, tabla));
            await despues.Database.MigrateAsync();
        });
    }
}
