using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Identidad;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-40")]
public sealed class ConsentimientoDatosPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void CrearOtorgamiento_DatosValidos_RetornaConsentimientoVigenteConRespaldo()
    {
        var consentimientoId = Guid.CreateVersion7();
        var personaId = Guid.CreateVersion7();
        var archivoId = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 11, 27, 9, 30, 0, TimeSpan.FromHours(-5));

        var resultado = ConsentimientoDatos.CrearOtorgamiento(
            consentimientoId,
            personaId,
            "  Evaluación crediticia y ahorro  ",
            fecha,
            archivoId);

        Assert.True(resultado.EsExito);
        Assert.Equal(consentimientoId, resultado.Valor.ConsentimientoId);
        Assert.Equal(personaId, resultado.Valor.PersonaId);
        Assert.Equal("Evaluación crediticia y ahorro", resultado.Valor.Finalidad);
        Assert.True(resultado.Valor.Otorgado);
        Assert.Equal(archivoId, resultado.Valor.ArchivoId);
        Assert.Equal(TimeSpan.Zero, resultado.Valor.FechaUtc.Offset);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void CrearOtorgamiento_SinRespaldoOFinalidadInvalida_RechazaConErrorFuncional()
    {
        var ahora = DateTimeOffset.UtcNow;
        var personaId = Guid.CreateVersion7();
        var archivoId = Guid.CreateVersion7();

        Assert.Equal(
            "E-CMP-RESPALDO-REQUERIDO",
            ConsentimientoDatos.CrearOtorgamiento(Guid.CreateVersion7(), personaId, "Ahorro", ahora, Guid.Empty).Error.Codigo);
        Assert.Equal(
            "E-PER-FINALIDAD-INVALIDA",
            ConsentimientoDatos.CrearOtorgamiento(Guid.CreateVersion7(), personaId, "   ", ahora, archivoId).Error.Codigo);
        Assert.Equal(
            "E-PER-FINALIDAD-INVALIDA",
            ConsentimientoDatos.CrearOtorgamiento(Guid.CreateVersion7(), personaId, new string('f', 2001), ahora, archivoId).Error.Codigo);
        Assert.Equal(
            "E-PER-PERSONA-REQUERIDA",
            ConsentimientoDatos.CrearOtorgamiento(Guid.CreateVersion7(), Guid.Empty, "Ahorro", ahora, archivoId).Error.Codigo);
        Assert.Equal(
            "E-PER-CONSENTIMIENTO-ID",
            ConsentimientoDatos.CrearOtorgamiento(Guid.Empty, personaId, "Ahorro", ahora, archivoId).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-2")]
    public void CrearRevocatoria_ConOSinRespaldo_CreaRegistroNoOtorgadoYRechazaArchivoVacioExplicito()
    {
        var ahora = DateTimeOffset.UtcNow;
        var personaId = Guid.CreateVersion7();

        var sinRespaldo = ConsentimientoDatos.CrearRevocatoria(Guid.CreateVersion7(), personaId, "Notificaciones comerciales", ahora);
        Assert.True(sinRespaldo.EsExito);
        Assert.False(sinRespaldo.Valor.Otorgado);
        Assert.Null(sinRespaldo.Valor.ArchivoId);

        var archivoId = Guid.CreateVersion7();
        var conRespaldo = ConsentimientoDatos.CrearRevocatoria(Guid.CreateVersion7(), personaId, "Notificaciones comerciales", ahora, archivoId);
        Assert.True(conRespaldo.EsExito);
        Assert.False(conRespaldo.Valor.Otorgado);
        Assert.Equal(archivoId, conRespaldo.Valor.ArchivoId);

        var archivoVacioExplicito = ConsentimientoDatos.CrearRevocatoria(Guid.CreateVersion7(), personaId, "Notificaciones comerciales", ahora, Guid.Empty);
        Assert.True(archivoVacioExplicito.EsFallo);
        Assert.Equal("E-CMP-ARCHIVO-ID", archivoVacioExplicito.Error.Codigo);
    }
}
