using SICAFIN.Dominio.CalificacionYProvisiones;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.CalificacionYProvisiones;

[Trait("Historia", "SCRUM-96")]
public sealed class MatrizCalificacionPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-3")]
    public void Crear_BandaCarteraValida_RespetaRangoYPermiteCerrarVigencia()
    {
        var bandaRes = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoActivoCalificacion.Cartera,
            Guid.CreateVersion7(),
            "A1",
            MetodoCalificacion.DiasMora,
            0,
            0,
            1_000_000,
            1_990_000,
            new DateOnly(2026, 1, 1),
            null,
            DateTimeOffset.UtcNow);

        Assert.True(bandaRes.EsExito);
        var banda = bandaRes.Valor;
        Assert.True(banda.ContienePorcentaje(1_500_000));
        Assert.False(banda.ContienePorcentaje(2_000_000));
        Assert.True(banda.EstaVigenteEn(new DateOnly(2026, 6, 1)));

        var cierre = banda.CerrarVigencia(new DateOnly(2026, 12, 31));
        Assert.True(cierre.EsExito);
        Assert.False(banda.EstaVigenteEn(new DateOnly(2027, 1, 1)));

        var segundoCierre = banda.CerrarVigencia(new DateOnly(2026, 12, 31));
        Assert.True(segundoCierre.EsFallo);
        Assert.Equal(CodigosError.Dat004, segundoCierre.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-96/CA-3")]
    public void Crear_InvariantesInvalidas_RechazaConErrorFuncional()
    {
        var sinSegmento = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoActivoCalificacion.Cartera,
            null,
            "A1",
            MetodoCalificacion.DiasMora,
            0,
            0,
            1_000_000,
            1_990_000,
            new DateOnly(2026, 1, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(sinSegmento.EsFallo);
        Assert.Equal("E-CRE-MATRIZ-SEGMENTO", sinSegmento.Error.Codigo);

        var categoriaInvalida = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoActivoCalificacion.CuentaPorCobrar,
            null,
            "A1",
            MetodoCalificacion.DiasMora,
            0,
            30,
            1_000_000,
            5_000_000,
            new DateOnly(2026, 1, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(categoriaInvalida.EsFallo);
        Assert.Equal("E-CRE-MATRIZ-CATEGORIA", categoriaInvalida.Error.Codigo);

        var metodoInvalido = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoActivoCalificacion.Cartera,
            Guid.CreateVersion7(),
            "A1",
            MetodoCalificacion.Cualitativo,
            null,
            null,
            1_000_000,
            1_990_000,
            new DateOnly(2026, 1, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(metodoInvalido.EsFallo);
        Assert.Equal("E-CRE-MATRIZ-METODO", metodoInvalido.Error.Codigo);

        var rangoInvertido = MatrizCalificacion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoActivoCalificacion.Cartera,
            Guid.CreateVersion7(),
            "B1",
            MetodoCalificacion.DiasMora,
            31,
            45,
            10_000_000,
            6_000_000,
            new DateOnly(2026, 1, 1),
            null,
            DateTimeOffset.UtcNow);
        Assert.True(rangoInvertido.EsFallo);
        Assert.Equal("E-CRE-MATRIZ-PORCENTAJE", rangoInvertido.Error.Codigo);
    }
}
