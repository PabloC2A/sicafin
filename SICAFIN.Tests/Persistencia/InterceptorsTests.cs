using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Creditos;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Interceptors;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Pruebas de aseguramiento de calidad (QA) para los interceptores de EF Core:
/// - IntegridadContableInterceptor: garantiza Débitos = Créditos antes de persistir.
/// - InmutabilidadFinancieraInterceptor: bloquea UPDATE y DELETE sobre entidades financieras inmutables.
/// </summary>
public sealed class InterceptorsTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public InterceptorsTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();

        var opciones = new DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(_conexion)
            .Options;

        _context = new SicafinDbContext(opciones);
        _context.Database.EnsureCreatedAsync().GetAwaiter().GetResult();
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    [Fact]
    public async Task IntegridadContable_AsientoPublicadoDesbalanceado_LanzaInvalidOperationException()
    {
        // Forzamos un asiento que internamente no esté balanceado antes del SaveChanges
        var asiento = AsientoContable.Crear(100, TipoAsiento.Diario, new DateOnly(2026, 1, 1), "Desbalanceado");
        asiento.AgregarPartida("1.1.01.05.05", 100m, 0m);
        asiento.AgregarPartida("2.1.01.35.05", 0m, 80m); // Desbalance: 100 vs 80

        // Usamos reflexión para simular que de alguna forma se marcó como Publicado sin validar
        typeof(AsientoContable).GetProperty(nameof(AsientoContable.Estado))!
            .SetValue(asiento, EstadoAsiento.Publicado);

        await _context.AsientosContables.AddAsync(asiento);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
        Assert.Contains("Violación de Integridad Contable", ex.Message);
        Assert.Contains("no balancea", ex.Message);
    }

    [Fact]
    public async Task IntegridadContable_AsientoBorrador_PermitePersistirDesbalanceado()
    {
        var asiento = AsientoContable.Crear(101, TipoAsiento.Diario, new DateOnly(2026, 1, 1), "Borrador en curso");
        asiento.AgregarPartida("1.1.01.05.05", 100m, 0m);

        await _context.AsientosContables.AddAsync(asiento);
        var guardados = await _context.SaveChangesAsync();

        Assert.True(guardados > 0);
    }

    [Fact]
    public async Task IntegridadContable_AsientoPublicadoBalanceado_PersisteCorrectamente()
    {
        var asiento = AsientoContable.Crear(102, TipoAsiento.Diario, new DateOnly(2026, 1, 1), "Balanceado OK");
        asiento.AgregarPartida("1.1.01.05.05", 150m, 0m);
        asiento.AgregarPartida("2.1.01.35.05", 0m, 150m);
        asiento.Publicar();

        await _context.AsientosContables.AddAsync(asiento);
        var guardados = await _context.SaveChangesAsync();

        Assert.True(guardados > 0);
    }

    [Fact]
    public async Task InmutabilidadFinanciera_ModificarAsientoPublicado_LanzaInvalidOperationException()
    {
        var asiento = AsientoContable.Crear(200, TipoAsiento.Diario, new DateOnly(2026, 1, 1), "Asiento Original");
        asiento.AgregarPartida("1.1.01.05.05", 50m, 0m);
        asiento.AgregarPartida("2.1.01.35.05", 0m, 50m);
        asiento.Publicar();

        await _context.AsientosContables.AddAsync(asiento);
        await _context.SaveChangesAsync();

        // En un nuevo contexto de seguimiento:
        _context.ChangeTracker.Clear();
        var cargado = await _context.AsientosContables.FirstAsync(a => a.Numero == 200);

        // Intentamos modificar una propiedad del asiento publicado
        typeof(AsientoContable).GetProperty(nameof(AsientoContable.Detalle))!
            .SetValue(cargado, "Intento de edición no permitida");
        _context.Entry(cargado).State = EntityState.Modified;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
        Assert.Contains("Violación de Inmutabilidad Financiera", ex.Message);
        Assert.Contains("es inmutable y no puede ser modificado", ex.Message);
    }

    [Fact]
    public async Task InmutabilidadFinanciera_EliminarAsientoPublicado_LanzaInvalidOperationException()
    {
        var asiento = AsientoContable.Crear(201, TipoAsiento.Diario, new DateOnly(2026, 1, 1), "Asiento para Eliminar");
        asiento.AgregarPartida("1.1.01.05.05", 25m, 0m);
        asiento.AgregarPartida("2.1.01.35.05", 0m, 25m);
        asiento.Publicar();

        await _context.AsientosContables.AddAsync(asiento);
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        var cargado = await _context.AsientosContables.FirstAsync(a => a.Numero == 201);
        _context.AsientosContables.Remove(cargado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
        Assert.Contains("Violación de Inmutabilidad Financiera", ex.Message);
        Assert.Contains("no puede ser eliminado", ex.Message);
    }

    [Fact]
    public async Task InmutabilidadFinanciera_EliminarMovimientoAhorro_LanzaInvalidOperationException()
    {
        var cuenta = CuentaAhorro.Abrir("AHO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), 5m, new DateOnly(2026, 1, 1));
        cuenta.Depositar(100m, cuenta.FechaApertura, "cajero1");

        await _context.CuentasAhorro.AddAsync(cuenta);
        await _context.SaveChangesAsync();

        // Intentamos marcar el movimiento de ahorro como eliminado
        var entryMovimiento = _context.ChangeTracker.Entries<MovimientoAhorro>().First();
        entryMovimiento.State = EntityState.Deleted;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
        Assert.Contains("Violación de Inmutabilidad Financiera", ex.Message);
        Assert.Contains("Los movimientos de ahorro confirmados no pueden ser modificados ni eliminados", ex.Message);
    }

    [Fact]
    public async Task InmutabilidadFinanciera_EliminarTransaccionCredito_LanzaInvalidOperationException()
    {
        var credito = Credito.Solicitar("CRE-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(),
            Guid.CreateVersion7(), null, 12m, 6m, 100m, 5000m, 12, requiereGarante: false,
            1200m, 12, new DateOnly(2026, 1, 5));
        credito.Aprobar("gerente1", new DateOnly(2026, 1, 6));
        credito.Desembolsar("cajero1", new DateOnly(2026, 1, 6));

        await _context.Creditos.AddAsync(credito);
        await _context.SaveChangesAsync();

        // Intentamos marcar la transacción de crédito como eliminada
        var entryTxn = _context.ChangeTracker.Entries<TransaccionCredito>().First();
        entryTxn.State = EntityState.Deleted;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
        Assert.Contains("Violación de Inmutabilidad Financiera", ex.Message);
        Assert.Contains("Las transacciones de crédito confirmadas no pueden ser modificadas ni eliminadas", ex.Message);
    }

    [Fact]
    public async Task InmutabilidadFinanciera_EliminarAsientoPublicadoAunqueMutenSuEstadoEnMemoria_LanzaPorOriginalValues()
    {
        var asiento = AsientoContable.Crear(202, TipoAsiento.Diario, new DateOnly(2026, 1, 1), "Publicado inmutable");
        asiento.AgregarPartida("1.1.01.05.05", 100m, 0m);
        asiento.AgregarPartida("2.1.01.35.05", 0m, 100m);
        asiento.Publicar();
        await _context.AsientosContables.AddAsync(asiento);
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        var cargado = await _context.AsientosContables.FirstAsync(a => a.Numero == 202);
        typeof(AsientoContable).GetProperty(nameof(AsientoContable.Estado))!.SetValue(cargado, EstadoAsiento.Borrador);
        _context.AsientosContables.Remove(cargado);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
        Assert.Contains("Violación de Inmutabilidad Financiera", ex.Message);
    }

    [Fact]
    public async Task InmutabilidadFinanciera_ModificarOEliminarCajaAportesAbonosYAuditoria_Rechaza()
    {
        var fecha = new DateOnly(2026, 2, 1);
        var sucursal = Sucursal.Crear("Matriz", "01");
        var caja = Caja.Crear("Ventanilla 1", sucursal.Id);
        await _context.Sucursales.AddAsync(sucursal);
        await _context.Cajas.AddAsync(caja);
        await _context.SaveChangesAsync();

        var turno = TurnoCaja.Abrir(caja.Id, Guid.CreateVersion7(), 100m, "cajero1", fechaOperativa: fecha);
        turno.RegistrarMovimiento(TipoMovimientoCaja.Entrada, 50m, "cajero1", "Ingreso");
        await _context.TurnosCaja.AddAsync(turno);

        var aporte = CuentaAporte.Abrir("APO-01-000001", Guid.CreateVersion7(), Guid.CreateVersion7(), sucursal.Id, 10m, fecha);
        aporte.Comprar(2, "cajero1", fechaValor: fecha);
        await _context.CuentasAporte.AddAsync(aporte);

        var cargo = CargoCuentaAhorro.Asignar(Guid.CreateVersion7(),
            Cargo.Crear("Mantenimiento", 5m, AplicaCargoA.Ahorro, MomentoCargo.Manual), fecha, fecha);
        cargo.Pagar(5m, fecha, "cajero1");
        await _context.CargosCuentaAhorro.AddAsync(cargo);

        var aud = AuditoriaComando.Registrar("cajero1", "Prueba", "Test", fecha, true);
        await _context.AuditoriaComandos.AddAsync(aud);
        await _context.SaveChangesAsync();

        foreach (var entity in new object[]
        {
            _context.ChangeTracker.Entries<MovimientoCaja>().First().Entity,
            _context.ChangeTracker.Entries<MovimientoAporte>().First().Entity,
            _context.ChangeTracker.Entries<AbonoCargoCuenta>().First().Entity,
            _context.ChangeTracker.Entries<AuditoriaComando>().First().Entity
        })
        {
            foreach (var state in new[] { EntityState.Modified, EntityState.Deleted })
            {
                var entry = _context.Entry(entity);
                entry.State = state;
                var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());
                Assert.Contains("Violación de Inmutabilidad Financiera", ex.Message);
                entry.State = EntityState.Unchanged;
            }
        }
    }
}
