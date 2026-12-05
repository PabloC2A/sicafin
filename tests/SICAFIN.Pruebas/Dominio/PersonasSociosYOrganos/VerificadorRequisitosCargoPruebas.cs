using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-107")]
public sealed class VerificadorRequisitosCargoPruebas
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [Trait("Criterio", "SCRUM-107/CA-2")]
    public void NoCumpleSinObservacionEsRechazado(string? observacion)
    {
        var resultado = VerificadorRequisitosCargo.ValidarObservacion(false, observacion);
        Assert.True(resultado.EsFallo);
        Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
        Assert.Equal("E-GOB-OBSERVACION", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-107/CA-2")]
    public void NoCumpleConObservacionEsAceptado()
    {
        var resultado = VerificadorRequisitosCargo.ValidarObservacion(false, "Falta respaldo");
        Assert.True(resultado.EsExito);
    }
}
