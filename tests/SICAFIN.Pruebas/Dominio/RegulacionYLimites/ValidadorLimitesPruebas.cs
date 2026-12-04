using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-85")]
public sealed class ValidadorLimitesPruebas
{
    private static ParametrosLimitesNormativos CrearParametrosEjemplo(
        long topeActivosCentavos = 40_000_000L,
        long pctAhorroCentesimas = 500L,
        long pctCreditoCentesimas = 500L,
        long pctActivoFijoCentesimas = 1_000L,
        long umbralResuCentavos = 1_000_000L,
        int diasAcumulado = 30,
        bool topeResuInclusivo = true) =>
        new(
            TopeActivos: Dinero.DeCentavos(topeActivosCentavos),
            PctAhorroSocio: Tasa.DeCentesimasDePorcentaje(pctAhorroCentesimas),
            PctCreditoSocio: Tasa.DeCentesimasDePorcentaje(pctCreditoCentesimas),
            PctActivoFijo: Tasa.DeCentesimasDePorcentaje(pctActivoFijoCentesimas),
            UmbralResu: Dinero.DeCentavos(umbralResuCentavos),
            DiasAcumuladoUmbral: diasAcumulado,
            TopeResuInclusivo: topeResuInclusivo);

    // ---------- CA-4 · Tope del RESU ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    public void VerificarTopeResu_BordeInclusivo_9999_99PermiteY10000_00BloqueaConSenal()
    {
        var umbral = Dinero.DeDolares(10_000m);

        var permitidoEnBorde = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.Cero,
            creditosVentana: Dinero.Cero,
            montoCreditoOperacion: Dinero.DeDolares(9_999.99m),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(TipoLimiteNormativo.TopeResu, permitidoEnBorde.Tipo);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, permitidoEnBorde.Nivel);
        Assert.True(permitidoEnBorde.AlertaRepresentanteLegal);
        Assert.True(permitidoEnBorde.AlertaOficialCumplimiento);
        Assert.Null(permitidoEnBorde.CodigoError);
        Assert.Null(permitidoEnBorde.CodigoSenalPla);

