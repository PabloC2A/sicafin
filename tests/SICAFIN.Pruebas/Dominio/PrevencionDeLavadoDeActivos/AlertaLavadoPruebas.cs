using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-84")]
public sealed class AlertaLavadoPruebas
{
    private static readonly DateOnly FechaOperativa = new(2026, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-2")]
    public void CrearPendiente_DatosValidos_CreaAlertaPendienteSinTransaccion()
    {
        var alertaId = Guid.CreateVersion7();
        var contraparteId = Guid.CreateVersion7();
        var senalId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();

        var resultado = AlertaLavado.CrearPendiente(
            alertaId,
            contraparteId,
            senalId,
            transaccionId: null,
            FechaOperativa,
            Dinero.DeDolares(10_000m),
            "Operación en efectivo rechazada por alcanzar el efectivo máximo.",
            oficialId);

        Assert.True(resultado.EsExito);
        Assert.Equal(alertaId, resultado.Valor.AlertaLavadoId);
        Assert.Equal(contraparteId, resultado.Valor.ContraparteId);
        Assert.Equal(senalId, resultado.Valor.SenalId);
        Assert.Null(resultado.Valor.TransaccionId);
        Assert.Equal(AlertaLavado.EstadoPendiente, resultado.Valor.Estado);
        Assert.Equal(1_000_000L, resultado.Valor.Monto.Centavos);
        Assert.Equal(oficialId, resultado.Valor.OficialId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-2")]
    public void CrearPendiente_SinContraparte_EsPermitido()
    {
        var resultado = AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(),
            contraparteId: null,
            Guid.CreateVersion7(),
            transaccionId: null,
            FechaOperativa,
            Dinero.DeDolares(6_000m),
            "Fraccionamiento detectado en ventanilla.",
            Guid.CreateVersion7());

        Assert.True(resultado.EsExito);
        Assert.Null(resultado.Valor.ContraparteId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-84/CA-2")]
    public void CrearPendiente_IdentificadoresOMotivoInvalidos_RechazaConErrorFuncional()
    {
        var senalId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();

        Assert.True(AlertaLavado.CrearPendiente(
            Guid.Empty, null, senalId, null, FechaOperativa, Dinero.DeDolares(100m), "Motivo", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), Guid.Empty, senalId, null, FechaOperativa, Dinero.DeDolares(100m), "Motivo", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), null, Guid.Empty, null, FechaOperativa, Dinero.DeDolares(100m), "Motivo", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), null, senalId, Guid.Empty, FechaOperativa, Dinero.DeDolares(100m), "Motivo", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), null, senalId, null, default, Dinero.DeDolares(100m), "Motivo", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), null, senalId, null, FechaOperativa, Dinero.DeCentavos(-1), "Motivo", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), null, senalId, null, FechaOperativa, Dinero.DeDolares(100m), "   ", oficialId).EsFallo);
        Assert.True(AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(), null, senalId, null, FechaOperativa, Dinero.DeDolares(100m), "Motivo", Guid.Empty).EsFallo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-90")]
    [Trait("Criterio", "SCRUM-90/CA-2")]
    public void Revisar_DesdePendienteORevisada_ActualizaAnalisisSinCerrar()
    {
        var pendiente = AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            FechaOperativa,
            Dinero.DeDolares(6_500m),
            "Fraccionamiento detectado.",
            Guid.CreateVersion7()).Valor;

        var revisada = pendiente.Revisar("Se solicita respaldo documental adicional al socio.", FechaOperativa);
        Assert.True(revisada.EsExito);
        Assert.Equal(AlertaLavado.EstadoRevisada, revisada.Valor.Estado);
        Assert.Equal("Se solicita respaldo documental adicional al socio.", revisada.Valor.Analisis);
        Assert.Equal(FechaOperativa, revisada.Valor.FechaRevision);
        Assert.Null(revisada.Valor.Decision);

        var segundaRevision = revisada.Valor.Revisar("Se recibieron comprobantes parciales.", FechaOperativa.AddDays(1));
        Assert.True(segundaRevision.EsExito);
        Assert.Equal(AlertaLavado.EstadoRevisada, segundaRevision.Valor.Estado);
        Assert.Equal(FechaOperativa.AddDays(1), segundaRevision.Valor.FechaRevision);
    }

    [Fact]
    [Trait("Historia", "SCRUM-90")]
    [Trait("Criterio", "SCRUM-90/CA-1")]
    public void Cerrar_ConDecisionValida_CierraAlertaYBloqueaCambiosPosteriores()
    {
        var pendiente = AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            FechaOperativa,
            Dinero.DeDolares(10_000m),
            "Intento de depósito superior al efectivo máximo.",
            Guid.CreateVersion7()).Valor;

        var revisada = pendiente.Revisar("Análisis preliminar del origen de fondos.", FechaOperativa).Valor;
        var cerrada = revisada.Cerrar("reportar", analisis: null, FechaOperativa);

        Assert.True(cerrada.EsExito);
        Assert.Equal(AlertaLavado.EstadoCerrada, cerrada.Valor.Estado);
        Assert.Equal(AlertaLavado.DecisionReportar, cerrada.Valor.Decision);
        Assert.Equal("Análisis preliminar del origen de fondos.", cerrada.Valor.Analisis);
        Assert.Equal(FechaOperativa, cerrada.Valor.FechaRevision);

        var reabrirRevision = cerrada.Valor.Revisar("Intento posterior", FechaOperativa);
        Assert.True(reabrirRevision.EsFallo);
        Assert.Equal(AlertaLavado.CodigoErrorEstado, reabrirRevision.Error.Codigo);

        var recerrar = cerrada.Valor.Cerrar(AlertaLavado.DecisionDescartar, "Otro criterio", FechaOperativa);
        Assert.True(recerrar.EsFallo);
        Assert.Equal(AlertaLavado.CodigoErrorEstado, recerrar.Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-90")]
    [Trait("Criterio", "SCRUM-90/CA-1")]
    public void RevisarYCerrar_EntradasInvalidas_RechazanConErrorFuncional()
    {
        var pendiente = AlertaLavado.CrearPendiente(
            Guid.CreateVersion7(),
            null,
            Guid.CreateVersion7(),
            null,
            FechaOperativa,
            Dinero.DeDolares(5_000m),
            "Motivo inicial.",
            Guid.CreateVersion7()).Valor;

        Assert.Equal(AlertaLavado.CodigoErrorAnalisis, pendiente.Revisar("   ", FechaOperativa).Error.Codigo);
        Assert.Equal(AlertaLavado.CodigoErrorDatos, pendiente.Revisar("Obs", default).Error.Codigo);
        Assert.Equal(AlertaLavado.CodigoErrorDatos, pendiente.Revisar("Obs", FechaOperativa.AddDays(-1)).Error.Codigo);
        Assert.Equal(AlertaLavado.CodigoErrorDecision, pendiente.Cerrar("BLOQUEAR", "Obs", FechaOperativa).Error.Codigo);
        Assert.Equal(AlertaLavado.CodigoErrorAnalisis, pendiente.Cerrar(AlertaLavado.DecisionDescartar, "  ", FechaOperativa).Error.Codigo);
    }
}
