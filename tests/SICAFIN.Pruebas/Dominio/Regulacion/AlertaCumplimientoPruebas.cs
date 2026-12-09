using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Regulacion;

namespace SICAFIN.Pruebas.Dominio.RegulacionYLimites;

[Trait("Historia", "SCRUM-145")]
public sealed class AlertaCumplimientoPruebas
{
    private static readonly DateTimeOffset FechaUtc = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-1")]
    public void GestionarYCerrar_CuandoIncumplimientoSeCorrige_TransicionaAbiertaEnGestionACerrada()
    {
        var abiertaRes = AlertaCumplimiento.CrearAbierta(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            FechaUtc,
            Guid.CreateVersion7());
        Assert.True(abiertaRes.EsExito);
        Assert.Equal(AlertaCumplimiento.EstadoAbierta, abiertaRes.Valor.EstadoComoTexto());

        var nuevoResponsableId = Guid.CreateVersion7();
        var evidenciaId = Guid.CreateVersion7();
        var gestionRes = abiertaRes.Valor.Gestionar(
            nuevoResponsableId,
            "  Ajuste de encaje de caja ejecutado conforme circular.  ",
            esActorHumano: true,
            evidenciaArchivoId: evidenciaId);
        Assert.True(gestionRes.EsExito);
        Assert.Equal(EstadoAlertaCumplimiento.EnGestion, gestionRes.Valor.Estado);
        Assert.Equal(nuevoResponsableId, gestionRes.Valor.ResponsableId);
        Assert.Equal("Ajuste de encaje de caja ejecutado conforme circular.", gestionRes.Valor.Justificacion);
        Assert.Equal(evidenciaId, gestionRes.Valor.EvidenciaArchivoId);

        var cierreRes = gestionRes.Valor.Cerrar(
            "Incumplimiento subsanado y verificado en cierre siguiente.",
            incumplimientoPersiste: false,
            esActorHumano: true);
        Assert.True(cierreRes.EsExito);
        Assert.Equal(EstadoAlertaCumplimiento.Cerrada, cierreRes.Valor.Estado);
        Assert.Equal(evidenciaId, cierreRes.Valor.EvidenciaArchivoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-2")]
    public void Cerrar_CuandoIncumplimientoPersiste_MantieneAlertaEnGestion()
    {
        var alerta = AlertaCumplimiento.Rehidratar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            FechaUtc,
            EstadoAlertaCumplimiento.EnGestion,
            Guid.CreateVersion7(),
            "Acción correctiva en curso.");

        var cierreRes = alerta.Cerrar(
            "Revisión de cierre mantiene incumplimiento.",
            incumplimientoPersiste: true,
            esActorHumano: true);

        Assert.True(cierreRes.EsExito);
        Assert.Equal(EstadoAlertaCumplimiento.EnGestion, cierreRes.Valor.Estado);
        Assert.Equal(AlertaCumplimiento.EstadoEnGestion, cierreRes.Valor.EstadoComoTexto());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-145/CA-1")]
    public void GestionarYCerrar_SinActorHumanoOEstadoInvalido_RechazaConErrorFuncional()
    {
        var abierta = AlertaCumplimiento.CrearAbierta(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            FechaUtc,
            Guid.CreateVersion7()).Valor;

        var cierreDirecto = abierta.Cerrar("Intento de cierre sin gestión.", incumplimientoPersiste: false);
        Assert.True(cierreDirecto.EsFallo);
        Assert.Equal(AlertaCumplimiento.CodigoErrorEstado, cierreDirecto.Error.Codigo);

        var gestionAutomatica = abierta.Gestionar(
            Guid.CreateVersion7(),
            "Acción automática",
            esActorHumano: false);
        Assert.True(gestionAutomatica.EsFallo);
        Assert.Equal(AlertaCumplimiento.CodigoErrorDecisionHumana, gestionAutomatica.Error.Codigo);

        var sinJustificacion = abierta.Gestionar(Guid.CreateVersion7(), "   ");
        Assert.True(sinJustificacion.EsFallo);
        Assert.Equal(AlertaCumplimiento.CodigoErrorJustificacion, sinJustificacion.Error.Codigo);

        var cerrada = AlertaCumplimiento.Rehidratar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            FechaUtc,
            EstadoAlertaCumplimiento.Cerrada,
            Guid.CreateVersion7(),
            "Cerrada previamente.");
        var gestionCerrada = cerrada.Gestionar(Guid.CreateVersion7(), "Nueva acción");
        Assert.True(gestionCerrada.EsFallo);
        Assert.Equal(AlertaCumplimiento.CodigoErrorEstado, gestionCerrada.Error.Codigo);
    }
}
