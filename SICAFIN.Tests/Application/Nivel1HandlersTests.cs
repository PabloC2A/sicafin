using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Handlers;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Handlers;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Nivel 1: propiedades, parámetros y jerarquía de oficina.
/// </summary>
public sealed class Nivel1HandlersTests
{
    private static IUnitOfWork Uow()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.GuardarCambiosAsync(Arg.Any<CancellationToken>()).Returns(1);
        return uow;
    }

    [Fact]
    public async Task DefinirPropiedad_ServicioInexistente_NotFound()
    {
        var handler = new DefinirPropiedadServicioHandler(
            Substitute.For<IServicioExternoRepositorio>(), Uow());

        var r = await handler.Handle(
            new DefinirPropiedadServicio(Guid.CreateVersion7(), "host", "x", false, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("NOT_FOUND", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task DefinirPropiedad_Ok_Guarda()
    {
        var servicio = ServicioExterno.Crear("SMTP-CAJA", TipoServicioExterno.Correo, "smtp://x:587");
        var servicios = Substitute.For<IServicioExternoRepositorio>();
        servicios.ObtenerPorIdAsync(servicio.Id, Arg.Any<CancellationToken>()).Returns(servicio);
        var handler = new DefinirPropiedadServicioHandler(servicios, Uow());

        var r = await handler.Handle(
            new DefinirPropiedadServicio(servicio.Id, "password", "clave123", true, "admin"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal("clave123", servicio.ValorPropiedad("PASSWORD"));
    }

    [Fact]
    public async Task QuitarParametro_Inexistente_ReglaNegocio()
    {
        var proceso = ProcesoProgramado.Crear("MORA-DIARIA", "0 22 * * *");
        var procesos = Substitute.For<IProcesoProgramadoRepositorio>();
        procesos.ObtenerPorIdAsync(proceso.Id, Arg.Any<CancellationToken>()).Returns(proceso);
        var handler = new QuitarParametroProcesoHandler(procesos, Uow());

        var r = await handler.Handle(
            new QuitarParametroProceso(proceso.Id, "moneda", "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Subordinar_MadreInactiva_ReglaNegocio()
    {
        var madre = Sucursal.Crear("Matriz", "01");
        madre.Desactivar();
        var hija = Sucursal.Crear("Guamaní", "02");
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(hija.Id, Arg.Any<CancellationToken>()).Returns(hija);
        sucursales.ObtenerPorIdAsync(madre.Id, Arg.Any<CancellationToken>()).Returns(madre);
        var handler = new SubordinarSucursalHandler(sucursales, Uow());

        var r = await handler.Handle(
            new SubordinarSucursal(hija.Id, madre.Id, "admin"),
            CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("BUSINESS_RULE", r.Errores[0].Codigo);
    }

    [Fact]
    public async Task Subordinar_Ok()
    {
        var madre = Sucursal.Crear("Matriz", "01");
        var hija = Sucursal.Crear("Guamaní", "02");
        var sucursales = Substitute.For<ISucursalRepositorio>();
        sucursales.ObtenerPorIdAsync(hija.Id, Arg.Any<CancellationToken>()).Returns(hija);
        sucursales.ObtenerPorIdAsync(madre.Id, Arg.Any<CancellationToken>()).Returns(madre);
        var handler = new SubordinarSucursalHandler(sucursales, Uow());

        var r = await handler.Handle(
            new SubordinarSucursal(hija.Id, madre.Id, "admin"),
            CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Equal(madre.Id, hija.PadreId);
    }
}
