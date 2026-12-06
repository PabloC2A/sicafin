using SICAFIN.Dominio.CalificacionYProvisiones;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.CalificacionYProvisiones;

[Trait("Historia", "SCRUM-96")]
public sealed class PoliticaProvisionPruebas
{
    private static MatrizCalificacion CrearBandaVigente(DateOnly? vigenteHasta = null) =>
        MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoActivoCalificacion.Cartera,
            Guid.CreateVersion7(),
            "A2",
            MetodoCalificacion.DiasMora,
            1,
            15,
            2_000_000,
            2_990_000,
            new DateOnly(2026, 1, 1),
            vigenteHasta,
            DateTimeOffset.UtcNow).Valor;

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-1")]
    public void Crear_PorcentajeDentroDeBandaVigente_RetornaPoliticaValida()
    {
        var banda = CrearBandaVigente();
        var politicaRes = PoliticaProvision.Crear(
            Guid.CreateVersion7(),
            banda,
            2_500_000,
            Guid.CreateVersion7(),
            new DateOnly(2026, 6, 1),
            null,
            DateTimeOffset.UtcNow);

        Assert.True(politicaRes.EsExito);
        Assert.Equal(2_500_000, politicaRes.Valor.PctProvision);
        Assert.True(politicaRes.Valor.EstaVigenteEn(new DateOnly(2026, 6, 1)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-2")]
    public void Crear_PorcentajeFueraDeBandaOBandaNoVigente_RechazaConCre005()
    {
        var banda = CrearBandaVigente(new DateOnly(2026, 6, 30));

        var fueraPorArriba = PoliticaProvision.Crear(
            Guid.CreateVersion7(),
            banda,
            3_500_000,
            Guid.CreateVersion7(),
            new DateOnly(2026, 6, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(fueraPorArriba.EsFallo);
        Assert.Equal(CodigosError.Cre005, fueraPorArriba.Error.Codigo);

        var fueraPorAbajo = PoliticaProvision.Crear(
            Guid.CreateVersion7(),
            banda,
            1_500_000,
            Guid.CreateVersion7(),
            new DateOnly(2026, 6, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(fueraPorAbajo.EsFallo);
        Assert.Equal(CodigosError.Cre005, fueraPorAbajo.Error.Codigo);

        var bandaNoVigente = PoliticaProvision.Crear(
            Guid.CreateVersion7(),
            banda,
            2_500_000,
            Guid.CreateVersion7(),
            new DateOnly(2026, 7, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(bandaNoVigente.EsFallo);
        Assert.Equal(CodigosError.Cre005, bandaNoVigente.Error.Codigo);
    }
}