        var bloqueadoEnTope = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.Cero,
            creditosVentana: Dinero.Cero,
            montoCreditoOperacion: Dinero.DeDolares(10_000.00m),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.Bloqueado, bloqueadoEnTope.Nivel);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, bloqueadoEnTope.CodigoError);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, bloqueadoEnTope.CodigoSenalPla);
        Assert.True(bloqueadoEnTope.AlertaOficialCumplimiento);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    public void VerificarTopeResu_TopeExclusivo_PermiteIgualdadYBloqueaAlSuperar()
    {
        var umbral = Dinero.DeDolares(10_000m);

        var exacto = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.Cero,
            creditosVentana: Dinero.Cero,
            montoCreditoOperacion: Dinero.DeDolares(10_000.00m),
            umbralResu: umbral,
            topeResuInclusivo: false);

        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, exacto.Nivel);
        Assert.Null(exacto.CodigoError);

        var excedido = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.Cero,
            creditosVentana: Dinero.Cero,
            montoCreditoOperacion: Dinero.DeDolares(10_000.01m),
            umbralResu: umbral,
            topeResuInclusivo: false);

        Assert.Equal(NivelEvaluacionLimite.Bloqueado, excedido.Nivel);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, excedido.CodigoError);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, excedido.CodigoSenalPla);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    public void VerificarTopeResu_VentanaConRetiro_CreditosSumanYBloqueanAunqueSaldoSeaMenor()
    {
        var umbral = Dinero.DeDolares(10_000m);

        // Depósito USD 6.000 + retiro USD 5.000 => saldo USD 1.000, créditos ventana USD 6.000.
        // Segundo depósito USD 3.000 => saldo USD 4.000, créditos ventana USD 9.000 (90 % sin bloquear).
        var segundoDeposito = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.DeDolares(1_000m),
            creditosVentana: Dinero.DeDolares(6_000m),
            montoCreditoOperacion: Dinero.DeDolares(3_000m),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, segundoDeposito.Nivel);
        Assert.Null(segundoDeposito.CodigoError);

        // Otro depósito USD 1.000 => saldo USD 5.000 (< 10.000), pero créditos ventana = USD 10.000 => bloquea.
        var tercerDeposito = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.DeDolares(4_000m),
            creditosVentana: Dinero.DeDolares(9_000m),
            montoCreditoOperacion: Dinero.DeDolares(1_000m),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.Bloqueado, tercerDeposito.Nivel);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, tercerDeposito.CodigoError);
        Assert.Equal(ValidadorLimites.CodigoSenalRechazoTopeResu, tercerDeposito.CodigoSenalPla);
    }

    [Theory]
    [InlineData(-500_000L)]
    [InlineData(0L)]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    public void VerificarTopeResu_DebitoOCero_NoSumanYDevuelvenPermitido(long montoCentavos)
    {
        var umbral = Dinero.DeDolares(10_000m);

        var evaluacion = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.DeDolares(9_500m),
            creditosVentana: Dinero.DeDolares(9_500m),
            montoCreditoOperacion: Dinero.DeCentavos(montoCentavos),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.Permitido, evaluacion.Nivel);
        Assert.False(evaluacion.AlertaRepresentanteLegal);
        Assert.False(evaluacion.AlertaOficialCumplimiento);
        Assert.Null(evaluacion.CodigoError);
    }

    [Theory]
    [InlineData(-150L, 100L, "-0.50")]
    [InlineData(-101L, 100L, "-0.01")]
    [InlineData(-199L, 100L, "-0.99")]
    [Trait("Criterio", "SCRUM-85/CA-4")]
    public void VerificarTopeResu_SaldoProyectadoNegativoEntreMenosUnoYMenosNoventaYNueveCentavos_ConservaSignoEnMensaje(
        long saldoInicialCentavos,
        long montoCreditoCentavos,
        string saldoEsperadoTexto)
    {
        var umbral = Dinero.DeDolares(10_000m);

        var evaluacion = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.DeCentavos(saldoInicialCentavos),
            creditosVentana: Dinero.DeDolares(9_999m),
            montoCreditoOperacion: Dinero.DeCentavos(montoCreditoCentavos),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.Bloqueado, evaluacion.Nivel);
        Assert.Contains($"USD {saldoEsperadoTexto}", evaluacion.Mensaje, StringComparison.Ordinal);

        var alerta = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.DeCentavos(saldoInicialCentavos),
            creditosVentana: Dinero.DeDolares(8_999m),
            montoCreditoOperacion: Dinero.DeCentavos(montoCreditoCentavos),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, alerta.Nivel);
        Assert.Contains($"USD {saldoEsperadoTexto}", alerta.Mensaje, StringComparison.Ordinal);
    }

    // ---------- CA-2 · Alertas exactas al 90 % y bloqueo al superar ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    public void VerificarTopeResu_NoventaPorCientoExacto_AlertaSinBloquearYDebajoNoAlerta()
    {
        var umbral = Dinero.DeDolares(10_000m);

        var debajoDelNoventa = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.Cero,
            creditosVentana: Dinero.Cero,
            montoCreditoOperacion: Dinero.DeDolares(8_999.99m),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.Permitido, debajoDelNoventa.Nivel);
        Assert.False(debajoDelNoventa.AlertaRepresentanteLegal);
        Assert.False(debajoDelNoventa.AlertaOficialCumplimiento);

        var enNoventaExacto = ValidadorLimites.VerificarTopeResu(
            saldoActual: Dinero.Cero,
            creditosVentana: Dinero.Cero,
            montoCreditoOperacion: Dinero.DeDolares(9_000.00m),
            umbralResu: umbral,
            topeResuInclusivo: true);

        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, enNoventaExacto.Nivel);
        Assert.True(enNoventaExacto.AlertaRepresentanteLegal);
        Assert.True(enNoventaExacto.AlertaOficialCumplimiento);
        Assert.Null(enNoventaExacto.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    [Trait("Criterio", "SCRUM-85/CA-3")]
    public void EvaluarLimitesPrudenciales_TopeActivos_AlertaAlNoventaYSinBloqueoHastaCienLuegoBloquea()
    {
        var parametros = CrearParametrosEjemplo(topeActivosCentavos: 40_000_000L); // USD 400.000,00

        var bajoNoventa = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(ActivosProyectados: Dinero.DeDolares(359_999.99m)),
            parametros);
        Assert.True(bajoNoventa.EsExito);
        Assert.True(bajoNoventa.Valor.Permitida);
        Assert.False(bajoNoventa.Valor.TieneAlertas);

        var enNoventa = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(ActivosProyectados: Dinero.DeDolares(360_000.00m)),
            parametros);
        Assert.True(enNoventa.EsExito);
        Assert.True(enNoventa.Valor.Permitida);
        Assert.True(enNoventa.Valor.AlertaRepresentanteLegal);
        Assert.True(enNoventa.Valor.AlertaOficialCumplimiento);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, Assert.Single(enNoventa.Valor.Evaluaciones).Nivel);

        var enTopeExacto = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(ActivosProyectados: Dinero.DeDolares(400_000.00m)),
            parametros);
        Assert.True(enTopeExacto.EsExito);
        Assert.True(enTopeExacto.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, Assert.Single(enTopeExacto.Valor.Evaluaciones).Nivel);

        var excedido = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(ActivosProyectados: Dinero.DeDolares(400_000.01m)),
            parametros);
        Assert.True(excedido.EsExito);
        Assert.False(excedido.Valor.Permitida);
        Assert.NotNull(excedido.Valor.Bloqueo);
        Assert.Equal(TipoLimiteNormativo.TopeActivos, excedido.Valor.Bloqueo.Tipo);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeActivos, excedido.Valor.Bloqueo.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    [Trait("Criterio", "SCRUM-85/CA-3")]
    public void EvaluarLimitesPrudenciales_LimitesPorcentuales_UsanInt128SinDesbordeNiRedondeo()
    {
        // Con depósitos = USD 100,01 y PCT_AHO_SOCIO = 5 %, el tope exacto es USD 5,0005.
        // USD 5,00 se permite (con alerta 90 %), USD 5,01 se bloquea.
        var parametros = CrearParametrosEjemplo(pctAhorroCentesimas: 500L, pctCreditoCentesimas: 500L, pctActivoFijoCentesimas: 1_000L);

        var ahorroEnLimite = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                AhorroSocioProyectado: Dinero.DeDolares(5.00m),
                DepositosTotales: Dinero.DeDolares(100.01m)),
            parametros);
        Assert.True(ahorroEnLimite.EsExito);
        Assert.True(ahorroEnLimite.Valor.Permitida);
        Assert.Equal(NivelEvaluacionLimite.AlertaNoventaPorCiento, Assert.Single(ahorroEnLimite.Valor.Evaluaciones).Nivel);

        var ahorroExcedido = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                AhorroSocioProyectado: Dinero.DeDolares(5.01m),
                DepositosTotales: Dinero.DeDolares(100.01m)),
            parametros);
        Assert.True(ahorroExcedido.EsExito);
        Assert.False(ahorroExcedido.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteAhorroSocio, ahorroExcedido.Valor.Bloqueo!.CodigoError);

        // Magnitud extrema que desbordaría Int64 si no usara Int128:
        // base = 10^13 centavos, tasa = 50_000 millonésimas => 5 % = 5 * 10^11 centavos.
        var baseGrande = Dinero.DeCentavos(10_000_000_000_000L);
        var enNoventaGrande = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                CreditoSocioProyectado: Dinero.DeCentavos(450_000_000_000L),
                ActivosTotales: baseGrande),
            parametros);
        Assert.True(enNoventaGrande.EsExito);
        Assert.True(enNoventaGrande.Valor.Permitida);
        Assert.True(enNoventaGrande.Valor.AlertaRepresentanteLegal);
        Assert.True(enNoventaGrande.Valor.AlertaOficialCumplimiento);

        var creditoExcedido = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                CreditoSocioProyectado: Dinero.DeCentavos(500_000_000_001L),
                ActivosTotales: baseGrande),
            parametros);
        Assert.True(creditoExcedido.EsExito);
        Assert.False(creditoExcedido.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteCreditoSocio, creditoExcedido.Valor.Bloqueo!.CodigoError);

        // Activo fijo al 10 % (1000 centésimas) sobre activos totales = USD 100.000,00.
        var activoFijoExcedido = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                ActivosFijosProyectados: Dinero.DeDolares(10_000.01m),
                ActivosTotales: Dinero.DeDolares(100_000.00m)),
            parametros);
        Assert.True(activoFijoExcedido.EsExito);
        Assert.False(activoFijoExcedido.Valor.Permitida);
        Assert.Equal(ValidadorLimites.CodigoErrorLimiteActivoFijo, activoFijoExcedido.Valor.Bloqueo!.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-3")]
    public void EvaluarLimitesPrudenciales_OficinaUnica_PermiteUnaSinAlertaYBloqueaDosOMas()
    {
        var parametros = CrearParametrosEjemplo();

        var unaOficina = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(CantidadOficinasProyectadas: 1),
            parametros);
        Assert.True(unaOficina.EsExito);
        Assert.True(unaOficina.Valor.Permitida);
        Assert.False(unaOficina.Valor.TieneAlertas);

        var dosOficinas = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(CantidadOficinasProyectadas: 2),
            parametros);
        Assert.True(dosOficinas.EsExito);
        Assert.False(dosOficinas.Valor.Permitida);
        Assert.Equal(TipoLimiteNormativo.OficinaUnica, dosOficinas.Valor.Bloqueo!.Tipo);
        Assert.Equal(ValidadorLimites.CodigoErrorOficinaUnica, dosOficinas.Valor.Bloqueo.CodigoError);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-2")]
    public void EvaluarLimitesPrudenciales_MontosCero_NoDisparanAlertaDeNoventaPorCiento()
    {
        var parametros = CrearParametrosEjemplo();

        var resultado = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(
                ActivosProyectados: Dinero.Cero,
                AhorroSocioProyectado: Dinero.Cero,
                DepositosTotales: Dinero.Cero,
                CreditoSocioProyectado: Dinero.Cero,
                ActivosTotales: Dinero.Cero,
                ActivosFijosProyectados: Dinero.Cero,
                CantidadOficinasProyectadas: 0),
            parametros);

        Assert.True(resultado.EsExito);
        Assert.True(resultado.Valor.Permitida);
        Assert.False(resultado.Valor.TieneAlertas);
    }

    // ---------- CA-3 · Sin valores por defecto si falta parámetro vigente ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-3")]
    public void EvaluarLimitesPrudenciales_SiFaltaParametroRequerido_FallaConParametroNoVigente()
    {
        var sinParametros = new ParametrosLimitesNormativos();

        var faltaTopeActivos = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(ActivosProyectados: Dinero.DeDolares(100m)),
            sinParametros);
        Assert.True(faltaTopeActivos.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorParametroNoVigente, faltaTopeActivos.Error.Codigo);

        var faltaPctAhorro = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(AhorroSocioProyectado: Dinero.DeDolares(10m), DepositosTotales: Dinero.DeDolares(100m)),
            sinParametros);
        Assert.True(faltaPctAhorro.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorParametroNoVigente, faltaPctAhorro.Error.Codigo);

        var faltaPctCredito = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(CreditoSocioProyectado: Dinero.DeDolares(10m), ActivosTotales: Dinero.DeDolares(100m)),
            sinParametros);
        Assert.True(faltaPctCredito.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorParametroNoVigente, faltaPctCredito.Error.Codigo);

        var faltaPctActivoFijo = ValidadorLimites.EvaluarLimitesPrudenciales(
            new ContextoLimitesPrudenciales(ActivosFijosProyectados: Dinero.DeDolares(10m), ActivosTotales: Dinero.DeDolares(100m)),
            sinParametros);
        Assert.True(faltaPctActivoFijo.EsFallo);
        Assert.Equal(ValidadorLimites.CodigoErrorParametroNoVigente, faltaPctActivoFijo.Error.Codigo);
    }

    // ---------- CA-6 · Comportamiento dinámico ante cambios de parámetros ----------

    [Fact]
    [Trait("Criterio", "SCRUM-85/CA-6")]
    public void EvaluarYVerificarTopeResu_CambiarParametrosCambiaAlertaYBloqueoSinCambiarCodigo()
    {
        var contexto = new ContextoLimitesPrudenciales(
            ActivosProyectados: Dinero.DeDolares(250_000m),
            AhorroSocioProyectado: Dinero.DeDolares(6_000m),
            DepositosTotales: Dinero.DeDolares(100_000m),
            CreditoSocioProyectado: Dinero.DeDolares(4_000m),
            ActivosTotales: Dinero.DeDolares(100_000m),
            ActivosFijosProyectados: Dinero.DeDolares(9_000m));

        var parametrosHolgados = CrearParametrosEjemplo(
            topeActivosCentavos: 50_000_000L,    // 500.000 => 250.000 (50 %, permitido)
            pctAhorroCentesimas: 1_000L,         // 10 % => 6.000 <= 10.000 (permitido)
            pctCreditoCentesimas: 1_000L,        // 10 % => 4.000 <= 10.000 (permitido)
            pctActivoFijoCentesimas: 1_000L,     // 10 % => 9.000 (90 %, alerta)
            umbralResuCentavos: 2_000_000L);     // 20.000 => 7.000 (permitido)

        var resultadoHolgado = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametrosHolgados);
        Assert.True(resultadoHolgado.EsExito);
        Assert.True(resultadoHolgado.Valor.Permitida);
        Assert.True(resultadoHolgado.Valor.TieneAlertas);

        var resuHolgado = ValidadorLimites.VerificarTopeResu(
            Dinero.Cero,
            Dinero.Cero,
            Dinero.DeDolares(7_000m),
            parametrosHolgados.UmbralResu!.Value,
            parametrosHolgados.TopeResuInclusivo!.Value);
        Assert.Equal(NivelEvaluacionLimite.Permitido, resuHolgado.Nivel);

        var parametrosEstrictos = CrearParametrosEjemplo(
            topeActivosCentavos: 24_000_000L,    // 240.000 => 250.000 bloqueado
            pctAhorroCentesimas: 500L,           // 5 % => 6.000 bloqueado
            pctCreditoCentesimas: 300L,          // 3 % => 4.000 bloqueado
            pctActivoFijoCentesimas: 800L,       // 8 % => 9.000 bloqueado
            umbralResuCentavos: 700_000L);       // 7.000 => 7.000 bloqueado

        var resultadoEstricto = ValidadorLimites.EvaluarLimitesPrudenciales(contexto, parametrosEstrictos);
        Assert.True(resultadoEstricto.EsExito);
        Assert.False(resultadoEstricto.Valor.Permitida);
        Assert.Equal(4, resultadoEstricto.Valor.Bloqueos.Count);

        var resuEstricto = ValidadorLimites.VerificarTopeResu(
            Dinero.Cero,
            Dinero.Cero,
            Dinero.DeDolares(7_000m),
            parametrosEstrictos.UmbralResu!.Value,
            parametrosEstrictos.TopeResuInclusivo!.Value);
        Assert.Equal(NivelEvaluacionLimite.Bloqueado, resuEstricto.Nivel);
        Assert.Equal(ValidadorLimites.CodigoErrorTopeResu, resuEstricto.CodigoError);
    }
}
