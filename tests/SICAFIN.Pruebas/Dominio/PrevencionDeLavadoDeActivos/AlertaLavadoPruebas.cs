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
}
