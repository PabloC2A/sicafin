using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Common;

namespace SICAFIN.Tests.Domain;

/// <summary>
/// Nivel 2: ventanilla con vigencia (m_tellers).
/// </summary>
public sealed class Nivel2Tests
{
    [Fact]
    public void Caja_SinVigencia_SiempreVigente()
    {
        var caja = Caja.Crear("Ventanilla 1", Guid.CreateVersion7());

        Assert.True(caja.EstaVigenteEn(new DateOnly(2026, 1, 1)));
        Assert.True(caja.EstaVigenteEn(new DateOnly(2030, 12, 31)));
    }

    [Fact]
    public void Caja_VigenciaInvertida_Lanza()
    {
        Assert.Throws<DomainException>(() => Caja.Crear(
            "Ventanilla 1", Guid.CreateVersion7(), null,
            new DateOnly(2026, 12, 31), new DateOnly(2026, 1, 1)));
    }

    [Fact]
    public void Caja_FueraDeVigencia_NoVigente()
    {
        var caja = Caja.Crear("Ventanilla 1", Guid.CreateVersion7(), null,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31));

        Assert.True(caja.EstaVigenteEn(new DateOnly(2026, 6, 15)));
        Assert.False(caja.EstaVigenteEn(new DateOnly(2027, 1, 5)));
        Assert.False(caja.EstaVigenteEn(new DateOnly(2025, 12, 31)));
    }
}
