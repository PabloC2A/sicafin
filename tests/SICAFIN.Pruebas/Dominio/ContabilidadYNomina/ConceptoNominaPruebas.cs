using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Contabilidad;
using SICAFIN.Dominio.Nomina;

namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-37")]
public sealed class ConceptoNominaPruebas
{
    [Theory]
    [InlineData("PORCENTAJE", 50_000L, true)]
    [InlineData("PORCENTAJE", null, false)]
    [InlineData("FIJO", 50_000L, false)]
    [InlineData("MANUAL", null, true)]
    [Trait("Criterio", "SCRUM-37/CA-1")]
    public void Validar_ExigePorcentajeSoloCuandoCorresponde(string calculo, long? porcentaje, bool exito)
    {
        var concepto = new ConceptoNomina("APORTE", "Aporte", "INGRESO", calculo, porcentaje,
            Guid.CreateVersion7(), Guid.CreateVersion7(), null, new(2026, 11, 27));

        var resultado = concepto.Validar();

        Assert.Equal(exito, resultado.EsExito);
        if (!exito)
        {
            Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
            Assert.Equal("E-CON-NOMINA", resultado.Error.Codigo);
        }
    }
}
