using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProteccionDatos;

namespace SICAFIN.Pruebas.Dominio.ProteccionDatos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-110")]
public sealed class SolicitudDerechoDatosPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-2")]
    public void CalcularFechaLimite_DiasTermino_ExcluyeFinesDeSemanaYFeriados()
    {
        // Viernes 2026-12-04 + 3 días término con feriado el lunes 2026-12-07 -> jueves 2026-12-10.
        var recepcion = new DateOnly(2026, 12, 4);
        var feriados = new[] { new DateOnly(2026, 12, 7) };

        var limite = SolicitudDerechoDatos.CalcularFechaLimite(recepcion, 3, "DIAS_TERMINO", feriados);

        Assert.True(limite.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 10), limite.Valor);
        Assert.Equal("PLAZO_SUSPENSION_DATOS", SolicitudDerechoDatos.ObtenerCodigoParametroPlazo(DerechoTitular.Suspension));
        Assert.Equal("PLAZO_DERECHOS_TITULAR", SolicitudDerechoDatos.ObtenerCodigoParametroPlazo(DerechoTitular.Acceso));
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-2")]
    public void CalcularFechaLimite_DiasCalendario_SumaDiasExactos()
    {
        var recepcion = new DateOnly(2026, 12, 6);

        var limite = SolicitudDerechoDatos.CalcularFechaLimite(recepcion, 15, "DIAS");

        Assert.True(limite.EsExito);
        Assert.Equal(new DateOnly(2026, 12, 21), limite.Valor);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-3")]
    public void Responder_EliminacionConConservacionActiva_ExigeSustentoYProhibeAtendida()
    {
        var recibida = new DateTimeOffset(2026, 12, 6, 14, 0, 0, TimeSpan.Zero);
        var solicitud = SolicitudDerechoDatos.Registrar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DerechoTitular.Eliminacion,
            recibida,
            new DateOnly(2026, 12, 21)).Valor;

        var sinSustento = solicitud.Responder(
            recibida.AddHours(1),
            ResultadoSolicitudDerecho.Negada,
            "No procede borrado físico",
            subsisteConservacionLegal: true,
            sustentoConservacion: null);

        Assert.True(sinSustento.EsFallo);
        Assert.Equal("E-AUD-SUSTENTO-CONSERVACION-REQUERIDO", sinSustento.Error.Codigo);

        var atendidaConConservacion = solicitud.Responder(
            recibida.AddHours(1),
            ResultadoSolicitudDerecho.Atendida,
            "Intento de eliminación",
            subsisteConservacionLegal: true,
            sustentoConservacion: "RGLOPDP Art. 9 y SEPS-2025-0174 Art. 53");

        Assert.True(atendidaConConservacion.EsFallo);
        Assert.Equal("E-AUD-CONSERVACION-DOCUMENTAL", atendidaConConservacion.Error.Codigo);

        var negadaMotivada = solicitud.Responder(
            recibida.AddHours(1),
            ResultadoSolicitudDerecho.Negada,
            "Se niega eliminación física por conservación documental vigente.",
            subsisteConservacionLegal: true,
            sustentoConservacion: "RGLOPDP Art. 9 (10 años físico / 15 años digital)");

        Assert.True(negadaMotivada.EsExito);
        Assert.Equal(ResultadoSolicitudDerecho.Negada, solicitud.Resultado);
        Assert.True(solicitud.EstaRespondida);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-110/CA-6")]
    public void ValidarPortabilidad_VerificaAcreditacionAutomatizacionYExcepciones()
    {
        var recibida = new DateTimeOffset(2026, 12, 6, 14, 0, 0, TimeSpan.Zero);
        var solicitud = SolicitudDerechoDatos.Registrar(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            DerechoTitular.Portabilidad,
            recibida,
            new DateOnly(2026, 12, 21)).Valor;

        var pendiente = solicitud.ValidarPortabilidad(true, true, false);
        Assert.True(pendiente.EsFallo);
        Assert.Equal("E-AUD-PORTABILIDAD-NO-ATENDIDA", pendiente.Error.Codigo);

        var respuesta = solicitud.Responder(recibida.AddHours(1), ResultadoSolicitudDerecho.Atendida,
            "Solicitud de portabilidad atendida.", subsisteConservacionLegal: false);
        Assert.True(respuesta.EsExito);

        var sinAcreditar = solicitud.ValidarPortabilidad(false, true, false);
        Assert.True(sinAcreditar.EsFallo);
        Assert.Equal("E-AUD-SOLICITANTE-NO-ACREDITADO", sinAcreditar.Error.Codigo);

        var noAutomatizado = solicitud.ValidarPortabilidad(true, false, false);
        Assert.True(noAutomatizado.EsFallo);
        Assert.Equal("E-AUD-PORTABILIDAD-NO-AUTOMATIZADA", noAutomatizado.Error.Codigo);

        var conExcepcion = solicitud.ValidarPortabilidad(true, true, true, "Obligación contractual vigente");
        Assert.True(conExcepcion.EsFallo);
        Assert.Equal("E-AUD-PORTABILIDAD-EXCEPCION-LEGAL", conExcepcion.Error.Codigo);

        var valida = solicitud.ValidarPortabilidad(true, true, false);
        Assert.True(valida.EsExito);
    }
}
