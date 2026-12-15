using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Dominio.Cobranza;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-63")]
public sealed class MedidaAlivioPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-1")]
    public void Crear_ConTerritoriosYFechasValidas_AplicaSoloEnTerritorioYPeriodo()
    {
        var medidaId = Guid.CreateVersion7();
        var territorio = TerritorioAlivio.Crear(medidaId, "17", "1701").Valor;

        var resultado = MedidaAlivio.Crear(
            medidaId,
            Guid.CreateVersion7(),
            "ALIVIO_2026_Q4",
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 12, 31),
            new DateOnly(2027, 1, 15),
            [territorio],
            new DateOnly(2026, 10, 1));

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.AplicaA("17", "1701", null, new DateOnly(2026, 11, 26)));
        Assert.False(resultado.Valor.AplicaA("09", "0901", null, new DateOnly(2026, 11, 26)));
        Assert.False(resultado.Valor.AplicaA("17", "1701", null, new DateOnly(2027, 1, 1)));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-4")]
    public void Crear_ConAmbitoTerritorialSolapadoODuplicado_RechazaDuplicado()
    {
        var medidaId = Guid.CreateVersion7();
        var provincia = TerritorioAlivio.Crear(medidaId, "17").Valor;
        var canton = TerritorioAlivio.Crear(medidaId, "17", "1701").Valor;
        var parroquia = TerritorioAlivio.Crear(medidaId, "17", "1701", "170101").Valor;

        var provYCanton = MedidaAlivio.Crear(
            medidaId, Guid.CreateVersion7(), "ALIVIO_DUP_1", new DateOnly(2026, 11, 1), null, null, [provincia, canton]);
        Assert.True(provYCanton.EsFallo);
        Assert.Equal(CodigosError.PersistenciaDuplicado, provYCanton.Error.Codigo);

        var cantonYParroquia = MedidaAlivio.Crear(
            medidaId, Guid.CreateVersion7(), "ALIVIO_DUP_2", new DateOnly(2026, 11, 1), null, null, [canton, parroquia]);
        Assert.True(cantonYParroquia.EsFallo);
        Assert.Equal(CodigosError.PersistenciaDuplicado, cantonYParroquia.Error.Codigo);

        var exacto = MedidaAlivio.Crear(
            medidaId, Guid.CreateVersion7(), "ALIVIO_DUP_3", new DateOnly(2026, 11, 1), null, null, [canton, canton]);
        Assert.True(exacto.EsFallo);
        Assert.Equal(CodigosError.PersistenciaDuplicado, exacto.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-63/CA-5")]
    public void Crear_ConMultiplesCantonesOParroquiasDeLaMismaProvincia_AplicaSoloEnLosAmbitosDeclarados()
    {
        var medidaId = Guid.CreateVersion7();
        var quito = TerritorioAlivio.Crear(medidaId, "17", "1701").Valor;
        var cayambe = TerritorioAlivio.Crear(medidaId, "17", "1702").Valor;

        var multiCanton = MedidaAlivio.Crear(
            medidaId,
            Guid.CreateVersion7(),
            "ALIVIO_PICHINCHA_CANTONES",
            new DateOnly(2026, 11, 1),
            new DateOnly(2026, 12, 31),
            null,
            [quito, cayambe]);

        Assert.True(multiCanton.EsExito);
        Assert.Equal(2, multiCanton.Valor.Territorios.Count);
        Assert.True(multiCanton.Valor.AplicaA("17", "1701", null, new DateOnly(2026, 11, 15)));
        Assert.True(multiCanton.Valor.AplicaA("17", "1702", "170201", new DateOnly(2026, 11, 15)));
        Assert.False(multiCanton.Valor.AplicaA("17", "1703", null, new DateOnly(2026, 11, 15)));

        var p1 = TerritorioAlivio.Crear(medidaId, "17", "1701", "170101").Valor;
        var p2 = TerritorioAlivio.Crear(medidaId, "17", "1701", "170102").Valor;
        var multiParroquia = MedidaAlivio.Crear(
            medidaId,
            Guid.CreateVersion7(),
            "ALIVIO_PARROQUIAS",
            new DateOnly(2026, 11, 1),
            null,
            null,
            [p1, p2]);

        Assert.True(multiParroquia.EsExito);
        Assert.True(multiParroquia.Valor.AplicaA("17", "1701", "170101", new DateOnly(2026, 11, 15)));
        Assert.True(multiParroquia.Valor.AplicaA("17", "1701", "170102", new DateOnly(2026, 11, 15)));
        Assert.False(multiParroquia.Valor.AplicaA("17", "1701", "170103", new DateOnly(2026, 11, 15)));
    }
}
