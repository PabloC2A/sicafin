using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// La migración del devengo diario y de la provisión diaria agrega el interés causado y la fecha de su último devengo a las
/// cuentas, la provisión acumulada a los créditos y la fecha y el ajuste a las provisiones. Sobre una base con historia
/// rellena: cada provisión mensual previa queda datada al fin de su mes con ajuste igual a su monto, la acumulada de cada
/// crédito es la suma de sus provisiones y el devengo de cada cuenta arranca en su último abono.
/// </summary>
public sealed class MigracionDevengoYProvisionDiariaTests
{
    private const string EsquemaAnterior = "20261012003857_LibroMovimientosAhorro";

    private static readonly Guid ConProvisiones = Guid.Parse("00000000-0000-0000-0000-0000000000D1");
    private static readonly Guid SinProvisiones = Guid.Parse("00000000-0000-0000-0000-0000000000D2");
    private static readonly Guid Cuenta = Guid.Parse("00000000-0000-0000-0000-0000000000E1");

    [Fact]
    public async Task AjustesIntradia_MigraSinPerderHistoriaYConservaAmbosAjustes()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            var fecha = new DateOnly(2026,11,14);
            var anteriorId = Guid.NewGuid();
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync("20261014182747_InactividadDeCuentasDeAhorro");
                await BaseMigrableTemporal.InsertarAsync(antes,"Creditos",("Id",ConProvisiones),("NumeroCredito","CRE-01-000021"));
                await BaseMigrableTemporal.InsertarAsync(antes,"ProvisionesCartera",("Id",anteriorId),("CreditoId",ConProvisiones),
                    ("CreadoEn","2026-11-14 00:00:00"),("Fecha","2026-11-14"),("Anio",2026),("Mes",11),("RangoCodigo","A2"),("Monto","1.00"),("Ajuste","1.00"));
            }
            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();
            despues.ProvisionesCartera.Add(SICAFIN.Domain.Creditos.ProvisionCartera.Crear(fecha,ConProvisiones,"A1",0m,0m,-1m));
            await despues.SaveChangesAsync();
            var filas = await despues.ProvisionesCartera.AsNoTracking().ToListAsync();
            Assert.Equal(2,filas.Count);
            Assert.Contains(filas,p=>p.Id==anteriorId&&p.Monto==1m&&p.Ajuste==1m);
            Assert.Equal(0m,filas.Sum(p=>p.Ajuste));
            Assert.Empty(await despues.Database.GetPendingMigrationsAsync());
        });
    }

    [Fact]
    public async Task BaseConHistoria_RellenaFechasAjustesAcumuladaYDevengo()
    {
        await BaseMigrableTemporal.EjecutarAsync(async options =>
        {
            await using (var antes = new SicafinDbContext(options))
            {
                await antes.GetService<IMigrator>().MigrateAsync(EsquemaAnterior);
                await BaseMigrableTemporal.InsertarAsync(antes, "Creditos", ("Id", ConProvisiones), ("NumeroCredito", "CRE-01-000001"));
                await BaseMigrableTemporal.InsertarAsync(antes, "Creditos", ("Id", SinProvisiones), ("NumeroCredito", "CRE-01-000002"));
                await Provision(antes, 2026, 2, "10.10"); // febrero de 2026 no es bisiesto: termina el 28
                await Provision(antes, 2026, 3, "5.25");
                await BaseMigrableTemporal.InsertarAsync(antes, "CuentasAhorro",
                    ("Id", Cuenta), ("NumeroCuenta", "AHO-01-000001"), ("FechaApertura", "2026-01-10"), ("FechaUltimoInteres", "2026-03-31"));
            }

            await using var despues = new SicafinDbContext(options);
            await despues.Database.MigrateAsync();

            Assert.Equal(["2026-02-28|10.10", "2026-03-31|5.25"], await despues.Database.SqlQueryRaw<string>(
                "SELECT Fecha || '|' || Ajuste AS Value FROM ProvisionesCartera ORDER BY Fecha").ToListAsync());
            Assert.Equal("15.35", await Texto(despues, Acumulada, ConProvisiones));
            Assert.Equal("0.0", await Texto(despues, Acumulada, SinProvisiones));
            Assert.Equal("2026-03-31", await Texto(despues, UltimoDevengo, Cuenta));
        });
    }

    private static Task Provision(SicafinDbContext contexto, int anio, int mes, string monto) =>
        BaseMigrableTemporal.InsertarAsync(contexto, "ProvisionesCartera",
            ("Id", Guid.CreateVersion7()), ("CreditoId", ConProvisiones), ("Anio", anio), ("Mes", mes), ("Monto", monto));

    private const string Acumulada = "SELECT CAST(ProvisionAcumulada AS TEXT) AS Value FROM Creditos WHERE Id = {0}";
    private const string UltimoDevengo = "SELECT FechaUltimoDevengo AS Value FROM CuentasAhorro WHERE Id = {0}";

    private static Task<string> Texto(SicafinDbContext contexto, string consulta, Guid id) =>
        contexto.Database.SqlQueryRaw<string>(consulta, id.ToString().ToUpperInvariant()).SingleAsync();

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
