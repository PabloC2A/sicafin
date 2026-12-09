using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Identidad;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-33")]
public sealed class TipoRelacionPruebas
{
    [Fact]
    public void Crear_ConDatosValidos_ConservaCodigoYGradoMaximo()
    {
        var id = Guid.CreateVersion7();
        var resultado = TipoRelacion.Crear(id, "CONYUGE", 1);

        Assert.True(resultado.EsExito);
        Assert.Equal(id, resultado.Valor.TipoRelacionId);
        Assert.Equal("CONYUGE", resultado.Valor.Codigo);
        Assert.Equal(1, resultado.Valor.GradoMaximo);
    }

    [Theory]
    [InlineData("", 1, "E-PER-TIPO-RELACION-CODIGO")]
    [InlineData("1234567890123456789012345678901", 1, "E-PER-TIPO-RELACION-CODIGO")]
    [InlineData("CONYUGE", -1, "E-PER-TIPO-RELACION-GRADO")]
    public void Crear_ConCodigoOGradoInvalido_Rechaza(string codigo, int grado, string error)
    {
        var resultado = TipoRelacion.Crear(Guid.CreateVersion7(), codigo, grado);

        Assert.True(resultado.EsFallo);
        Assert.Equal(error, resultado.Error.Codigo);
    }

    [Fact]
    public void Crear_ConIdentificadorVacio_Rechaza()
    {
        var resultado = TipoRelacion.Crear(Guid.Empty, "CONYUGE", 1);

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-PER-TIPO-RELACION-ID", resultado.Error.Codigo);
    }

    [Fact]
    public void Actualizar_ConDatosValidosEInvalidos_ActualizaORechaza()
    {
        var tipo = TipoRelacion.Crear(Guid.CreateVersion7(), "TUTOR", 1).Valor;

        var ok = tipo.Actualizar("TUTOR_LEGAL", 2);
        Assert.True(ok.EsExito);
        Assert.Equal("TUTOR_LEGAL", tipo.Codigo);
        Assert.Equal(2, tipo.GradoMaximo);

        var fallo = tipo.Actualizar("TUTOR_LEGAL", -1);
        Assert.True(fallo.EsFallo);
        Assert.Equal("E-PER-TIPO-RELACION-GRADO", fallo.Error.Codigo);
        Assert.Equal(2, tipo.GradoMaximo);
    }
}
