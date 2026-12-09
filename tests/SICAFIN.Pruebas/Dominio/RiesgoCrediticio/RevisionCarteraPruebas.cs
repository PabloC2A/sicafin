using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RiesgoCrediticio;

namespace SICAFIN.Pruebas.Dominio.RiesgoCrediticio;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-121")]
public sealed class RevisionCarteraPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-121/CA-1")]
    public void CrearYRevisarExpediente_DatosValidos_ConstruyeAgregadoYPrevieneDuplicados()
    {
        var auditorId = Guid.CreateVersion7();
        var exp1 = Guid.CreateVersion7();
        var exp2 = Guid.CreateVersion7();

        var revisionRes = RevisionCartera.Crear(
            RevisionCartera.PeriodicidadMensual,
            new DateOnly(2026, 11, 30),
            morosidadAmpliada: 4_500_000L,
            coberturaProvisiones: 120_000_000L,
            "Muestra mensual revisada conforme a política interna.",
            auditorId);

        Assert.True(revisionRes.EsExito);
        var revision = revisionRes.Valor;

        var res1 = revision.RevisarExpediente(exp1, RevisionCartera.ResultadoConforme, "Expediente completo.");
        var res2 = revision.RevisarExpediente(exp2, RevisionCartera.ResultadoObservado, "Falta pagaré certificado.");
        var dup = revision.RevisarExpediente(exp1, RevisionCartera.ResultadoConforme);

        Assert.True(res1.EsExito);
        Assert.True(res2.EsExito);
        Assert.True(dup.EsFallo);
        Assert.Equal(2, revision.Expedientes.Count);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-121/CA-1")]
    public void EvaluarExpedienteMuestra_DetectaVinculadosExcepcionesMorosidadIncompletosYConflicto()
    {
        var candidatoRiesgo = new CandidatoMuestraCartera(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "OP-2026-0001",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 10),
            SaldoCapital: 500_000,
            DiasMora: 35,
            EstadoCartera: "VENCIDA",
            EstadoExpediente: "INCOMPLETO",
            EsVinculado: true,
            CantidadExcepciones: 2,
            TieneConflictoInteresAprobacion: true);

        var candidatoLimpio = new CandidatoMuestraCartera(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "OP-2026-0002",
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 12),
            SaldoCapital: 800_000,
            DiasMora: 0,
            EstadoCartera: "POR_VENCER",
            EstadoExpediente: "COMPLETO",
            EsVinculado: false,
            CantidadExcepciones: 0,
            TieneConflictoInteresAprobacion: false);

        var evalRiesgo = RevisionCartera.EvaluarExpedienteMuestra(candidatoRiesgo);
        var evalLimpio = RevisionCartera.EvaluarExpedienteMuestra(candidatoLimpio);

        Assert.Equal(RevisionCartera.ResultadoObservado, evalRiesgo.ResultadoSugerido);
        Assert.True(evalRiesgo.EsVinculado);
        Assert.True(evalRiesgo.TieneExcepciones);
        Assert.True(evalRiesgo.TieneMorosidad);
        Assert.True(evalRiesgo.ExpedienteIncompleto);
        Assert.True(evalRiesgo.TieneConflictoInteresAprobacion);
        Assert.Equal(5, evalRiesgo.HallazgosDetectados.Count);

        Assert.Equal(RevisionCartera.ResultadoConforme, evalLimpio.ResultadoSugerido);
        Assert.Empty(evalLimpio.HallazgosDetectados);

        var muestra = RevisionCartera.SeleccionarMuestra([candidatoLimpio, candidatoRiesgo], 1);
        Assert.Single(muestra);
        Assert.Equal(candidatoRiesgo.ExpedienteCreditoId, muestra[0].ExpedienteCreditoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-121/CA-1")]
    public void CalcularIndicadoresYValidarIndependencia_CumpleRedondeoEIndependencia()
    {
        var indicadores = RevisionCartera.CalcularIndicadores([
            new CorteIndicadorCartera(SaldoTotal: 1_000_000, CarteraImproductiva: 50_000, ProvisionRequerida: 40_000, ProvisionConstituida: 50_000),
        ]);

        Assert.Equal(5_000_000L, indicadores.MorosidadAmpliada);
        Assert.Equal(125_000_000L, indicadores.CoberturaProvisiones);

        var rechazo = RevisionCartera.ValidarIndependencia(["AUDITOR", "CAJERO"]);
        Assert.True(rechazo.EsFallo);
        Assert.Equal(RevisionCartera.CodigoErrorIndependencia, rechazo.Error.Codigo);

        var observadoSinDetalle = RevisionExpediente.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            RevisionCartera.ResultadoObservado,
            observaciones: "   ");
        Assert.True(observadoSinDetalle.EsFallo);
    }
}
