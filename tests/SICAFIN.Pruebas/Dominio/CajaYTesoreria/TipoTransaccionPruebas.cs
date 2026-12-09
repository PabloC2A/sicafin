using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Pruebas.Dominio.CajaYTesoreria;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-35")]
public sealed class TipoTransaccionPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Actualizar_TipoPermitido_ConfiguraAtributosYEvaluaDobleFirmaR03()
    {
        var tipo = TipoDeCatalogo("RET_AHO", permitidaNorma: true);

        var resultado = tipo.Actualizar(
            "  ret_aho ",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Egreso,
            afectaEfectivo: true,
            requiereDobleFirma: true,
            Dinero.DeDolares(500m));

        Assert.True(resultado.EsExito);
        Assert.Equal("RET_AHO", tipo.Codigo);
        Assert.Equal("AHO", tipo.ModuloComoTexto());
        Assert.Equal("E", tipo.NaturalezaComoTexto());
        Assert.True(tipo.AfectaEfectivo);
        Assert.True(tipo.PermitidaNorma);
        Assert.True(tipo.RequiereDobleFirma);
        Assert.Equal(50_000L, tipo.MontoDobleFirma.Centavos);

        Assert.False(tipo.RequiereDobleFirmaPara(Dinero.DeCentavos(49_999)));
        Assert.True(tipo.RequiereDobleFirmaPara(Dinero.DeCentavos(50_000)));
        Assert.True(tipo.RequiereDobleFirmaPara(Dinero.DeCentavos(100_000)));
    }

    [Theory]
    [InlineData(false, "MULTA", ModuloTransaccion.Per, NaturalezaTransaccion.Ingreso, false, 0L, "E-TES-TIPO-NO-PERMITIDO")]
    [InlineData(true, "REMESA_EXTERIOR", ModuloTransaccion.Per, NaturalezaTransaccion.Ingreso, false, 0L, "E-TES-TIPO-CODIGO-INMUTABLE")]
    [InlineData(true, "   ", ModuloTransaccion.Per, NaturalezaTransaccion.Ingreso, false, 0L, "E-TES-TIPO-CODIGO-INMUTABLE")]
    [InlineData(true, "MULTA", (ModuloTransaccion)99, NaturalezaTransaccion.Ingreso, false, 0L, "E-TES-TIPO-MODULO-INVALIDO")]
    [InlineData(true, "MULTA", ModuloTransaccion.Per, (NaturalezaTransaccion)99, false, 0L, "E-TES-TIPO-NATURALEZA-INVALIDA")]
    [InlineData(true, "MULTA", ModuloTransaccion.Per, NaturalezaTransaccion.Ingreso, false, 10_000L, "E-TES-DOBLE-FIRMA-INCONSISTENTE")]
    [InlineData(true, "MULTA", ModuloTransaccion.Per, NaturalezaTransaccion.Ingreso, true, -1L, "E-TES-DOBLE-FIRMA-MONTO-INVALIDO")]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Actualizar_Invalida_RechazaConCodigoEstableSinMutar(
        bool permitidaNorma,
        string codigo,
        ModuloTransaccion modulo,
        NaturalezaTransaccion naturaleza,
        bool requiereDobleFirma,
        long montoCentavos,
        string codigoError)
    {
        var tipo = TipoDeCatalogo("MULTA", permitidaNorma);

        var resultado = tipo.Actualizar(
            codigo, modulo, naturaleza, afectaEfectivo: false, requiereDobleFirma, Dinero.DeCentavos(montoCentavos));

        Assert.True(resultado.EsFallo);
        Assert.Equal(codigoError, resultado.Error.Codigo);
        Assert.Equal("MULTA", tipo.Codigo);
        Assert.Equal(permitidaNorma, tipo.PermitidaNorma);
        Assert.True(tipo.AfectaEfectivo);
        Assert.False(tipo.RequiereDobleFirma);
        Assert.Equal(0L, tipo.MontoDobleFirma.Centavos);
    }

    private static TipoTransaccion TipoDeCatalogo(string codigo, bool permitidaNorma) =>
        TipoTransaccion.Reconstruir(
            Guid.CreateVersion7(),
            codigo,
            ModuloTransaccion.Per,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma,
            requiereDobleFirma: false,
            Dinero.Cero);

    [Theory]
    [InlineData("aho", ModuloTransaccion.Aho, "AHO")]
    [InlineData(" CRE ", ModuloTransaccion.Cre, "CRE")]
    [InlineData("PER", ModuloTransaccion.Per, "PER")]
    [InlineData("TES", ModuloTransaccion.Tes, "TES")]
    [InlineData("CON", ModuloTransaccion.Con, "CON")]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void ParsearYFormatearModulo_ValoresValidos_SonReversibles(
        string entrada,
        ModuloTransaccion esperado,
        string literal)
    {
        var parseo = TipoTransaccion.ParsearModulo(entrada);
        Assert.True(parseo.EsExito);
        Assert.Equal(esperado, parseo.Valor);
        Assert.Equal(literal, TipoTransaccion.FormatearModulo(parseo.Valor));
    }

    [Theory]
    [InlineData("I", NaturalezaTransaccion.Ingreso, "I")]
    [InlineData(" ingreso ", NaturalezaTransaccion.Ingreso, "I")]
    [InlineData("E", NaturalezaTransaccion.Egreso, "E")]
    [InlineData("EGRESO", NaturalezaTransaccion.Egreso, "E")]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void ParsearYFormatearNaturaleza_ValoresValidos_MapeanAlLiteralSqlite(
        string entrada,
        NaturalezaTransaccion esperado,
        string literal)
    {
        var parseo = TipoTransaccion.ParsearNaturaleza(entrada);
        Assert.True(parseo.EsExito);
        Assert.Equal(esperado, parseo.Valor);
        Assert.Equal(literal, TipoTransaccion.FormatearNaturaleza(parseo.Valor));
    }
}
