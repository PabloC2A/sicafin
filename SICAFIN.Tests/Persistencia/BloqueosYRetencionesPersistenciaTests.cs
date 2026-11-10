using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Productos;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Los bloqueos y las retenciones de fondos viven en la fila de la cuenta y en su tabla propia: lo que se guarda es lo que
/// vuelve, y una retención liberada conserva su historia.
/// </summary>
public sealed class BloqueosYRetencionesPersistenciaTests : IDisposable
{
    private static readonly DateOnly Dia = new(2026, 10, 14);

    private readonly SqliteConnection _conexion;
    private readonly DbContextOptions<SicafinDbContext> _opciones;

    public BloqueosYRetencionesPersistenciaTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        _opciones = new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(_conexion).Options;
        using var contexto = new SicafinDbContext(_opciones);
        contexto.Database.EnsureCreated();
    }

    public void Dispose() => _conexion.Dispose();

    [Fact]
    public async Task BloqueosYRetenciones_SeGuardanYVuelvenIguales()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000601", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Dia, terminos: TerminosAhorro.Crear(permiteGravamen: true, limiteGravamen: 500m));
        cuenta.Depositar(200m, Dia, "CAJERO1");
        cuenta.Bloquear(AlcanceDeBloqueo.Creditos, "Orden judicial", "GERENTE1");
        var vigente = cuenta.RetenerFondos(50m, "Garantía", gravamen: false, Dia, "GERENTE1");
        var liberada = cuenta.RetenerFondos(100m, "Gravamen de crédito", gravamen: true, Dia, "GERENTE1");
        cuenta.LiberarFondos(liberada.Id, Dia, "GERENTE2");

        await using (var escritura = new SicafinDbContext(_opciones))
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = new SicafinDbContext(_opciones);
        var leida = await lectura.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuenta.Id);

        Assert.True(leida.BloqueoDeCreditos);
        Assert.False(leida.BloqueoDeDebitos);
        Assert.Equal("Orden judicial", leida.MotivoBloqueoDeCreditos);
        Assert.Null(leida.MotivoBloqueoDeDebitos);
        Assert.Equal(2, leida.Retenciones.Count);
        Assert.Equal(50m, leida.FondosRetenidos);
        Assert.Equal(150m, leida.SaldoDisponible);

        var a = leida.Retenciones.Single(r => r.Id == vigente.Id);
        Assert.True(a.EstaVigente);
        Assert.False(a.Gravamen);
        var b = leida.Retenciones.Single(r => r.Id == liberada.Id);
        Assert.False(b.EstaVigente);
        Assert.True(b.Gravamen);
        Assert.Equal(Dia, b.FechaLiberacion);
        Assert.Equal("GERENTE2", b.LiberadaPor);
    }

    [Fact]
    public async Task ActividadAbandonoYDividendo_SeGuardanYVuelven()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000603", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Dia);
        cuenta.Depositar(100m, Dia, "CAJERO1");
        cuenta.AcreditarDividendo(5m, Dia, "GERENTE1", Guid.CreateVersion7());
        cuenta.MarcarInactiva();
        cuenta.MarcarDormida();
        cuenta.Abandonar(Dia.AddDays(400), "SISTEMA");
        await using (var escritura = new SicafinDbContext(_opciones))
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using var lectura = new SicafinDbContext(_opciones);
        var leida = await lectura.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuenta.Id);

        Assert.Equal(ActividadDeCuenta.Abandonada, leida.Actividad);
        Assert.Equal(EstadoCuentaAhorro.Cerrada, leida.Estado);
        Assert.Contains(leida.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Dividendo && m.Monto == 5m);
        Assert.Contains(leida.Movimientos, m => m.Tipo == TipoMovimientoAhorro.Abandono && m.Monto == 105m);
        Assert.Equal(0m, leida.Saldo);
    }

    [Fact]
    public async Task UnaRetencionLiberadaDespuesDeGuardada_SeActualizaEnLaMismaFila()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000602", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), 2m, Dia);
        cuenta.Depositar(100m, Dia, "CAJERO1");
        var retencion = cuenta.RetenerFondos(40m, "Garantía", gravamen: false, Dia, "GERENTE1");
        await using (var escritura = new SicafinDbContext(_opciones))
        {
            escritura.CuentasAhorro.Add(cuenta);
            await escritura.SaveChangesAsync();
        }

        await using (var edicion = new SicafinDbContext(_opciones))
        {
            var cargada = await edicion.CuentasAhorro.SingleAsync(c => c.Id == cuenta.Id);
            cargada.LiberarFondos(retencion.Id, Dia, "GERENTE1");
            await edicion.SaveChangesAsync();
        }

        await using var lectura = new SicafinDbContext(_opciones);
        var leida = await lectura.CuentasAhorro.AsNoTracking().SingleAsync(c => c.Id == cuenta.Id);
        Assert.Single(leida.Retenciones);
        Assert.Equal(0m, leida.FondosRetenidos);
    }
}
