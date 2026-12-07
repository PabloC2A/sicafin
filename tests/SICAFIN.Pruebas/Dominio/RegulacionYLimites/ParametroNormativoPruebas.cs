using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-63")]
public sealed class ParametroNormativoPruebas
{
    private static readonly DateOnly FechaNorma = new(2025, 5, 20);
    private static readonly DateTimeOffset Ahora = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public void NuevaVersion_CierraVersionPreviaYConservaSuValorOriginal()
    {
        var original = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "MESES_INACTIVIDAD_CUENTA",
            12,
            "MESES",
            new DateOnly(2026, 1, 1),
            null,
            Ahora,
            EstadoVigenciaArticulo.Vigente,
            FechaNorma).Valor;

        var resultado = original.NuevaVersion(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            18,
            new DateOnly(2026, 12, 1),
            Ahora.AddDays(1),
            EstadoVigenciaArticulo.Vigente,
            FechaNorma);

        Assert.True(resultado.EsExito);
        Assert.Equal(12, original.Valor);
        Assert.Equal(new DateOnly(2026, 11, 30), original.VigenteHasta);
        Assert.Equal(18, resultado.Valor.NuevaVersion.Valor);
        Assert.Null(resultado.Valor.NuevaVersion.VigenteHasta);
        Assert.True(original.EstaVigenteEn(new DateOnly(2026, 11, 30)));
        Assert.False(original.EstaVigenteEn(new DateOnly(2026, 12, 1)));
        Assert.True(resultado.Valor.NuevaVersion.EstaVigenteEn(new DateOnly(2026, 12, 1)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public void NuevaVersion_ConSolapamientoEnFechas_RechazaConEDat006()
    {
        var original = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "TOPE_ACTIVOS",
            40_000_000,
            "USD_CENTAVOS",
            new DateOnly(2026, 6, 1),
            null,
            Ahora,
            EstadoVigenciaArticulo.Vigente,
            FechaNorma).Valor;

        var resultado = original.NuevaVersion(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            50_000_000,
            new DateOnly(2026, 6, 1),
            Ahora,
            EstadoVigenciaArticulo.Vigente,
            FechaNorma);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Dat006, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-3")]
    public void Crear_ConArticuloDerogado_RechazaConEReg003()
    {
        var resultado = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "PCT_AHO_SOCIO",
            500,
            "PORCENTAJE_CENTESIMAS",
            new DateOnly(2026, 11, 26),
            null,
            Ahora,
            EstadoVigenciaArticulo.Derogado,
            FechaNorma);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Reg003, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-4")]
    public void Crear_ConVigenciaAnteriorANorma_RechazaConEReg010()
    {
        var resultado = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "PCT_AHO_SOCIO",
            500,
            "PORCENTAJE_CENTESIMAS",
            FechaNorma.AddDays(-1),
            null,
            Ahora,
            EstadoVigenciaArticulo.Vigente,
            FechaNorma);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Reg010, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-4")]
    public void Crear_PlazoSuplenciaOcMayorATreinta_RechazaConEReg007()
    {
        var resultado = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            ParametroNormativo.CodigoPlazoSuplenciaOc,
            31,
            "DIAS_TERMINO",
            new DateOnly(2026, 11, 26),
            null,
            Ahora,
            EstadoVigenciaArticulo.Vigente,
            FechaNorma);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Reg007, resultado.Error.Codigo);
    }

    [Theory]
    [InlineData(SentidoValidacionJerarquica.Maximo, 30, 30, ResultadoValidacionJerarquica.Conforme)]
    [InlineData(SentidoValidacionJerarquica.Maximo, 20, 30, ResultadoValidacionJerarquica.MasEstricto)]
    [InlineData(SentidoValidacionJerarquica.Maximo, 45, 30, ResultadoValidacionJerarquica.Contradice)]
    [InlineData(SentidoValidacionJerarquica.Minimo, 10, 10, ResultadoValidacionJerarquica.Conforme)]
    [InlineData(SentidoValidacionJerarquica.Minimo, 15, 10, ResultadoValidacionJerarquica.MasEstricto)]
    [InlineData(SentidoValidacionJerarquica.Minimo, 5, 10, ResultadoValidacionJerarquica.Contradice)]
    [Trait("Criterio", "SCRUM-63/CA-2")]
    public void ValidacionJerarquica_EvaluaSentidoMaximoYMinimo(
        SentidoValidacionJerarquica sentido,
        long valorInferior,
        long valorSuperior,
        ResultadoValidacionJerarquica esperado)
    {
        var superior = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "LIMITE_TEST",
            valorSuperior,
            "DIAS_TERMINO",
            new DateOnly(2025, 10, 21),
            null,
            Ahora).Valor;

        var inferior = ParametroNormativo.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "LIMITE_TEST",
            valorInferior,
            "DIAS_TERMINO",
            new DateOnly(2026, 12, 1),
            null,
            Ahora).Valor;

        var eval = ValidacionJerarquica.Evaluar(
            Guid.CreateVersion7(),
            inferior,
            superior,
            nivelJerarquicoInferior: 7,
            nivelJerarquicoSuperior: 6,
            sentido,
            Ahora);

        Assert.True(eval.EsExito);
        Assert.Equal(esperado, eval.Valor.ResultadoEvaluacion);
    }
}
