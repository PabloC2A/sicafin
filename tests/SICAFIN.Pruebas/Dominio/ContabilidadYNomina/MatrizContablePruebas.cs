using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Pruebas.Dominio.ContabilidadYNomina;

[Trait("Historia", "SCRUM-37")]
public sealed class MatrizContablePruebas
{
    [Theory]
    [InlineData("AHO", "CAPITAL", "AHORRO", false, true)]
    [InlineData("CON", "MORA", null, false, false)]
    [InlineData("CRE", "CAPITAL", "AHORRO", false, false)]
    [InlineData("CRE", "INTERES", "CREDITO", true, false)]
    [Trait("Criterio", "SCRUM-37/CA-1")]
    public void Validar_RespetaElContextoRegistrado(string modulo, string componente, string? producto,
        bool segmentoDistinto, bool exito)
    {
        Guid? productoId = producto is null ? null : Guid.CreateVersion7();
        Guid? segmento = segmentoDistinto ? Guid.CreateVersion7() : null;
        var regla = new MatrizContable(Guid.CreateVersion7(), componente, productoId, segmento, null,
            Guid.CreateVersion7(), Guid.CreateVersion7(), new(2026, 11, 27));

        var resultado = regla.Validar(modulo, producto, segmentoDistinto ? Guid.CreateVersion7() : null);

        Assert.Equal(exito, resultado.EsExito);
        if (!exito)
        {
            Assert.Equal(TipoError.Funcional, resultado.Error.Tipo);
            Assert.Equal("E-CON-021", resultado.Error.Codigo);
        }
    }
}
