using SICAFIN.Desktop.Controls.Notificaciones;

namespace SICAFIN.Tests.Desktop.Controles;

public sealed class GeometriaBandejaTests
{
    [Theory]
    [InlineData(320, 600, 80)]
    [InlineData(1280, 750, 1278)]
    [InlineData(1536, 816, 1000)]
    public void Bandeja_CabeEnVentana_YRespetaMargenes(double ancho, double alto, double bordeCampana)
    {
        var tamano = GeometriaBandeja.Dimensionar(ancho, alto);
        var derecha = bordeCampana + GeometriaBandeja.AlinearBordeDerecho(ancho, tamano.Ancho, bordeCampana);
        Assert.InRange(tamano.Ancho, 120, 460);
        Assert.True(tamano.AltoMaximo <= alto);
        Assert.True(derecha <= ancho - 12);
        Assert.True(derecha - tamano.Ancho >= 12);
    }
}
