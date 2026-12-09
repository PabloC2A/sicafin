using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-89")]
public sealed class ListaControlPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-89/CA-1")]
    public void Crear_ConDatosValidos_RecortaLaFuente()
    {
        var resultado = ListaControl.Crear(Guid.CreateVersion7(), "  OFAC  ", new DateOnly(2026, 12, 1));

        Assert.True(resultado.EsExito);
        Assert.Equal("OFAC", resultado.Valor.Fuente);
        Assert.Equal(new DateOnly(2026, 12, 1), resultado.Valor.FechaVersion);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("   ", 0)]
    [InlineData("x", 200)]
    public void Crear_ConFuenteInvalida_Rechaza(string? fuente, int relleno)
    {
        var resultado = ListaControl.Crear(Guid.CreateVersion7(), fuente + new string('a', relleno), new DateOnly(2026, 12, 1));

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-PLA-LISTA-FUENTE", resultado.Error.Codigo);
    }

    [Fact]
    public void Crear_SinFechaDeVersion_Rechaza()
    {
        var resultado = ListaControl.Crear(Guid.CreateVersion7(), "ONU", default);

        Assert.Equal("E-PLA-LISTA-VERSION", resultado.Error.Codigo);
    }
}
