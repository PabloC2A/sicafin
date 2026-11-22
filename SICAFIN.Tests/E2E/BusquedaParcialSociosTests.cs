using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Respaldo;

namespace SICAFIN.Tests.E2E;

public sealed class BusquedaParcialSociosTests : E2EJourneyTest
{
    private const string MigracionAnterior = "20261121164925_IndicesPadronYConcurrenciaAhorro";

    [Fact]
    public async Task IndiceBuscaSociosAnterioresYConservaCoincidenciasLiteralesTrasCambios()
    {
        var mundo = await MundoLogueadoAsync("indice-busqueda");
        var socioId = await SocioActivoAsync(mundo, "1710034065");
        await Db(mundo, async db =>
        {
            var migrador = db.GetService<IMigrator>();
            await migrador.MigrateAsync(MigracionAnterior);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE Clientes SET Nombres = 'ÁNGEL', Apellidos = 'GÓMEZ"_%'
                WHERE Id = {socioId}
                """);
            await migrador.MigrateAsync();
            return true;
        });

        foreach (var termino in new[] { "00340", "  ÁNGEL gó  ", "\"_%", "GO", "el" })
        {
            var esperado = termino == "GO" ? Array.Empty<Guid>() : new[] { socioId };
            var selector = await Send(mundo, new BuscarSociosOperativos(termino));
            Exitoso(selector, "buscar desde el selector");
            Assert.Equal(esperado, selector.Valor.Items.Select(s => s.Id));
            var padron = await Send(mundo, new ListarClientes(Busqueda: termino));
            Exitoso(padron, "buscar desde el padrón");
            Assert.Equal(esperado, padron.Valor.Items.Select(s => s.Id));
        }

        var nuevo = await SocioActivoAsync(mundo, "1710034073");
        var insertado = await Send(mundo, new BuscarSociosOperativos("003407"));
        Exitoso(insertado, "indexar inserción");
        Assert.Equal(nuevo, Assert.Single(insertado.Valor.Items).Id);

        await Db(mundo, db => db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE Clientes SET Nombres = 'Clara', Apellidos = 'Villa'
            WHERE Id = {socioId}
            """));
        await Db(mundo, db => db.Database.ExecuteSqlRawAsync("VACUUM"));
        var anterior = await Send(mundo, new BuscarSociosOperativos("ángel"));
        Exitoso(anterior, "retirar coincidencia anterior");
        Assert.Empty(anterior.Valor.Items);
        var actualizado = await Send(mundo, new BuscarSociosOperativos("ara vil"));
        Exitoso(actualizado, "indexar el nombre actualizado");
        Assert.Equal(socioId, Assert.Single(actualizado.Valor.Items).Id);
    }

    [Fact]
    public async Task BusquedasFrecuentes_ConservanTotalOrdenYFiltroAunqueElPrefijoNoAlcance()
    {
        var mundo = await MundoLogueadoAsync("busquedas-frecuentes");
        await Db(mundo, db => db.Database.ExecuteSqlRawAsync("""
            WITH RECURSIVE secuencia(x) AS (
                SELECT 1 UNION ALL SELECT x + 1 FROM secuencia WHERE x < 2200
            )
            INSERT INTO Clientes
                (Id, NumeroCliente, NumeroDocumento, TipoDocumento, Nombres, Apellidos, Estado, SucursalId, FechaIngreso, CreadoEn)
            SELECT printf('00000000-0000-7000-8000-%012x', x), printf('QA-%04d', x), printf('DOC000-%04d', x),
                'Pasaporte', printf('Socio %04d', x), CASE WHEN x <= 600 THEN 'Alfa' ELSE 'Zulu Grupo' END,
                CASE WHEN x % 2 = 0 THEN 'Activo' ELSE 'Pendiente' END,
                (SELECT Id FROM Sucursales LIMIT 1), '2026-10-03', '2026-10-03 12:00:00'
            FROM secuencia
            """));

        var numerica = await Send(mundo, new ListarClientes(Busqueda: "000", Pagina: 2));
        Exitoso(numerica, "búsqueda numérica frecuente con página en el prefijo");
        Assert.Equal(2200, numerica.Valor.Total);
        Assert.Equal("QA-0021", numerica.Valor.Items[0].NumeroCliente);
        Assert.Equal("QA-0040", numerica.Valor.Items[^1].NumeroCliente);

        var texto = await Send(mundo, new BuscarSociosOperativos("grupo", Pagina: 2, TamanoPagina: 6));
        Exitoso(texto, "búsqueda de texto fuera del prefijo");
        Assert.Equal(1600, texto.Valor.Total);
        Assert.Equal("QA-0607", texto.Valor.Items[0].NumeroCliente);
        Assert.Equal("QA-0612", texto.Valor.Items[^1].NumeroCliente);

        var filtrada = await Send(mundo, new ListarClientes(Busqueda: "grupo", Estado: "Activo", Pagina: 40));
        Exitoso(filtrada, "página profunda con filtro de estado");
        Assert.Equal(800, filtrada.Valor.Total);
        Assert.Equal("QA-2162", filtrada.Valor.Items[0].NumeroCliente);
        Assert.Equal("QA-2200", filtrada.Valor.Items[^1].NumeroCliente);
    }

