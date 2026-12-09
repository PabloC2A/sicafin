using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Historia", "SCRUM-116")]
public sealed class ArticuloNormaPruebas
{
    private static readonly Guid NormaId = Guid.CreateVersion7();
    private static readonly Guid NormaDerogatoriaId = Guid.CreateVersion7();
    private static readonly DateOnly Fecha = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-2")]
    public void Derogar_SinParametrosVigentes_ActualizaEstadoFechaYNormaDerogatoria()
    {
        var artRes = ArticuloNorma.Crear(
            NormaId,
            "Art. 15",
            "Regla expresa para cajas de ahorro.",
            EstadoVigenciaArticulo.Vigente,
            AmbitoArticulo.ExpresoCajas);
        Assert.True(artRes.EsExito);

        var derRes = artRes.Valor.Derogar(Fecha, NormaDerogatoriaId, tieneParametrosVigentes: false);
        Assert.True(derRes.EsExito);
        Assert.Equal(EstadoVigenciaArticulo.Derogado, artRes.Valor.EstadoVigencia);
        Assert.Equal(Fecha, artRes.Valor.FechaDerogacion);
        Assert.Equal(NormaDerogatoriaId, artRes.Valor.NormaDerogatoriaId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-2")]
    public void Derogar_ConParametrosVigentes_RechazaConEReg004()
    {
        var artRes = ArticuloNorma.Crear(
            NormaId,
            "Art. 16",
            "Artículo que fundamenta un parámetro vigente.",
            EstadoVigenciaArticulo.Vigente,
            AmbitoArticulo.IntegracionSfps);
        Assert.True(artRes.EsExito);

        var derRes = artRes.Valor.Derogar(Fecha, NormaDerogatoriaId, tieneParametrosVigentes: true);
        Assert.True(derRes.EsFallo);
        Assert.Equal("E-REG-004", derRes.Error.Codigo);
        Assert.Equal(EstadoVigenciaArticulo.Vigente, artRes.Valor.EstadoVigencia);
    }
}
