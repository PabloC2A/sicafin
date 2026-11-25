namespace SICAFIN.Pruebas.Humo;

[Trait("Categoria", "Humo")]
[Trait("Historia", "U-00")]
public sealed class InfraestructuraReportesHumoPruebas
{
    [Fact]
    [Trait("Criterio", "U-00/CA-5")]
    public void InfraestructuraReportes_Carga() => Ensamblados.CargarYVerificar("SICAFIN.Infraestructura.Reportes");
}
