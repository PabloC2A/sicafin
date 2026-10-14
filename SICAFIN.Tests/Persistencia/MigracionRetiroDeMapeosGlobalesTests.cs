using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Los mapeos por código de operación se retiran sin perderse: su tabla se renombra y conserva las filas para consultarlas
/// al definir los roles de cada producto, y migrar hacia atrás la devuelve con su nombre.
/// </summary>
public sealed class MigracionRetiroDeMapeosGlobalesTests
{
    private const string EsquemaAnterior = "20261013155041_MapeoRolesDeAporteYEjercicioDeExcedentes";

    [Fact]
    public async Task LaTablaSeRenombra_ConservaLasFilas_YSeRestauraAlMigrarHaciaAtras()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using var contexto = new SicafinDbContext(options);
            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
            await BaseMigrableTemporal.InsertarAsync(contexto, "MapeosContables",
                ("Id", Guid.CreateVersion7()), ("Operacion", "DEAH"), ("CuentaDebeCodigo", "1.1.01.05.05"),
                ("CuentaHaberCodigo", "2.1.01.35.05"), ("ProductoId", Guid.Empty));

            await contexto.Database.MigrateAsync();

            Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM MapeosContablesRetirados").SingleAsync());
            Assert.Equal(0, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = 'MapeosContables'").SingleAsync());

            await contexto.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);

            Assert.Equal(1, await contexto.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM MapeosContables").SingleAsync());
        });
    }
}
