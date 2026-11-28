using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-34")]
public sealed class VinculoComunPruebas
{
    [Theory]
    [InlineData(TipoEntidadInstitucion.Comunal, TipoVinculoComun.Gremio)]
    [InlineData(TipoEntidadInstitucion.Comunal, TipoVinculoComun.Barrial)]
    [InlineData(TipoEntidadInstitucion.Ahorro, TipoVinculoComun.Geografico)]
    [Trait("Criterio", "SCRUM-34/CA-4")]
    public void Crear_TipoIncompatibleConEntidad_RechazaConReg002(
        TipoEntidadInstitucion tipoEntidad,
        TipoVinculoComun tipoVinculo)
    {
        var resultado = VinculoComun.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            tipoEntidad,
            tipoVinculo,
            "Referencia territorial o gremial",
            "ACTA-ASAMBLEA-001",
            new DateOnly(2026, 1, 15));

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Reg002, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-34/CA-3")]
    public void CerrarVigencia_FechaValidaYNoCerrado_RegistraFinYBloqueaSegundoCierre()
    {
        var vinculo = VinculoComun.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoEntidadInstitucion.Ahorro,
            TipoVinculoComun.Gremio,
            "Asociación de Agricultores",
            "ACTA-ASAMBLEA-001",
            new DateOnly(2026, 1, 15)).Valor;

        var cierreInvalido = vinculo.CerrarVigencia(new DateOnly(2026, 1, 10));
        Assert.True(cierreInvalido.EsFallo);
        Assert.Equal("E-REG-VIGENCIA-INVALIDA", cierreInvalido.Error.Codigo);
        Assert.Null(vinculo.VigenteHasta);

        var cierreValido = vinculo.CerrarVigencia(new DateOnly(2026, 6, 30));
        Assert.True(cierreValido.EsExito);
        Assert.Equal(new DateOnly(2026, 6, 30), vinculo.VigenteHasta);

        var segundoCierre = vinculo.CerrarVigencia(new DateOnly(2026, 7, 15));
        Assert.True(segundoCierre.EsFallo);
        Assert.Equal(CodigosError.Dat004, segundoCierre.Error.Codigo);
    }
}
