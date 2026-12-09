using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProteccionDatos;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-110")]
public sealed class AccesoDatoPersonalPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-1")]
    public void Crear_ConDatosValidos_NormalizaYConstruyeRegistro()
    {
        var accesoId = Guid.CreateVersion7();
        var sesionId = Guid.CreateVersion7();
        var socioId = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 12, 6, 15, 0, 0, TimeSpan.FromHours(-5));

        var resultado = AccesoDatoPersonal.Crear(
            accesoId,
            sesionId,
            socioId,
            "  PORTABILIDAD_JSON  ",
            "  Exportación estructurada LOPDP Art. 17  ",
            fecha);

        Assert.True(resultado.EsExito);
        Assert.Equal("PORTABILIDAD_JSON", resultado.Valor.Dato);
        Assert.Equal("Exportación estructurada LOPDP Art. 17", resultado.Valor.Finalidad);
        Assert.Equal(TimeSpan.Zero, resultado.Valor.FechaUtc.Offset);
    }

    [Theory]
    [InlineData("", "Finalidad válida", "E-AUD-ACCESO-DATO")]
    [InlineData("DATO", "", "E-AUD-ACCESO-FINALIDAD")]
    public void Crear_ConCamposObligatoriosVacios_Rechaza(string dato, string finalidad, string codigoEsperado)
    {
        var resultado = AccesoDatoPersonal.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            dato,
            finalidad,
            DateTimeOffset.UtcNow);

        Assert.True(resultado.EsFallo);
        Assert.Equal(codigoEsperado, resultado.Error.Codigo);
    }
}
