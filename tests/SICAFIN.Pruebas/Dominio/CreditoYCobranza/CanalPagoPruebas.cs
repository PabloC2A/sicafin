using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.Productos;


namespace SICAFIN.Pruebas.Dominio.CreditoYCobranza;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-65")]
public sealed class CanalPagoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public void CanalPago_CrearConIdentificadorYCodigoValidos_ConservaDatos()
    {
        var canalId = Guid.NewGuid();

        var resultado = CanalPago.Crear(canalId, "VENTANILLA");

        Assert.True(resultado.EsExito);
        Assert.Equal(canalId, resultado.Valor.CanalId);
        Assert.Equal("VENTANILLA", resultado.Valor.Codigo);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public void CanalPago_CrearConIdentificadorOCodigoInvalidos_Rechaza(int caso)
    {
        var resultado = caso == 0
            ? CanalPago.Crear(Guid.Empty, "VENTANILLA")
            : CanalPago.Crear(Guid.NewGuid(), " ");

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
    }

    [Theory]
    [InlineData(ComponentePago.Mora)]
    [InlineData(ComponentePago.Interes)]
    [InlineData(ComponentePago.Capital)]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public void OrdenImputacion_CrearConComponenteYPosicionNoNegativa_ConservaProductoYCanal(
        ComponentePago componente)
    {
        var productoId = Guid.NewGuid();
        var canalId = Guid.NewGuid();

        var resultado = OrdenImputacion.Crear(productoId, canalId, componente, 0);

        Assert.True(resultado.EsExito);
        Assert.Equal(productoId, resultado.Valor.ProductoId);
        Assert.Equal(canalId, resultado.Valor.CanalId);
        Assert.Equal(componente, resultado.Valor.Componente);
        Assert.Equal(0, resultado.Valor.Orden);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-65/CA-1")]
    public void OrdenImputacion_CrearConDatosInvalidos_Rechaza()
    {
        var sinProducto = OrdenImputacion.Crear(
            Guid.Empty, Guid.NewGuid(), ComponentePago.Mora, 0);
        var sinCanal = OrdenImputacion.Crear(
            Guid.NewGuid(), Guid.Empty, ComponentePago.Mora, 0);
        var ordenNegativo = OrdenImputacion.Crear(
            Guid.NewGuid(), Guid.NewGuid(), ComponentePago.Mora, -1);
        var componenteDesconocido = OrdenImputacion.Crear(
            Guid.NewGuid(), Guid.NewGuid(), (ComponentePago)999, 0);

        Assert.True(sinProducto.EsFallo);
        Assert.True(sinCanal.EsFallo);
        Assert.True(ordenNegativo.EsFallo);
        Assert.True(componenteDesconocido.EsFallo);
        Assert.All(
            new[] { sinProducto, sinCanal, ordenNegativo, componenteDesconocido },
            resultado => Assert.Equal(TipoError.Funcional, resultado.Error.Tipo));
    }
}
