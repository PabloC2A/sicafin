using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Application.Clientes.Validadores;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Tests.Application;

public sealed class SocioEdicionTests
{
    private static Cliente Crear(Direccion? domicilio = null) => Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula,
        "Juan", "PÃ©rez", Guid.NewGuid(), new DateOnly(2026, 10, 5), "operador", domicilio);

    [Fact]
    public void RegistroConDomicilio_ApareceEnDtoYConservaNumero()
    {
        var cliente = Crear(new Direccion("Calle Uno", "12", "Loja", "Loja"));
        var domicilio = Assert.Single(ClienteMapper.ADto(cliente).Direcciones);
        Assert.Equal("Calle Uno", domicilio.Calle);
        Assert.Equal("12", domicilio.Linea1);
    }

    [Fact]
    public void EditarDomicilio_ConservaIdYSincronizaResumen()
    {
        var cliente = Crear(new Direccion("Calle Uno", "12", "Loja", "Loja"));
        var id = cliente.Direcciones.Single().Id;
        cliente.ActualizarDireccion(id, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle Dos", null, "Ecuador", null, null);
        Assert.Equal(id, Assert.Single(cliente.Direcciones).Id);
        Assert.Equal("Cuenca", cliente.Direccion?.Ciudad);
        Assert.Equal("12", cliente.Direccion?.Numero);
        cliente.Actualizar("Juan", "PÃ©rez", new Direccion("Calle Tres", "20", "Quito", "Pichincha"));
        Assert.Equal(id, Assert.Single(cliente.Direcciones).Id);
        Assert.Equal("20", cliente.Direcciones.Single().Linea1);
    }

    [Fact]
    public void CambiarTipo_DesactivaOtraDelTipoYSincronizaDomicilio()
    {
        var cliente = Crear(new Direccion("Calle Uno", null, "Loja", "Loja"));
        var anterior = cliente.Direcciones.Single();
        var negocio = cliente.AgregarDireccion(TipoDireccion.Negocio, "Loja", "Loja", "Local");
        cliente.ActualizarDireccion(negocio.Id, TipoDireccion.Domicilio, "Loja", "Loja", "Nuevo domicilio", null, null, null, null);
        Assert.False(anterior.EsActiva);
        Assert.Single(cliente.Direcciones, d => d.EsActiva && d.Tipo == TipoDireccion.Domicilio);
        Assert.Equal("Nuevo domicilio", cliente.Direccion?.Calle);
    }

    [Fact]
    public void DireccionInvalida_NoDesactivaDomicilioAnterior()
    {
        var cliente = Crear(new Direccion("Calle Uno", null, "Loja", "Loja"));
        Assert.Contains("La ciudad/cantón es obligatoria", Assert.Throws<DomainException>(() => cliente.AgregarDireccion(TipoDireccion.Domicilio, "", "Loja")).Message);
        Assert.True(cliente.Direcciones.Single().EsActiva);
    }

    [Fact]
    public void EditarDocumentoPrincipal_ActualizaResumenYConservaId()
    {
        var cliente = Crear(); var id = cliente.Identificadores.Single().Id;
        cliente.ActualizarIdentificador(id, TipoDocumento.Cedula, "1701234567", null, null, null);
        Assert.Equal("1701234567", cliente.NumeroDocumento);
        Assert.Equal(id, cliente.Identificadores.Single().Id);
        Assert.Contains("La cédula ecuatoriana no es válida", Assert.Throws<DomainException>(() => cliente.ActualizarIdentificador(id, TipoDocumento.Cedula, "123", null, null, null)).Message);
        Assert.Equal("1701234567", cliente.NumeroDocumento);
    }

    [Fact]
    public void Edicion_AjenaODuplicada_NoModificaIdentificadores()
    {
        var cliente = Crear(); var principal = cliente.Identificadores.Single();
        cliente.AgregarIdentificador(TipoDocumento.Pasaporte, "PAS12345");
        Assert.Contains("Ya existe otro identificador con ese tipo y número", Assert.Throws<DomainException>(() => cliente.ActualizarIdentificador(principal.Id, TipoDocumento.Pasaporte, "PAS12345", null, null, null)).Message);
        Assert.Contains("La dirección no pertenece a este cliente", Assert.Throws<DomainException>(() => cliente.ActualizarDireccion(Guid.NewGuid(), TipoDireccion.Domicilio, "Loja", "Loja", null, null, null, null, null)).Message);
        Assert.Equal("1101010104", cliente.NumeroDocumento);
    }

    [Fact]
    public async Task DocumentoDeOtroSocio_NoGuardaCambios()
    {
        var cliente = Crear(); var repo = Substitute.For<IClienteRepositorio>(); var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        repo.ObtenerPorDocumentoAsync("1701234567", Arg.Any<CancellationToken>()).Returns(Crear());
        var handler = new ActualizarIdentificadorHandler(repo, uow);
        var r = await handler.Handle(new ActualizarIdentificador(cliente.Id, cliente.Identificadores.Single().Id,
            "Cedula", "1701234567", "operador"), default);
        Assert.False(r.EsExitoso);
        Assert.Equal("1101010104", cliente.NumeroDocumento);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validadores_RechazanDocumentoInvalidoYDireccionSinCiudad()
    {
        Assert.False(new ActualizarIdentificadorValidator().Validate(new ActualizarIdentificador(Guid.NewGuid(), Guid.NewGuid(), "Cedula", "123", "operador")).IsValid);
        Assert.False(new ActualizarDireccionValidator().Validate(new ActualizarDireccion(Guid.NewGuid(), Guid.NewGuid(), "Domicilio", "", "Loja", "operador")).IsValid);
    }

    [Fact]
    public async Task EdicionGeneral_ConservaNumeroDeCalleNoExpuestoEnFormulario()
    {
        var cliente = Crear(new Direccion("Calle Uno", "12", "Loja", "Loja"));
        var repo = Substitute.For<IClienteRepositorio>(); var uow = Substitute.For<IUnitOfWork>();
        repo.ObtenerPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
        var handler = new ActualizarClienteHandler(repo, uow);
        var r = await handler.Handle(new ActualizarCliente(cliente.Id, "operador", "Juan", "Pérez", Calle: "Calle Dos", Ciudad: "Loja", Provincia: "Loja"), default);
        Assert.True(r.EsExitoso);
        Assert.Equal("12", cliente.Direccion?.Numero);
        Assert.Equal("12", cliente.Direcciones.Single().Linea1);
    }

    [Fact]
    public void ClienteCerrado_NoPermiteEditarRelacionados()
    {
        var cliente = Crear(new Direccion("Calle Uno", null, "Loja", "Loja"));
        cliente.Aprobar("operador"); cliente.Cerrar("operador", "Prueba");
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cliente.ActualizarDireccion(cliente.Direcciones.Single().Id, TipoDireccion.Domicilio, "Cuenca", "Azuay", "Calle Dos", null, null, null, null)).Message);
        Assert.Contains("No se puede editar un cliente en estado Cerrado", Assert.Throws<DomainException>(() => cliente.ActualizarIdentificador(cliente.Identificadores.Single().Id, TipoDocumento.Cedula, "1701234567", null, null, null)).Message);
    }

    [Fact]
    public async Task Sqlite_RegistroYEdicionPersistenSinDuplicarHijos()
    {
        using var cn = new SqliteConnection("DataSource=:memory:"); await cn.OpenAsync();
        using var db = new SicafinDbContext(new DbContextOptionsBuilder<SicafinDbContext>().UseSqlite(cn).Options);
        await db.Database.EnsureCreatedAsync();
        var sucursal = Sucursal.Crear("Matriz", "01"); db.Sucursales.Add(sucursal);
        var cliente = Cliente.Crear("CLI-01-000001", "1101010104", TipoDocumento.Cedula, "Juan", "PÃ©rez", sucursal.Id,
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
