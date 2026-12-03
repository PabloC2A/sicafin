using SICAFIN.Dominio.CajaYTesoreria;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Pruebas.Dominio.CajaYTesoreria;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-35")]
public sealed class TipoTransaccionPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Crear_DatosValidos_NormalizaCodigoYEvaluaDobleFirmaR03()
    {
        var tipoId = Guid.CreateVersion7();
        var resultado = TipoTransaccion.Crear(
            tipoId,
            "  ret_especial ",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Egreso,
            afectaEfectivo: true,
            permitidaNorma: true,
            requiereDobleFirma: true,
            Dinero.DeDolares(500m));

        Assert.True(resultado.EsExito);
        var tipo = resultado.Valor;
        Assert.Equal(tipoId, tipo.TipoId);
        Assert.Equal("RET_ESPECIAL", tipo.Codigo);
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

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Crear_NoPermitidaNormaODobleFirmaInconsistente_RechazaConCodigosEstables()
    {
        var noPermitida = TipoTransaccion.Crear(
            Guid.CreateVersion7(),
            "MULTA_NUEVA",
            ModuloTransaccion.Per,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma: false,
            requiereDobleFirma: false,
            Dinero.Cero);
        Assert.True(noPermitida.EsFallo);
        Assert.Equal("E-TES-TIPO-NO-PERMITIDO", noPermitida.Error.Codigo);

        var dobleFirmaInconsistente = TipoTransaccion.Crear(
            Guid.CreateVersion7(),
            "DEP_ESPECIAL",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma: true,
            requiereDobleFirma: false,
            Dinero.DeDolares(100m));
        Assert.True(dobleFirmaInconsistente.EsFallo);
        Assert.Equal("E-TES-DOBLE-FIRMA-INCONSISTENTE", dobleFirmaInconsistente.Error.Codigo);

        var montoNegativo = TipoTransaccion.Crear(
            Guid.CreateVersion7(),
            "DEP_NEG",
            ModuloTransaccion.Aho,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma: true,
            requiereDobleFirma: true,
            Dinero.DeCentavos(-1));
        Assert.True(montoNegativo.EsFallo);
        Assert.Equal("E-TES-DOBLE-FIRMA-MONTO-INVALIDO", montoNegativo.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Crear_CodigoModuloNaturalezaOIdInvalidos_RechazaCorrectamente()
    {
        var idVacio = TipoTransaccion.Crear(
            Guid.Empty, "DEP_TEST", ModuloTransaccion.Tes, NaturalezaTransaccion.Ingreso, true, true, false, Dinero.Cero);
        Assert.Equal("E-TES-TIPO-ID-INVALIDO", idVacio.Error.Codigo);

        var codigoVacio = TipoTransaccion.Crear(
            Guid.CreateVersion7(), "   ", ModuloTransaccion.Tes, NaturalezaTransaccion.Ingreso, true, true, false, Dinero.Cero);
        Assert.Equal("E-TES-TIPO-CODIGO-INVALIDO", codigoVacio.Error.Codigo);

        var codigoLargo = TipoTransaccion.Crear(
            Guid.CreateVersion7(), new string('A', 201), ModuloTransaccion.Tes, NaturalezaTransaccion.Ingreso, true, true, false, Dinero.Cero);
        Assert.Equal("E-TES-TIPO-CODIGO-INVALIDO", codigoLargo.Error.Codigo);

        var moduloInvalido = TipoTransaccion.Crear(
            Guid.CreateVersion7(), "DEP_TEST", (ModuloTransaccion)99, NaturalezaTransaccion.Ingreso, true, true, false, Dinero.Cero);
        Assert.Equal("E-TES-TIPO-MODULO-INVALIDO", moduloInvalido.Error.Codigo);

        var naturalezaInvalida = TipoTransaccion.Crear(
            Guid.CreateVersion7(), "DEP_TEST", ModuloTransaccion.Tes, (NaturalezaTransaccion)99, true, true, false, Dinero.Cero);
        Assert.Equal("E-TES-TIPO-NATURALEZA-INVALIDA", naturalezaInvalida.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-35/CA-1")]
    public void Reconstruir_PermiteLeerFilasSemillaConPermitidaNormaFalsa_YActualizarExigeNorma()
    {
        var multa = TipoTransaccion.Reconstruir(
            Guid.CreateVersion7(),
            "MULTA",
            ModuloTransaccion.Per,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma: false,
            requiereDobleFirma: false,
            Dinero.Cero);

        Assert.False(multa.PermitidaNorma);
        Assert.False(multa.RequiereDobleFirmaPara(Dinero.DeDolares(10m)));

        var rechazo = multa.Actualizar(
            "MULTA",
            ModuloTransaccion.Per,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: true,
            permitidaNorma: false,
            requiereDobleFirma: false,
            Dinero.Cero);
        Assert.True(rechazo.EsFallo);
        Assert.Equal("E-TES-TIPO-NO-PERMITIDO", rechazo.Error.Codigo);

        var habilitado = multa.Actualizar(
            "multa_habilitada",
            ModuloTransaccion.Tes,
            NaturalezaTransaccion.Ingreso,
            afectaEfectivo: false,
            permitidaNorma: true,
            requiereDobleFirma: true,
            Dinero.Cero);
        Assert.True(habilitado.EsExito);
        Assert.Equal("MULTA_HABILITADA", multa.Codigo);
        Assert.True(multa.PermitidaNorma);
        Assert.True(multa.RequiereDobleFirmaPara(Dinero.DeCentavos(1)));
    }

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
