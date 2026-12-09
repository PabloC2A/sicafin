using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Historia", "SCRUM-116")]
public sealed class NormaPruebas
{
    private static readonly Guid EnteId = Guid.CreateVersion7();
    private static readonly DateOnly Fecha = new(2026, 11, 20);

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-1")]
    public void Crear_DatosValidos_ConstruyeNormaYPrevalenciaJerarquica()
    {
        var leyRes = Norma.Crear(
            EnteId,
            3,
            TipoNorma.LeyOrganica,
            null,
            "LOEPS",
            "LOEPS-2011",
            "Ley Orgánica de Economía Popular y Solidaria",
            Fecha,
            Fecha,
            null,
            "RO 444",
            "https://www.seps.gob.ec/loeps");
        var resolucionRes = Norma.Crear(
            EnteId,
            6,
            TipoNorma.Resolucion,
            null,
            "Libro I",
            "JPRFM-2026-099-F",
            "Resolución de regulación para cajas",
            Fecha,
            Fecha,
            null,
            "RO 999",
            "https://www.bce.fin.ec/jprfm");
        var mismaJerarquiaRes = Norma.Crear(
            EnteId,
            6,
            TipoNorma.Resolucion,
            null,
            "Codificación SEPS",
            "SEPS-2026-099",
            "Resolución SEPS del mismo nivel",
            Fecha,
            Fecha,
            null,
            "RO 1000",
            "https://www.seps.gob.ec/seps");

        Assert.True(leyRes.EsExito);
        Assert.True(resolucionRes.EsExito);
        Assert.True(mismaJerarquiaRes.EsExito);

        Assert.True(leyRes.Valor.PrevaleceSobre(resolucionRes.Valor));
        Assert.False(resolucionRes.Valor.PrevaleceSobre(leyRes.Valor));
        Assert.Equal(leyRes.Valor.NormaId, resolucionRes.Valor.ProponerPrevalenciaSobre(leyRes.Valor));

        Assert.False(resolucionRes.Valor.PrevaleceSobre(mismaJerarquiaRes.Valor));
        Assert.Null(resolucionRes.Valor.ProponerPrevalenciaSobre(mismaJerarquiaRes.Valor));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-1")]
    public void Crear_VigenciaHastaAnteriorADesde_RechazaConErrorFuncional()
    {
        var res = Norma.Crear(
            EnteId,
            6,
            TipoNorma.Resolucion,
            null,
            "Codificación SEPS",
            "SEPS-2026-ERR",
            "Norma con fechas invertidas",
            Fecha,
            Fecha,
            Fecha.AddDays(-1),
            "RO 1001",
            "https://www.seps.gob.ec/err");

        Assert.True(res.EsFallo);
        Assert.Equal("E-REG-NORMA-VIGENCIA", res.Error.Codigo);
    }
}
