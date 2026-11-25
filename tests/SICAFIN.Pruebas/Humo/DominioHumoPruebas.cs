namespace SICAFIN.Pruebas.Humo;

[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class DominioHumoPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void Dominio_CargaSinReferenciasPropias()
    {
        var ensamblado = Ensamblados.CargarYVerificar("SICAFIN.Dominio");

        Assert.DoesNotContain(ensamblado.GetReferencedAssemblies(),
            a => a.Name!.StartsWith("SICAFIN.", StringComparison.Ordinal));
    }
}
