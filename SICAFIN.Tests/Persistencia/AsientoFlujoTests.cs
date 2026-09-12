using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Contabilidad;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Pruebas de punta a punta con repositorios y handlers reales sobre SQLite:
/// secuencia de asientos, mapeo de partidas, auditoría, despacho de eventos
/// y regla de no desactivar cuentas con movimiento.
/// </summary>
public sealed class AsientoFlujoTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    public AsientoFlujoTests()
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

    private async Task PrepararBaseAsync()
    {
        await _context.PeriodosContables.AddAsync(PeriodoContable.Crear(2025, 10));
        await _context.CuentasContables.AddAsync(CuentaContable.Crear("1.1.01.05.05", "EFECTIVO OFICINA", true));
        await _context.CuentasContables.AddAsync(CuentaContable.Crear("2.1.01.35.05", "AHORRO A LA VISTA", true));
        await _context.SaveChangesAsync();
    }

    private RegistrarAsientoManualHandler CrearHandler(IMediator mediator)
    {
        var uow = new UnitOfWork(_context, mediator);
        return new RegistrarAsientoManualHandler(
            new AsientoRepositorio(_context),
            new CuentaContableRepositorio(_context),
            new PeriodoRepositorio(_context),
            uow,
            new FechaOperativaSistema());
    }

    private static RegistrarAsientoManual Comando() => new(
        "Ingresos",
        new DateOnly(2025, 10, 26),
        "Depósito de prueba",
        null,
        "cajero1",
        [
            new SICAFIN.Application.Contabilidad.Dtos.PartidaDto("1.1.01.05.05", 100, 0),
            new SICAFIN.Application.Contabilidad.Dtos.PartidaDto("2.1.01.35.05", 0, 100)
        ]);

    [Fact]
    public async Task RegistrarDosAsientos_SecuenciaAuditoriaYDespacho()
    {
        await PrepararBaseAsync();
        var mediator = Substitute.For<IMediator>();
        var handler = CrearHandler(mediator);

        var primero = await handler.Handle(Comando(), CancellationToken.None);
        var segundo = await handler.Handle(Comando(), CancellationToken.None);

        Assert.True(primero.EsExitoso);
        Assert.Equal(1, primero.Valor);
        Assert.Equal(2, segundo.Valor);

        _context.ChangeTracker.Clear();
        var asientos = await _context.AsientosContables.ToListAsync();
        Assert.Equal(2, asientos.Count);
        Assert.All(asientos, a =>
        {
            Assert.Equal(EstadoAsiento.Publicado, a.Estado);
            Assert.Equal("cajero1", a.CreadoPor);
            Assert.Equal(2, a.Partidas.Count);
            Assert.Empty(a.Eventos);
        });

        await mediator.Received(2).Publish(
            Arg.Is<NotificacionDominio<SICAFIN.Domain.Common.IDominioEvento>>(
                n => n.Evento is SICAFIN.Domain.Contabilidad.Eventos.AsientoPublicado),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DesactivarCuentaConMovimientos_Bloquea()
    {
        await PrepararBaseAsync();
        var mediator = Substitute.For<IMediator>();
        await CrearHandler(mediator).Handle(Comando(), CancellationToken.None);

        var uow = new UnitOfWork(_context, mediator);
        var handler = new DesactivarCuentaContableHandler(
            new CuentaContableRepositorio(_context),
            new AsientoRepositorio(_context),
            uow);

        var conMovimiento = await handler.Handle(
            new DesactivarCuentaContable("1.1.01.05.05", "admin"), CancellationToken.None);
        Assert.False(conMovimiento.EsExitoso);
        Assert.Equal("BUSINESS_RULE", conMovimiento.Errores[0].Codigo);

        await _context.CuentasContables.AddAsync(CuentaContable.Crear("1.1.01.05.06", "OTRA CAJA", true));
        await _context.SaveChangesAsync();

        var sinMovimiento = await handler.Handle(
            new DesactivarCuentaContable("1.1.01.05.06", "admin"), CancellationToken.None);
        Assert.True(sinMovimiento.EsExitoso);
    }

    [Fact]
    public async Task Rol_PermisosSePersisten()
    {
        var rol = Rol.Crear("Cajero", [Permisos.ClientesConsultar, Permisos.AhorrosOperar], "Ventanilla");
        await _context.Roles.AddAsync(rol);
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        var recargado = await _context.Roles.FirstAsync(r => r.Id == rol.Id);

        Assert.Equal([Permisos.ClientesConsultar, Permisos.AhorrosOperar], recargado.Permisos);
        Assert.True(recargado.TienePermiso(Permisos.AhorrosOperar));
        Assert.False(recargado.TienePermiso(Permisos.CreditosAprobar));
    }

    [Fact]
    public async Task AsientoRepositorio_PersistenciaYListadoPublicados()
    {
        await PrepararBaseAsync();
        var repo = new AsientoRepositorio(_context);

        var num = await repo.SiguienteNumeroAsync();
        var asiento = AsientoContable.Crear(num, TipoAsiento.Diario, new DateOnly(2025, 10, 26), "Asiento prueba");
        asiento.AgregarPartida("1.1.01.05.05", 50, 0);
        asiento.AgregarPartida("2.1.01.35.05", 0, 50);
        asiento.Publicar();

        await repo.AgregarAsync(asiento);
        await _context.SaveChangesAsync();

        var publicados = await repo.ListarPublicadosAsync(new DateOnly(2025, 10, 1), new DateOnly(2025, 10, 31));
        Assert.Single(publicados);
        Assert.Equal(50m, publicados[0].TotalDebe);
        Assert.Equal(50m, publicados[0].TotalHaber);
    }
}
