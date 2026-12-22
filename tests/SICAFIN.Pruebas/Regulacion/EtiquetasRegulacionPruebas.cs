using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Pruebas.Regulacion;

public sealed class EtiquetasRegulacionPruebas
{
    [Theory]
    [InlineData("BANDA_CALIFICACION", "Banda de calificación")]
    [InlineData("EN_GESTION", "En gestión")]
    [InlineData("CUENTA_POR_COBRAR", "Cuenta por cobrar")]
    [InlineData("CIERRE_DIARIO", "Cierre diario")]
    public void OpcionConservaElCodigoYExponeUnaEtiquetaLegible(string codigo, string etiqueta)
    {
        var opcion = new OpcionRegulacion(codigo);
        Assert.Equal(codigo, opcion.Codigo);
        Assert.Equal(etiqueta, opcion.Etiqueta);
    }
}
