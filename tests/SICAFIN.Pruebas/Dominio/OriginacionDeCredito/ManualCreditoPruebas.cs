using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.OriginacionDeCredito;

namespace SICAFIN.Pruebas.Dominio.OriginacionDeCredito;

[Trait("Historia", "SCRUM-66")]
public sealed class ManualCreditoPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-66/CA-1")]
    public void NuevaVersion_IncrementaCorrelativoYConservaHistorial()
    {
        var manual = ManualCredito.Crear(Guid.CreateVersion7()).Valor;
        var organoId = Guid.CreateVersion7();
        var v1Id = Guid.CreateVersion7();
        var n1 = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            v1Id,
            Dinero.DeCentavos(0),
            Dinero.DeCentavos(100_000),
            NivelRiesgoAprobacion.Bajo,
            organoId,
            1,
            DateTimeOffset.UtcNow).Valor;

        var res1 = manual.NuevaVersion(v1Id, Guid.CreateVersion7(), new DateOnly(2026, 1, 1), [n1]);
        Assert.True(res1.EsExito);
        Assert.Equal(1, res1.Valor.Version);

        var v2Id = Guid.CreateVersion7();
        var n2 = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            v2Id,
            Dinero.DeCentavos(0),
            Dinero.DeCentavos(250_000),
            NivelRiesgoAprobacion.Medio,
            organoId,
            2,
            DateTimeOffset.UtcNow).Valor;

        var res2 = manual.NuevaVersion(v2Id, Guid.CreateVersion7(), new DateOnly(2026, 6, 1), [n2]);
        Assert.True(res2.EsExito);
        Assert.Equal(2, res2.Valor.Version);
        Assert.Equal(2, manual.Versiones.Count);
        Assert.Equal(v1Id, manual.VersionVigente(new DateOnly(2026, 3, 15))?.VersionManualId);
        Assert.Equal(v2Id, manual.VersionVigente(new DateOnly(2026, 6, 1))?.VersionManualId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-66/CA-1")]
    public void NuevaVersion_VigenciaAnteriorALaPrevia_Rechaza()
    {
        var manual = ManualCredito.Crear(Guid.CreateVersion7()).Valor;
        var organoId = Guid.CreateVersion7();
        var v1Id = Guid.CreateVersion7();
        var n1 = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            v1Id,
            Dinero.DeCentavos(0),
            Dinero.DeCentavos(100_000),
            NivelRiesgoAprobacion.Bajo,
            organoId,
            1,
            DateTimeOffset.UtcNow).Valor;

        Assert.True(manual.NuevaVersion(v1Id, Guid.CreateVersion7(), new DateOnly(2026, 6, 1), [n1]).EsExito);

        var v2Id = Guid.CreateVersion7();
        var n2 = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            v2Id,
            Dinero.DeCentavos(0),
            Dinero.DeCentavos(100_000),
            NivelRiesgoAprobacion.Bajo,
            organoId,
            1,
            DateTimeOffset.UtcNow).Valor;

        var res2 = manual.NuevaVersion(v2Id, Guid.CreateVersion7(), new DateOnly(2026, 5, 31), [n2]);
        Assert.True(res2.EsFallo);
        Assert.Equal("E-CRE-MANUAL-VIGENCIA", res2.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-66/CA-1")]
    public void NivelAprobacion_ValidaRangosFirmasYCobertura()
    {
        var versionId = Guid.CreateVersion7();
        var organoId = Guid.CreateVersion7();

        var rangoInvalido = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            versionId,
            Dinero.DeCentavos(200_000),
            Dinero.DeCentavos(100_000),
            NivelRiesgoAprobacion.Medio,
            organoId,
            1,
            DateTimeOffset.UtcNow);
        Assert.True(rangoInvalido.EsFallo);
        Assert.Equal("E-CRE-NIVEL-MONTO", rangoInvalido.Error.Codigo);

        var firmasInvalidas = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            versionId,
            Dinero.DeCentavos(0),
            Dinero.DeCentavos(100_000),
            NivelRiesgoAprobacion.Medio,
            organoId,
            0,
            DateTimeOffset.UtcNow);
        Assert.True(firmasInvalidas.EsFallo);
        Assert.Equal("E-CRE-NIVEL-FIRMAS", firmasInvalidas.Error.Codigo);

        var valido = NivelAprobacion.Crear(
            Guid.CreateVersion7(),
            versionId,
            Dinero.DeCentavos(10_000),
            Dinero.DeCentavos(100_000),
            NivelRiesgoAprobacion.Medio,
            organoId,
            2,
            DateTimeOffset.UtcNow).Valor;

        Assert.True(valido.Cubre(Dinero.DeCentavos(50_000), NivelRiesgoAprobacion.Bajo));
        Assert.True(valido.Cubre(Dinero.DeCentavos(100_000), NivelRiesgoAprobacion.Medio));
        Assert.False(valido.Cubre(Dinero.DeCentavos(100_001), NivelRiesgoAprobacion.Bajo));
        Assert.False(valido.Cubre(Dinero.DeCentavos(50_000), NivelRiesgoAprobacion.Alto));
    }
}
