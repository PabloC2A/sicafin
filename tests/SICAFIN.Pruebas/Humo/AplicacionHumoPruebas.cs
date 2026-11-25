namespace SICAFIN.Pruebas.Humo;

[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class AplicacionHumoPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void Aplicacion_Carga() => Ensamblados.CargarYVerificar("SICAFIN.Aplicacion");
}
