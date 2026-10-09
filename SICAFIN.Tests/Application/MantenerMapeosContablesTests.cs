using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Comandos;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Domain.Contabilidad;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Corrección y baja de mapeos contables (Fineract permite actualizar la cuenta de un rol y actualizar o borrar la de una
/// actividad financiera). Una cuenta mal asignada tiene que poder corregirse sin tocar la base de datos a mano.
/// </summary>
public sealed class MantenerMapeosContablesTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    // ---- Rol de producto -----------------------------------------------------

    [Fact]
    public async Task ActualizarRol_CuentaDelTipoCorrecto_CambiaYGuarda()
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05");
        var mapeos = RolPorId(mapeo);
        var uow = Uow();
        var handler = new ActualizarMapeoRolProductoHandler(mapeos, ContabilidadPruebas.Plan(), uow);

        var r = await handler.Handle(new ActualizarMapeoRolProducto(mapeo.Id, "2.1.01.35.10", "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal(mapeo.Id, r.Valor);
        Assert.Equal("2.1.01.35.10", mapeo.CuentaCodigo);
        mapeos.Received(1).Actualizar(mapeo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarRol_CuentaDeTipoIncorrecto_NoCambiaNadaNiGuarda()
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05");
        var mapeos = RolPorId(mapeo);
        var uow = Uow();
        var handler = new ActualizarMapeoRolProductoHandler(mapeos, ContabilidadPruebas.Plan(), uow);

        // El control de ahorros es un pasivo; 1.x es activo.
        var r = await handler.Handle(new ActualizarMapeoRolProducto(mapeo.Id, "1.1.01.05.05", "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
        Assert.Equal("2.1.01.35.05", mapeo.CuentaCodigo);
        mapeos.DidNotReceive().Actualizar(Arg.Any<MapeoRolProducto>());
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarRol_CuentaInexistente_EsInvalida()
    {
        var mapeo = MapeoRolProducto.Crear(Guid.CreateVersion7(), RolContableAhorro.Control, "2.1.01.35.05");
        var plan = Substitute.For<ICuentaContableRepositorio>();
        plan.ObtenerPorCodigoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((CuentaContable?)null);
        var handler = new ActualizarMapeoRolProductoHandler(RolPorId(mapeo), plan, Uow());

        var r = await handler.Handle(new ActualizarMapeoRolProducto(mapeo.Id, "2.9.99.99.99", "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        Assert.Equal("2.1.01.35.05", mapeo.CuentaCodigo);
    }

    [Fact]
    public async Task ActualizarRol_MapeoInexistente_EsNoEncontrado()
    {
        var mapeos = Substitute.For<IMapeoRolProductoRepositorio>();
        mapeos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((MapeoRolProducto?)null);
        var handler = new ActualizarMapeoRolProductoHandler(mapeos, ContabilidadPruebas.Plan(), Uow());

        var r = await handler.Handle(new ActualizarMapeoRolProducto(Guid.CreateVersion7(), "2.1.01.35.05", "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    // ---- Actividad financiera ------------------------------------------------

    [Fact]
    public async Task ActualizarActividad_CuentaDelTipoCorrecto_CambiaYGuarda()
    {
        var mapeo = MapeoActividadFinanciera.Crear(ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05");
        var mapeos = ActividadPorId(mapeo);
        var uow = Uow();
        var handler = new ActualizarMapeoActividadFinancieraHandler(mapeos, ContabilidadPruebas.Plan(), uow);

        var r = await handler.Handle(new ActualizarMapeoActividadFinanciera(mapeo.Id, "1.1.01.05.10", "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        Assert.Equal("1.1.01.05.10", mapeo.CuentaCodigo);
        mapeos.Received(1).Actualizar(mapeo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ActualizarActividad_CuentaDeTipoIncorrecto_NoCambiaNada()
    {
        var mapeo = MapeoActividadFinanciera.Crear(ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05");
        var uow = Uow();
        var handler = new ActualizarMapeoActividadFinancieraHandler(ActividadPorId(mapeo), ContabilidadPruebas.Plan(), uow);

        var r = await handler.Handle(new ActualizarMapeoActividadFinanciera(mapeo.Id, "2.1.01.35.05", "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("1.1.01.05.05", mapeo.CuentaCodigo);
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EliminarActividad_QuitaElMapeoYGuarda()
    {
        var mapeo = MapeoActividadFinanciera.Crear(ActividadFinanciera.EfectivoVentanilla, "1.1.01.05.05");
        var mapeos = ActividadPorId(mapeo);
        var uow = Uow();
        var handler = new EliminarMapeoActividadFinancieraHandler(mapeos, uow);

        var r = await handler.Handle(new EliminarMapeoActividadFinanciera(mapeo.Id, "T"), CancellationToken.None);

        Assert.True(r.EsExitoso, string.Join("; ", r.Errores.Select(e => e.Mensaje)));
        mapeos.Received(1).Eliminar(mapeo);
        await uow.Received(1).GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EliminarActividad_MapeoInexistente_EsNoEncontradoYNoGuarda()
    {
        var mapeos = Substitute.For<IMapeoActividadFinancieraRepositorio>();
        mapeos.ObtenerPorIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((MapeoActividadFinanciera?)null);
        var uow = Uow();
        var handler = new EliminarMapeoActividadFinancieraHandler(mapeos, uow);

        var r = await handler.Handle(new EliminarMapeoActividadFinanciera(Guid.CreateVersion7(), "T"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
        mapeos.DidNotReceive().Eliminar(Arg.Any<MapeoActividadFinanciera>());
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    // ---- Helpers -------------------------------------------------------------

    private static IMapeoRolProductoRepositorio RolPorId(MapeoRolProducto mapeo)
    {
        var mapeos = Substitute.For<IMapeoRolProductoRepositorio>();
        mapeos.ObtenerPorIdAsync(mapeo.Id, Arg.Any<CancellationToken>()).Returns(mapeo);
        return mapeos;
    }

    private static IMapeoActividadFinancieraRepositorio ActividadPorId(MapeoActividadFinanciera mapeo)
    {
        var mapeos = Substitute.For<IMapeoActividadFinancieraRepositorio>();
        mapeos.ObtenerPorIdAsync(mapeo.Id, Arg.Any<CancellationToken>()).Returns(mapeo);
        return mapeos;
    }
}
