using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.Comun;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "U-01")]
public sealed class ResultadoPruebas
{
    [Fact]
    [Trait("Criterio", "U-01/CA-1")]
    public void ResultadoTipado_ConExito_ExponeElValor()
    {
        var resultado = Resultado<int>.Exito(42);

        Assert.True(resultado.EsExito);
        Assert.False(resultado.EsFallo);
        Assert.Equal(42, resultado.Valor);
        Assert.Throws<InvalidOperationException>(() => resultado.Error);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-1")]
    public void ResultadoTipado_ConErrorFuncional_ExponeElErrorYRechazaLeerValor()
    {
        var error = Error.Funcional("E-TES-TURNO-ABIERTO", "La caja ya tiene un turno abierto.");
        Resultado<string> resultado = error;

        Assert.False(resultado.EsExito);
        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-TES-TURNO-ABIERTO", resultado.Error.Codigo);
        Assert.Throws<InvalidOperationException>(() => resultado.Valor);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-1")]
    public void ResultadoSimple_ConErrorTecnico_ConservaTipoYMensaje()
    {
        var error = Error.Tecnico("E-DAT-OCUPADO", "La base de datos está ocupada.");
        Resultado resultado = error;

        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Tecnico, resultado.Error.Tipo);
        Assert.Equal("E-DAT-OCUPADO", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-1")]
    public void Error_SoloTieneFabricasFuncionalYTecnicoSinConstructoresPublicos()
    {
        Assert.Empty(typeof(Error).GetConstructors());
        Assert.Throws<ArgumentException>(() => Error.Funcional(" ", "Mensaje"));
        Assert.Throws<ArgumentException>(() => Error.Tecnico("E-COD", ""));
    }

    [Fact]
    [Trait("Criterio", "U-01/CA-1")]
    public void Mapear_TransformaExitoYPropagaError()
    {
        var exito = Resultado<int>.Exito(10).Mapear(x => x * 2);
        var fallo = Resultado<int>.Fallo(Error.Funcional("E-DOM-001", "Error de prueba")).Mapear(x => x * 2);

        Assert.Equal(20, exito.Valor);
        Assert.True(fallo.EsFallo);
        Assert.Equal("E-DOM-001", fallo.Error.Codigo);
    }
}
