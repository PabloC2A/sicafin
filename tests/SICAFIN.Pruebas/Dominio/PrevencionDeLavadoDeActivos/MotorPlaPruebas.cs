using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-84")]
public sealed class MotorPlaPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    private static readonly ParametrosControlEfectivo ParametrosBase = new(
        EfectivoMaximo: Dinero.DeDolares(10_000m),
        UmbralLicitud: Dinero.DeDolares(5_000m),
        DiasAcumuladoUmbral: 30);

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-3")]
    [Trait("Criterio", "SCRUM-84/CA-4")]
    public void EvaluarOperacion_BordesEfectivoMaximoYLicitud_CumpleReglasExactas()
    {
        var bajoLicitud = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(4_999.99m), AfectaEfectivo: true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            ParametrosBase);
        Assert.True(bajoLicitud.EsExito);
        Assert.True(bajoLicitud.Valor.Permitida);
        Assert.False(bajoLicitud.Valor.RequiereFormularioLicitud);

        var enLicitud = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(5_000.00m), AfectaEfectivo: true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            ParametrosBase);
        Assert.True(enLicitud.EsExito);
        Assert.True(enLicitud.Valor.Permitida);
        Assert.True(enLicitud.Valor.RequiereFormularioLicitud);

        var bajoMaximo = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(9_999.99m), AfectaEfectivo: true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            ParametrosBase);
        Assert.True(bajoMaximo.EsExito);
        Assert.True(bajoMaximo.Valor.Permitida);
        Assert.True(bajoMaximo.Valor.RequiereFormularioLicitud);

        var enMaximo = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(10_000.00m), AfectaEfectivo: true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            ParametrosBase);
        Assert.True(enMaximo.EsExito);
        Assert.False(enMaximo.Valor.Permitida);
        Assert.Equal(MotorPla.CodigoErrorEfectivoMaximo, enMaximo.Valor.CodigoError);
        Assert.Equal(MotorPla.CodigoSenalRechazoEfectivoMaximo, enMaximo.Valor.CodigoSenalPla);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-3")]
    public void EvaluarOperacion_AcumuladoVentanaAlcanzaMaximo_RechazaPorFraccionamiento()
    {
        var resultado = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(
                MontoOperacion: Dinero.DeDolares(4_000m),
                AfectaEfectivo: true,
                AcumuladoVentanaEfectivo: Dinero.DeDolares(6_000m),
                AcumuladoMesEfectivo: Dinero.DeDolares(2_000m),
                FechaOperativa),
            ParametrosBase);

        Assert.True(resultado.EsExito);
        Assert.False(resultado.Valor.Permitida);
        Assert.Equal(MotorPla.CodigoErrorFraccionamiento, resultado.Valor.CodigoError);
        Assert.Equal(MotorPla.CodigoSenalFraccionamiento, resultado.Valor.CodigoSenalPla);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-3")]
    public void EvaluarOperacion_SinEfectivo_NoComputaLimitesNiLicitud()
    {
        var resultado = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(
                MontoOperacion: Dinero.DeDolares(25_000m),
                AfectaEfectivo: false,
                AcumuladoVentanaEfectivo: Dinero.DeDolares(9_000m),
                AcumuladoMesEfectivo: Dinero.DeDolares(4_900m),
                FechaOperativa),
            ParametrosBase);

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.Permitida);
        Assert.False(resultado.Valor.RequiereFormularioLicitud);
        Assert.Null(resultado.Valor.CodigoSenalPla);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-1")]
    [Trait("Criterio", "SCRUM-84/CA-6")]
    public void EvaluarOperacion_ParametrosDinamicosYValidaciones_RechazaValoresInvalidos()
    {
        var parametrosAjustados = new ParametrosControlEfectivo(
            EfectivoMaximo: Dinero.DeDolares(6_000m),
            UmbralLicitud: Dinero.DeDolares(2_500m),
            DiasAcumuladoUmbral: 15);

        var licitudAjustada = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(2_500m), AfectaEfectivo: true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            parametrosAjustados);
        Assert.True(licitudAjustada.EsExito);
        Assert.True(licitudAjustada.Valor.Permitida);
        Assert.True(licitudAjustada.Valor.RequiereFormularioLicitud);

        var maximoAjustado = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(6_000m), AfectaEfectivo: true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            parametrosAjustados);
        Assert.True(maximoAjustado.EsExito);
        Assert.False(maximoAjustado.Valor.Permitida);
        Assert.Equal(MotorPla.CodigoSenalRechazoEfectivoMaximo, maximoAjustado.Valor.CodigoSenalPla);

        var invalido = MotorPla.EvaluarOperacion(
            new ContextoControlEfectivo(Dinero.DeDolares(100m), true, Dinero.Cero, Dinero.Cero, FechaOperativa),
            new ParametrosControlEfectivo(Dinero.Cero, Dinero.DeDolares(5_000m), 30));
        Assert.True(invalido.EsFallo);
        Assert.Equal(MotorPla.CodigoErrorParametroInvalido, invalido.Error.Codigo);
    }
}
