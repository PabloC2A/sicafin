using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Domain.Clientes;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Persistencia;

/// <summary>
/// Pruebas de regresión de los bugs 1 y 2: la secuencia persistente genera
/// números únicos por sucursal y el historial de estados se persiste.
/// </summary>
public sealed class ClientePersistenciaTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly SicafinDbContext _context;

    private const string CedulaUno = "1101010104";
    private const string CedulaDos = "1701234567";

    public ClientePersistenciaTests()
    {
        _conexion = new SqliteConnection("DataSource=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<SicafinDbContext>()
            .UseSqlite(_conexion)
            .Options;
        _context = new SicafinDbContext(opciones);
        _context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    [Fact]
    public async Task ListarClientes_ConsultaTotalesPorEstadoEnElPadronCompleto()
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        _context.Sucursales.Add(sucursal);
        for (var i = 1; i <= 305; i++)
        {
            var socio = Cliente.Crear($"CLI-01-{i:D6}", $"PAS{i:D6}", TipoDocumento.Pasaporte,
                "Socio", "Prueba", sucursal.Id, new DateOnly(2026, 1, 1), "operador");
            if (i <= 303) socio.Aprobar("operador");
            if (i == 301) socio.Suspender("operador");
            if (i == 302) socio.Cerrar("operador");
            if (i == 303) socio.Retirar("operador");
            if (i == 304) socio.Rechazar("operador", "Prueba");
            _context.Clientes.Add(socio);
        }
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var handler = new ListarClientesHandler(new ClienteRepositorio(_context));
        async Task<int> Contar(string? estado)
        {
            var resultado = await handler.Handle(new ListarClientes(Estado: estado, TamanoPagina: 1), default);
            Assert.True(resultado.EsExitoso);
            return resultado.Valor.Total;
        }

        Assert.Equal(305, await Contar(null));
        Assert.Equal(300, await Contar(nameof(EstadoCliente.Activo)));
        Assert.Equal(1, await Contar(nameof(EstadoCliente.Pendiente)));
        Assert.Equal(1, await Contar(nameof(EstadoCliente.Suspendido)));
        Assert.Equal(1, await Contar(nameof(EstadoCliente.Rechazado)));
        Assert.Equal(1, await Contar(nameof(EstadoCliente.Cerrado)));
        Assert.Equal(1, await Contar(nameof(EstadoCliente.Retirado)));
    }

    [Fact]
    public async Task Secuencia_AvanzaPorSucursal()
    {
        var secuencias = new SecuenciaNumeroCliente(_context);
        var sucursal = Guid.CreateVersion7();
        var otraSucursal = Guid.CreateVersion7();

        var primero = await secuencias.SiguienteAsync(sucursal);
        await _context.SaveChangesAsync();
        var segundo = await secuencias.SiguienteAsync(sucursal);
        await _context.SaveChangesAsync();
        var otra = await secuencias.SiguienteAsync(otraSucursal);
        await _context.SaveChangesAsync();

        Assert.Equal(1, primero);
        Assert.Equal(2, segundo);
        Assert.Equal(1, otra);
    }

    [Fact]
    public async Task Secuencia_DosLlamadasEnMismaUnidadDeTrabajoSinGuardar_NoColisionan()
    {
        var secuencias = new SecuenciaNumeroCliente(_context);
        var sucursal = Guid.CreateVersion7();

        var primero = await secuencias.SiguienteAsync(sucursal);
        var segundo = await secuencias.SiguienteAsync(sucursal);
        await _context.SaveChangesAsync();

        Assert.Equal(1, primero);
        Assert.Equal(2, segundo);
    }

    [Fact]
    public async Task RegistrarCliente_PersisteNumeroEHistorial()
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        await _context.Sucursales.AddAsync(sucursal);
        await _context.SaveChangesAsync();

        var secuencias = new SecuenciaNumeroCliente(_context);
        var numero = GeneradorNumeroCliente.Generar(sucursal.Codigo, await secuencias.SiguienteAsync(sucursal.Id));

        var cliente = Cliente.Crear(
            numero, CedulaUno, TipoDocumento.Cedula, "Juan", "Perez",
            sucursal.Id, DateOnly.FromDateTime(DateTime.Now), "USER_PRUEBA");
        await _context.Clientes.AddAsync(cliente);
        await _context.SaveChangesAsync();

        cliente.Aprobar("USER_PRUEBA");
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        var recargado = await _context.Clientes.FirstAsync(s => s.Id == cliente.Id);

        Assert.Equal("CLI-01-000001", recargado.NumeroCliente);
        Assert.Equal(EstadoCliente.Activo, recargado.Estado);
        Assert.Equal(2, recargado.HistorialEstados.Count);
    }

    [Fact]
    public async Task NumeroClienteDuplicado_ViolaIndiceUnico()
    {
        var sucursal = Sucursal.Crear("Matriz", "01");
        await _context.Sucursales.AddAsync(sucursal);
        await _context.SaveChangesAsync();

        var clienteUno = Cliente.Crear(
            "CLI-01-000001", CedulaUno, TipoDocumento.Cedula, "Juan", "Perez",
            sucursal.Id, DateOnly.FromDateTime(DateTime.Now), "USER_PRUEBA");
        var clienteDos = Cliente.Crear(
            "CLI-01-000001", CedulaDos, TipoDocumento.Cedula, "María", "López",
            sucursal.Id, DateOnly.FromDateTime(DateTime.Now), "USER_PRUEBA");

        await _context.Clientes.AddAsync(clienteUno);
        await _context.Clientes.AddAsync(clienteDos);

        await Assert.ThrowsAsync<DbUpdateException>(() => _context.SaveChangesAsync());
    }

    [Fact]
    public async Task Sqlite_RegistroYEdicionPersistenSinDuplicarHijos()
    {
        using var cn = new SqliteConnection("DataSource=:memory:"); await cn.OpenAsync();
        using var db = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(cn).Options);
        await db.Database.EnsureCreatedAsync();
        var sucursal = Sucursal.Crear("Matriz", "01"); db.Sucursales.Add(sucursal);
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "Pérez", sucursal.Id,
            new DateOnly(2026, 10, 5), "operador", new Direccion("Calle Uno", "12", "Loja", "Loja"));
        db.Clientes.Add(cliente); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var repo = new ClienteRepositorio(db); var recargado = (await repo.ObtenerPorIdAsync(cliente.Id))!;
        var dirId = recargado.Direcciones.Single().Id; var docId = recargado.Identificadores.Single().Id;
        recargado.ActualizarDireccion(dirId, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle Dos", null, null, null, null);
        recargado.ActualizarIdentificador(docId, TipoDocumento.Cedula, "1701234567", null, null, null);
        repo.Actualizar(recargado); await db.SaveChangesAsync(); db.ChangeTracker.Clear();
        var final = (await repo.ObtenerPorIdAsync(cliente.Id))!;
        Assert.Equal(dirId, final.Direcciones.Single().Id); Assert.Equal(docId, final.Identificadores.Single().Id);
        Assert.Equal("1701234567", final.NumeroDocumento); Assert.Equal("Cuenca", final.Direccion?.Ciudad);
    }
}
