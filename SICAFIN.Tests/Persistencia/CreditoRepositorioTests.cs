using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

public sealed class CreditoRepositorioTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ProvisionTrasConsultarCredito_ReutilizaAgregadoSinConflictoDeSeguimiento(bool pagado)
    {
        SQLitePCL.Batteries_V2.Init();
        await using var connection = new SqliteConnection("DataSource=:memory:"); await connection.OpenAsync();
        await using var db = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var fecha = new DateOnly(2026, 10, 3);
        var credito = Credito.Solicitar("CRE-01-000021",Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),null,12m,24m,100m,10000m,24,false,1200m,12,fecha);
        credito.Aprobar("supervisor",fecha); credito.Desembolsar("cajero",fecha);
        credito.AjustarProvisionA(12m);
        if (pagado) credito.AplicarPagoConCargos(credito.TotalAdeudado(fecha),fecha,Guid.NewGuid(),"cajero");
        db.Creditos.Add(credito); await db.SaveChangesAsync();
        var repo = new CreditoRepositorio(db);
        var consultado = await repo.ObtenerPorIdAsync(credito.Id);
        var lote = pagado ? await repo.ListarConProvisionNoActivaAsync() : await repo.ListarActivosAsync();
        var aProvisionar = Assert.Single(lote);
        Assert.Same(consultado,aProvisionar);
        aProvisionar.AjustarProvisionA(0m); repo.Actualizar(aProvisionar); await db.SaveChangesAsync();
        Assert.Equal(0m,(await db.Creditos.AsNoTracking().SingleAsync()).ProvisionAcumulada);
        Assert.Single(db.ChangeTracker.Entries<Credito>());
    }

    [Fact]
    public async Task RecargarCredito_ConservaUltimoPagoYOrdenDelCronograma()
    {
        SQLitePCL.Batteries_V2.Init();
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(connection).Options;
        await using var db = new SicafinDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var c = Credito.Solicitar("CRE-01-000001", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            null, 12m, 24m, 100m, 10000m, 24, false, 1200m, 12, new DateOnly(2026, 10, 3));
        c.Aprobar("qa", new DateOnly(2026, 10, 3));
        c.Desembolsar("qa", new DateOnly(2026, 10, 3));
        c.AplicarPagoConCargos(100m, new DateOnly(2026, 10, 3), Guid.NewGuid(), "qa");
        c.AplicarPagoConCargos(6.62m, new DateOnly(2026, 10, 3), Guid.NewGuid(), "qa");
        db.Creditos.Add(c);
        // Invertir las claves evidencia que un GUID no expresa el orden del movimiento.
        for (var i = 0; i < c.Transacciones.Count; i++)
            db.Entry(c.Transacciones[i]).Property("Id").CurrentValue = new Guid($"{9-i:00000000}-0000-0000-0000-000000000001");
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var loaded = await new CreditoRepositorio(db).ObtenerPorIdAsync(c.Id);
        Assert.NotNull(loaded);
        Assert.Equal(6.62m, loaded.Transacciones[^1].Monto);
        loaded.ReversarUltimoPago("Prueba", "qa", new DateOnly(2026, 10, 3));
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        loaded = await new CreditoRepositorio(db).ObtenerPorIdAsync(c.Id);
        Assert.Equal(6.62m, loaded!.Cuotas.Single(q => q.Numero == 1).SaldoCuota);
    }
}
