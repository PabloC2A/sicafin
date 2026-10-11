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
/// y la agencia del asiento manual.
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

    /// <summary>Período de octubre, dos cuentas de detalle y la matriz, que es la agencia por omisión de un asiento.</summary>
    private async Task<Sucursal> PrepararBaseAsync()
    {
        var matriz = Sucursal.Crear("Matriz", "01");
        await _context.Sucursales.AddAsync(matriz);
        await _context.PeriodosContables.AddAsync(PeriodoContable.Crear(2025, 10));
        await _context.CuentasContables.AddAsync(CuentaContable.Crear("1.1.01.05.05", "EFECTIVO OFICINA", true));
        await _context.CuentasContables.AddAsync(CuentaContable.Crear("2.1.01.35.05", "AHORRO A LA VISTA", true));
        await _context.SaveChangesAsync();
        return matriz;
    }

    private RegistrarAsientoManualHandler CrearHandler(IMediator mediator)
    {
        var uow = new UnitOfWork(_context, mediator);
        var fecha = Substitute.For<IFechaOperativa>();
        fecha.Hoy.Returns(new DateOnly(2025, 10, 27));
        return new RegistrarAsientoManualHandler(
            new AsientoRepositorio(_context),
            new CuentaContableRepositorio(_context),
            new PeriodoRepositorio(_context),
            new CierreContableRepositorio(_context),
            new SucursalRepositorio(_context),
            fecha,
            uow);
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
            Arg.Is<NotificacionDominio<SICAFIN.Domain.Contabilidad.Eventos.AsientoPublicado>>(
                n => n.Evento.Numero > 0),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DesactivarCuentaConMovimientos_SeDesactivaYLaHistoriaQueda()
    {
        await PrepararBaseAsync();
        var mediator = Substitute.For<IMediator>();
        await CrearHandler(mediator).Handle(Comando(), CancellationToken.None);

        var handler = new DesactivarCuentaContableHandler(
            new CuentaContableRepositorio(_context), new UnitOfWork(_context, mediator));

        var resultado = await handler.Handle(
            new DesactivarCuentaContable("1.1.01.05.05", "admin"), CancellationToken.None);

        Assert.True(resultado.EsExitoso);
        _context.ChangeTracker.Clear();
        Assert.False((await _context.CuentasContables.SingleAsync(c => c.Codigo == "1.1.01.05.05")).Activa);
        Assert.Single(await _context.AsientosContables.ToListAsync());
    }

    [Fact]
    public async Task AsientoManual_PersisteLaAgenciaYLaBanderaDeLaCuenta()
    {
        var matriz = await PrepararBaseAsync();
        var mediator = Substitute.For<IMediator>();
        var control = CuentaContable.Crear("2.1.01.35.06", "CONTROL", true, permiteAsientoManual: false);
        await _context.CuentasContables.AddAsync(control);
        await _context.SaveChangesAsync();

        var resultado = await CrearHandler(mediator).Handle(Comando(), CancellationToken.None);

        Assert.True(resultado.EsExitoso, string.Join(" | ", resultado.Errores.Select(e => e.Mensaje)));
        _context.ChangeTracker.Clear();
        var asiento = await _context.AsientosContables.SingleAsync();
        Assert.Equal(matriz.Id, asiento.SucursalId);
        Assert.True(asiento.EsManual);
        Assert.False((await _context.CuentasContables.SingleAsync(c => c.Codigo == "2.1.01.35.06")).PermiteAsientoManual);
        Assert.True((await _context.CuentasContables.SingleAsync(c => c.Codigo == "1.1.01.05.05")).PermiteAsientoManual);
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
