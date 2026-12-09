using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Pruebas.Dominio.SeguridadAuditoriaYDatosPersonales;

[Trait("Categoria", "Unidad")]
[Trait("Historia", "SCRUM-111")]
public sealed class IncidenteSeguridadPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-1")]
    public void RegistrarYNotificarSeparado_IncidenteConDatosPersonales_RegistraLosCuatroDestinatariosYEncargado()
    {
        var detectado = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
        var conocimiento = new DateTimeOffset(2026, 12, 4, 11, 0, 0, TimeSpan.Zero);
        var res = IncidenteSeguridad.Registrar(
            Guid.CreateVersion7(),
            detectado,
            conocimiento,
            TipoIncidenteSeguridad.Fuga,
            afectaDatosPersonales: true,
            titularesAfectados: 18,
            medidas: "Revocación de credenciales y aislamiento de respaldo.");

        Assert.True(res.EsExito);
        var incidente = res.Valor;

        Assert.True(incidente.RegistrarNotificacionEncargado(conocimiento).EsExito);
        Assert.True(incidente.NotificarAutoridad(conocimiento.AddHours(4)).EsExito);
        Assert.True(incidente.NotificarSeps(conocimiento.AddHours(5)).EsExito);
        Assert.True(incidente.NotificarCsirt(conocimiento.AddHours(6)).EsExito);
        Assert.True(incidente.NotificarTitulares(conocimiento.AddHours(7)).EsExito);
        Assert.True(incidente.CerrarConMedidasCorrectivas("Rotación de llaves y parche aplicado.").EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-2")]
    public void CalcularFechaLimite_DiasTerminoExcluyeFinesDeSemanaYFeriados()
    {
        var viernes = new DateOnly(2026, 12, 4);
        var feriados = new[] { new DateOnly(2026, 12, 7) };

        var autoridades = IncidenteSeguridad.CalcularFechaLimite(viernes, 5, "DIAS_TERMINO", feriados);
        var titulares = IncidenteSeguridad.CalcularFechaLimite(viernes, 3, "DIAS_TERMINO", feriados);
        var encargado = IncidenteSeguridad.CalcularFechaLimite(viernes, 2, "DIAS_TERMINO", feriados);

        Assert.True(autoridades.EsExito);
        Assert.True(titulares.EsExito);
        Assert.True(encargado.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 14), autoridades.Valor);
        Assert.Equal(new DateOnly(2026, 12, 10), titulares.Valor);
        Assert.Equal(new DateOnly(2026, 12, 9), encargado.Valor);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-111/CA-3")]
    public void MarcarRiesgoImprobable_ExigeJustificacionYPermiteCierreSinNotificaciones()
    {
        var detectado = new DateTimeOffset(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);
        var incidente = IncidenteSeguridad.Registrar(
            Guid.CreateVersion7(),
            detectado,
            detectado,
            TipoIncidenteSeguridad.Perdida,
            afectaDatosPersonales: true,
            titularesAfectados: 5,
            medidas: "Soporte cifrado con AES-256 recuperado sin exposición.").Valor;

        var sinJustificacion = incidente.MarcarRiesgoImprobable("   ");
        Assert.True(sinJustificacion.EsFallo);
        Assert.Equal("E-AUD-JUSTIFICACION-RIESGO-REQUERIDA", sinJustificacion.Error.Codigo);

        var cierreSinExcepcion = incidente.CerrarConMedidasCorrectivas("Cierre");
        Assert.True(cierreSinExcepcion.EsFallo);
        Assert.Equal("E-AUD-NOTIFICACIONES-INCOMPLETAS", cierreSinExcepcion.Error.Codigo);

        var marcado = incidente.MarcarRiesgoImprobable("Medio cifrado íntegro y llave revocada antes de acceso.");
        Assert.True(marcado.EsExito);
        Assert.True(incidente.RiesgoImprobable);
        Assert.True(incidente.CerrarConMedidasCorrectivas("Baja física segura del medio.").EsExito);
    }
}