    [Fact]
    public async Task ConteoIndexado_RespetaLasCoincidenciasLiteralesConLetrasDePlegadoEspecial()
    {
        var mundo = await MundoLogueadoAsync("plegado-indice");
        await Db(mundo, db => db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Clientes
                (Id, NumeroCliente, NumeroDocumento, TipoDocumento, Nombres, Apellidos, Estado, SucursalId, FechaIngreso, CreadoEn)
            SELECT '00000000-0000-7000-8000-000000000001', 'QA-01', 'DOC-01', 'Pasaporte',
                   'KELVIN', 'SOL', 'Activo', Id, '2026-10-03', '2026-10-03 12:00:00' FROM Sucursales LIMIT 1;
            INSERT INTO Clientes
                (Id, NumeroCliente, NumeroDocumento, TipoDocumento, Nombres, Apellidos, Estado, SucursalId, FechaIngreso, CreadoEn)
            SELECT '00000000-0000-7000-8000-000000000002', 'QA-02', 'DOC-02', 'Pasaporte',
                   'KELVIN', 'ſOL', 'Activo', Id, '2026-10-03', '2026-10-03 12:00:00' FROM Sucursales LIMIT 1;
            """));

        foreach (var termino in new[] { "kelvin", "sol", "doc 01" })
        {
            var pagina = await Send(mundo, new ListarClientes(Busqueda: termino));
            Exitoso(pagina, "contar coincidencias literales");
            Assert.Equal(termino == "doc 01" ? 0 : 1, pagina.Valor.Total);
            if (pagina.Valor.Total == 1) Assert.Equal("QA-01", Assert.Single(pagina.Valor.Items).NumeroCliente);
        }
    }

    [Theory]
    [InlineData(MigracionAnterior)]
    [InlineData("20261121190000_IndiceBusquedaParcialDeSocios")]
    public async Task RespaldoAnteriorARecibos_SeActualizaYRecuperaSinModificarElOriginal(string migracion)
    {
        var mundo = await MundoLogueadoAsync("respaldo-anterior-indice");
        var socioId = await SocioActivoAsync(mundo, "1710034065");
        using var ambito = mundo.Boot.Services.CreateScope();
        var db = ambito.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var respaldos = ambito.ServiceProvider.GetRequiredService<GestorRespaldosLocales>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync(migracion);
        var respaldo = await respaldos.CrearAsync();
        var original = await File.ReadAllBytesAsync(respaldo);
        await migrador.MigrateAsync();

        await respaldos.ProgramarRecuperacionAsync(respaldo, ClaveAdmin);

        Assert.True(respaldos.HayRecuperacionPendiente);
        GestorRespaldosLocales.AplicarPendiente(db.Database.GetConnectionString()!, mundo.Boot.Services.GetRequiredService<AccesoExclusivoBase>());

        Assert.False(respaldos.HayRecuperacionPendiente);
        Assert.Contains("aplicada correctamente", respaldos.UltimoResultado);
        Assert.Equal(original, await File.ReadAllBytesAsync(respaldo));
        Assert.True(await db.Clientes.AnyAsync(c => c.Id == socioId));
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM RecibosCajaRemota").SingleAsync());
    }

    [Fact]
    public async Task RespaldoConMigracionDeRecibosRegistradaPeroSinTabla_SeRechaza()
    {
        var mundo = await MundoLogueadoAsync("respaldo-inconsistente");
        using var ambito = mundo.Boot.Services.CreateScope();
        var db = ambito.ServiceProvider.GetRequiredService<SicafinDbContext>();
        var respaldos = ambito.ServiceProvider.GetRequiredService<GestorRespaldosLocales>();
        var respaldo = await respaldos.CrearAsync();
        var conexion = new SqliteConnectionStringBuilder(db.Database.GetConnectionString()) { DataSource = respaldo, Pooling = false };
        await using (var copia = new SqliteConnection(conexion.ConnectionString))
        {
            await copia.OpenAsync();
            using var borrar = copia.CreateCommand();
            borrar.CommandText = "DROP TABLE RecibosCajaRemota";
            await borrar.ExecuteNonQueryAsync();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => respaldos.ProgramarRecuperacionAsync(respaldo, ClaveAdmin));

        Assert.False(respaldos.HayRecuperacionPendiente);
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM RecibosCajaRemota").SingleAsync());
    }
}
