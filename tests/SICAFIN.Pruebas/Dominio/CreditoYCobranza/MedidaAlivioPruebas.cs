using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.CreditoYCobranza;

namespace SICAFIN.Pruebas.Dominio.CreditoYCobranza;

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
    public void Crear_ConProvinciaDuplicada_RechazaDuplicado()
    {
        var medidaId = Guid.CreateVersion7();
        var t1 = TerritorioAlivio.Crear(medidaId, "17").Valor;
        var t2 = TerritorioAlivio.Crear(medidaId, "17", "1701").Valor;

        var resultado = MedidaAlivio.Crear(
            medidaId,
            Guid.CreateVersion7(),
            "ALIVIO_DUP",
            new DateOnly(2026, 11, 1),
            null,
            null,
            [t1, t2]);

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.PersistenciaDuplicado, resultado.Error.Codigo);
    }
}
