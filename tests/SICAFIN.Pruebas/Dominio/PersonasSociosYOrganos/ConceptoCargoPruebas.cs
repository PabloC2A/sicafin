using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Socios;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-43")]
public sealed class ConceptoCargoPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-5")]
    public void Crear_FijoYPorcentajeValidos_NormalizaCodigoYAceptaVigencia()
    {
        var resolucionId = Guid.CreateVersion7();

        var fijo = ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "  cuota_anual  ",
            TipoValorCargo.Fijo,
            1500,
            FechaOperativa,
            FechaOperativa.AddMonths(12),
            FechaOperativa,
            resolucionId);

        Assert.True(fijo.EsExito);
        Assert.Equal("CUOTA_ANUAL", fijo.Valor.Codigo);
        Assert.Equal("FIJO", fijo.Valor.TipoValorComoTexto());
        Assert.Equal(1500L, fijo.Valor.Valor);

        var porcentaje = ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "aportacion_extra",
            TipoValorCargo.Porcentaje,
            50_000,
            FechaOperativa,
            vigenteHasta: null,
            FechaOperativa,
            resolucionId);

        Assert.True(porcentaje.EsExito);
        Assert.Equal("PORCENTAJE", porcentaje.Valor.TipoValorComoTexto());
        Assert.Equal(50_000L, porcentaje.Valor.Valor);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-5")]
    public void Crear_RechazaValoresFueraDeRangoYFirmasRetroactivas()
    {
        var resolucionId = Guid.CreateVersion7();

        Assert.Equal("E-GOB-CONCEPTO-VALOR-INVALIDO", ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "CARGO",
            TipoValorCargo.Fijo,
            0,
            FechaOperativa,
            null,
            FechaOperativa,
            resolucionId).Error.Codigo);

        Assert.Equal("E-GOB-CONCEPTO-VALOR-INVALIDO", ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "TASA",
            TipoValorCargo.Porcentaje,
            ConceptoCargo.ValorMaximoMillonesimas + 1,
            FechaOperativa,
            null,
            FechaOperativa,
            resolucionId).Error.Codigo);

        Assert.Equal("E-GOB-VIGENCIA-RETROACTIVA", ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "RETRO",
            TipoValorCargo.Fijo,
            500,
            FechaOperativa.AddDays(-1),
            null,
            FechaOperativa,
            resolucionId).Error.Codigo);

        Assert.Equal("E-GOB-VIGENCIA-RANGO-INVALIDO", ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "RANGO",
            TipoValorCargo.Fijo,
            500,
            FechaOperativa.AddDays(5),
            FechaOperativa.AddDays(4),
            FechaOperativa,
            resolucionId).Error.Codigo);
    }
}
