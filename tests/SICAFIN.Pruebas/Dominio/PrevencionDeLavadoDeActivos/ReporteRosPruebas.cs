using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionDeLavadoDeActivos;

namespace SICAFIN.Pruebas.Dominio.PrevencionDeLavadoDeActivos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-91")]
public sealed class ReporteRosPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-1")]
    [Trait("Criterio", "SCRUM-91/CA-2")]
    public void AlertaReportarYRegistrarEnvio_ConPrecondicionValida_CalculaPlazoYRegistraConstancia()
    {
        var alertaId = Guid.CreateVersion7();
        var oficialId = Guid.CreateVersion7();
        var alerta = AlertaLavado.CrearPendiente(
            alertaId,
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            new DateOnly(2026, 11, 26),
            Dinero.DeDolares(12_000m),
            "Operación inusual sin respaldo económico.",
            oficialId).Valor;

        // No permite reportar antes de cerrar con decisión REPORTAR.
        var rechazoPendiente = alerta.Reportar(Guid.CreateVersion7(), new DateOnly(2026, 11, 26), 5);
        Assert.True(rechazoPendiente.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorPrecondicion, rechazoPendiente.Error.Codigo);

        var descartada = alerta.Cerrar(AlertaLavado.DecisionDescartar, "Justificada.", new DateOnly(2026, 11, 26)).Valor;
        var rechazoDescartada = descartada.Reportar(Guid.CreateVersion7(), new DateOnly(2026, 11, 26), 5);
        Assert.True(rechazoDescartada.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorPrecondicion, rechazoDescartada.Error.Codigo);

        var cerradaReportar = alerta.Cerrar(AlertaLavado.DecisionReportar, "Confirmado para ROS.", new DateOnly(2026, 11, 26)).Valor;
        var rosResultado = cerradaReportar.Reportar(Guid.CreateVersion7(), new DateOnly(2026, 11, 26), 5);
        Assert.True(rosResultado.EsExito);
        Assert.False(rosResultado.Valor.Enviado);

        // Jueves 2026-11-26 + 5 días término (V 27, L 30, M 1, X 2, J 3) = 2026-12-03.
        var fechaLimite = ReporteRos.CalcularFechaLimiteEnvio(new DateOnly(2026, 11, 26), 5);
        Assert.True(fechaLimite.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 3), fechaLimite.Valor);

        var enviado = rosResultado.Valor.RegistrarEnvio(new DateOnly(2026, 11, 30), "UAFE-ROS-2026-0001");
        Assert.True(enviado.EsExito);
        Assert.True(enviado.Valor.Enviado);
        Assert.Equal(new DateOnly(2026, 11, 30), enviado.Valor.FechaEnvio);
        Assert.Equal("UAFE-ROS-2026-0001", enviado.Valor.NumeroUafe);

        // No admite segundo registro de envío.
        var reenvio = enviado.Valor.RegistrarEnvio(new DateOnly(2026, 12, 1), "UAFE-ROS-2026-0002");
        Assert.True(reenvio.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorYaEnviado, reenvio.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-91/CA-4")]
    [Trait("Criterio", "SCRUM-91/CA-5")]
    public void AlertaManualYReglaComite_ExigeSesionComiteCuandoEstaParametrizada()
    {
        var alertaManual = AlertaLavado.CrearManualCerradaParaReportar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            null,
            new DateOnly(2026, 11, 26),
            Dinero.DeDolares(8_500m),
            "Patrón inusual detectado manualmente por el oficial.",
            "Se documenta fraccionamiento atípico sin alerta automática.",
            Guid.CreateVersion7());
        Assert.True(alertaManual.EsExito);
        Assert.Equal(AlertaLavado.EstadoCerrada, alertaManual.Valor.Estado);
        Assert.Equal(AlertaLavado.DecisionReportar, alertaManual.Valor.Decision);

        // Cuando requiere aprobación del comité, exige sesionComiteId.
        var sinComite = alertaManual.Valor.Reportar(
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            5,
            sesionComiteId: null,
            requiereAprobacionComite: true);
        Assert.True(sinComite.EsFallo);
        Assert.Equal(ReporteRos.CodigoErrorComite, sinComite.Error.Codigo);

        var sesionComiteId = Guid.CreateVersion7();
        var conComite = alertaManual.Valor.Reportar(
            Guid.CreateVersion7(),
            new DateOnly(2026, 11, 26),
            5,
            sesionComiteId: sesionComiteId,
            requiereAprobacionComite: true);
        Assert.True(conComite.EsExito);
        Assert.Equal(sesionComiteId, conComite.Valor.SesionComiteId);
    }
}
