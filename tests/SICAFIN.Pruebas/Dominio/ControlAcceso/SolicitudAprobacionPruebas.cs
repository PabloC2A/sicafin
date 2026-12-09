using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Historia", "SCRUM-50")]
public sealed class SolicitudAprobacionPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-1")]
    public void Aprobar_ExigeSegundaPersonaYSoloResuelveUnaVez()
    {
        var solicitante = Guid.CreateVersion7();
        var supervisor = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
        var solicitud = new SolicitudAprobacion(Guid.CreateVersion7(), solicitante, null, "PENDIENTE", fecha, null, Guid.CreateVersion7());
        Assert.Equal("E-AUD-AUTOAPROBACION", solicitud.Aprobar(solicitante, fecha).Error.Codigo);
        var aprobada = solicitud.Aprobar(supervisor, fecha);
        Assert.True(aprobada.EsExito);
        Assert.Equal("APROBADA", aprobada.Valor.Estado);
        Assert.Equal(supervisor, aprobada.Valor.AprobadorId);
        Assert.Equal("E-AUD-011", aprobada.Valor.Aprobar(supervisor, fecha).Error.Codigo);
        Assert.Equal("PENDIENTE", solicitud.Estado);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-50/CA-2")]
    public void Rechazar_ExigeMotivoYConservaResolucionInmutable()
    {
        var fecha = new DateTimeOffset(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);
        var solicitud = new SolicitudAprobacion(Guid.CreateVersion7(), Guid.CreateVersion7(), null, "PENDIENTE", fecha, null, Guid.CreateVersion7());
        var supervisor = Guid.CreateVersion7();
        Assert.Equal("E-AUD-MOTIVO", solicitud.Rechazar(supervisor, fecha, " ").Error.Codigo);
        var rechazo = solicitud.Rechazar(supervisor, fecha, "  Soporte insuficiente.  ");
        Assert.True(rechazo.EsExito);
        Assert.Equal("RECHAZADA", rechazo.Valor.Estado);
        Assert.Equal("Soporte insuficiente.", rechazo.Valor.MotivoRechazo);
        Assert.Equal("E-AUD-011", rechazo.Valor.Aprobar(supervisor, fecha).Error.Codigo);
    }
}
