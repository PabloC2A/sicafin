using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Historia", "SCRUM-116")]
public sealed class ConflictoNormativoPruebas
{
    private static readonly Guid EnteId = Guid.CreateVersion7();
    private static readonly Guid ActorId = Guid.CreateVersion7();
    private static readonly DateOnly Fecha = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-1")]
    public void Crear_DistintoNivelJerarquico_ProponeYExigeNormaSuperior()
    {
        var ley = CrearNorma(3, TipoNorma.LeyOrganica, "LOEPS-C1");
        var resolucion = CrearNorma(6, TipoNorma.Resolucion, "RES-C1");

        var ok = ConflictoNormativo.Crear(
            resolucion,
            ley,
            "Plazo fijo para socios",
            CriterioConflictoNormativo.Jerarquia,
            null,
            "Constitución Art. 425: la ley orgánica prevalece sobre la resolución.",
            Fecha,
            ActorId);
        Assert.True(ok.EsExito);
        Assert.Equal(ley.NormaId, ok.Valor.NormaPrevaleceId);

        var invalido = ConflictoNormativo.Crear(
            resolucion,
            ley,
            "Plazo fijo para socios",
            CriterioConflictoNormativo.Jerarquia,
            resolucion.NormaId,
            "Intento de invertir jerarquía.",
            Fecha,
            ActorId);
        Assert.True(invalido.EsFallo);
        Assert.Equal("E-REG-CONF-JERARQUIA", invalido.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-116/CA-1")]
    public void Crear_MismoNivelJerarquico_ExigeDecisionHumanaConCriterioNoJerarquico()
    {
        var resA = CrearNorma(6, TipoNorma.Resolucion, "SEPS-A");
        var resB = CrearNorma(6, TipoNorma.Resolucion, "JPRF-B");

        var rechazoJerarquia = ConflictoNormativo.Crear(
            resA,
            resB,
            "Reporte ROS",
            CriterioConflictoNormativo.Jerarquia,
            resA.NormaId,
            "Mismo nivel no se resuelve por jerarquía.",
            Fecha,
            ActorId);
        Assert.True(rechazoJerarquia.EsFallo);
        Assert.Equal("E-REG-CONF-MISMO-NIVEL", rechazoJerarquia.Error.Codigo);

        var decisionHumana = ConflictoNormativo.Crear(
            resA,
            resB,
            "Reporte ROS",
            CriterioConflictoNormativo.Especialidad,
            resA.NormaId,
            "Prevalece la norma especial de prevención de lavado para cajas.",
            Fecha,
            ActorId);
        Assert.True(decisionHumana.EsExito);
        Assert.Equal(resA.NormaId, decisionHumana.Valor.NormaPrevaleceId);
    }

    private static Norma CrearNorma(int nivel, TipoNorma tipo, string numero)
    {
        var res = Norma.Crear(
            EnteId,
            nivel,
            tipo,
            null,
            "Codificación",
            numero,
            $"Título {numero}",
            Fecha,
            Fecha,
            null,
            "RO 100",
            "https://www.seps.gob.ec/norma");
        Assert.True(res.EsExito);
        return res.Valor;
    }
}
