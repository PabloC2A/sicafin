using NSubstitute;
using SICAFIN.Application.Common;
using SICAFIN.Application.Contabilidad.Consultas;
using SICAFIN.Application.Contabilidad.Handlers;
using SICAFIN.Application.Productos.Comandos;
using SICAFIN.Application.Productos.Handlers;
using SICAFIN.Application.Productos.Validadores;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Tests.Application;

/// <summary>
/// Tipo de contabilidad en el alta de producto (validador y manejador reales) y lectura de los mapeos de rol.
/// </summary>
public sealed class ContabilidadProductoAhorroTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Caja")]
    [InlineData("caja")]
    [InlineData("Ninguna")] // nombre válido: el dominio es quien lo rechaza, no el validador
    public void Validador_NombreDeTipoConocido_Pasa(string? contabilidad)
    {
        var r = new CrearProductoAhorroValidator().Validate(Comando(contabilidad));

        Assert.True(r.IsValid, string.Join("; ", r.Errors.Select(e => e.ErrorMessage)));
    }

    [Fact]
    public void Validador_NombreDeTipoDesconocido_Falla()
    {
        var r = new CrearProductoAhorroValidator().Validate(Comando("Devengo"));

        Assert.False(r.IsValid);
        Assert.Contains(r.Errors, e => e.PropertyName == nameof(CrearProductoAhorro.TipoContabilidad));
    }

    [Fact]
    public async Task Crear_ContabilidadNoAdmitida_RechazaSinGuardarNada()
    {
        var productos = Substitute.For<IProductoAhorroRepositorio>();
        productos.ObtenerPorNombreAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((ProductoAhorro?)null);
        var uow = Substitute.For<IUnitOfWork>();
        var handler = new CrearProductoAhorroHandler(productos, Substitute.For<IGrupoImpuestoRepositorio>(), uow);

        var r = await handler.Handle(Comando("Ninguna"), CancellationToken.None);

        Assert.False(r.EsExitoso);
        Assert.Equal("INVALID", r.Errores[0].Codigo);
        await productos.DidNotReceive().AgregarAsync(Arg.Any<ProductoAhorro>(), Arg.Any<CancellationToken>());
        await uow.DidNotReceive().GuardarCambiosAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListarMapeos_CanalPorDefectoSeExponeComoNulo()
    {
        var productoId = Guid.CreateVersion7();
        IReadOnlyList<MapeoRolProducto> lista =
        [
            MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.10"),
            MapeoRolProducto.Crear(productoId, RolContableAhorro.ReferenciaFondos, "1.1.01.05.05", Guid.CreateVersion7())
        ];
        var mapeos = Substitute.For<IMapeoRolProductoRepositorio>();
        mapeos.ListarPorProductoAsync(productoId, Arg.Any<CancellationToken>()).Returns(lista);

        var r = await new ListarMapeosRolProductoHandler(mapeos)
            .Handle(new ListarMapeosRolProducto(productoId), CancellationToken.None);

        Assert.True(r.EsExitoso);
        Assert.Contains(r.Valor, d => d.MedioPagoId is null && d.CuentaCodigo == "1.1.01.05.10");
        Assert.Contains(r.Valor, d => d.MedioPagoId is not null && d.CuentaCodigo == "1.1.01.05.05");
    }

    // Sin retención: estas pruebas miran solo el tipo de contabilidad, no el grupo de impuesto.
    private static CrearProductoAhorro Comando(string? contabilidad) =>
        new("Vista de prueba", "Vista", 2m, "T", TipoContabilidad: contabilidad, RetieneImpuesto: false, NombreCorto: "VIST");
}
