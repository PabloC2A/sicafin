using SICAFIN.Dominio.PersonasSociosYOrganos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-40")]
public sealed class PersonaPruebas
{
    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-1")]
    public void OtorgarConsentimiento_NuevaFinalidad_HabilitaVigenciaYRechazaDuplicadoActivo()
    {
        var persona = CrearPersona();
        var archivoId = Guid.CreateVersion7();
        var fecha = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

        var primero = persona.OtorgarConsentimiento(
            Guid.CreateVersion7(),
            "Apertura de cuenta de ahorros",
            fecha,
            archivoId);

        Assert.True(primero.EsExito);
        Assert.True(primero.Valor.Otorgado);
        Assert.True(persona.TieneConsentimientoVigente("  apertura de cuenta de ahorros "));
        Assert.Single(persona.Consentimientos);

        var duplicado = persona.OtorgarConsentimiento(
            Guid.CreateVersion7(),
            "apertura de cuenta de ahorros",
            fecha.AddMinutes(5),
            Guid.CreateVersion7());

        Assert.True(duplicado.EsFallo);
        Assert.Equal("E-PER-CONSENTIMIENTO-VIGENTE", duplicado.Error.Codigo);
        Assert.Single(persona.Consentimientos);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-2")]
    public void RevocarConsentimiento_FinalidadVigente_ConservaHistorialSinBorrarYPermiteReotorgarLuego()
    {
        var persona = CrearPersona();
        var fechaBase = new DateTimeOffset(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

        var otorgamiento = persona.OtorgarConsentimiento(
            Guid.CreateVersion7(),
            "Análisis crediticio",
            fechaBase,
            Guid.CreateVersion7());
        Assert.True(otorgamiento.EsExito);

        var revocatoria = persona.RevocarConsentimiento(
            Guid.CreateVersion7(),
            "Análisis crediticio",
            fechaBase.AddHours(1));

        Assert.True(revocatoria.EsExito);
        Assert.False(revocatoria.Valor.Otorgado);
        Assert.False(persona.TieneConsentimientoVigente("Análisis crediticio"));
        // El otorgamiento original permanece intacto en el historial inmutable (CA-2 / E-DAT-001).
        Assert.Equal(2, persona.Consentimientos.Count);
        Assert.True(persona.Consentimientos[0].Otorgado);
        Assert.False(persona.Consentimientos[1].Otorgado);

        // No puede revocarse nuevamente si ya está revocado.
        var segundaRevocatoria = persona.RevocarConsentimiento(
            Guid.CreateVersion7(),
            "Análisis crediticio",
            fechaBase.AddHours(2));
        Assert.True(segundaRevocatoria.EsFallo);
        Assert.Equal("E-PER-SIN-CONSENTIMIENTO", segundaRevocatoria.Error.Codigo);

        // Tras revocar, el titular puede volver a otorgar consentimiento posteriormente.
        var reotorgamiento = persona.OtorgarConsentimiento(
            Guid.CreateVersion7(),
            "Análisis crediticio",
            fechaBase.AddHours(3),
            Guid.CreateVersion7());
        Assert.True(reotorgamiento.EsExito);
        Assert.True(persona.TieneConsentimientoVigente("Análisis crediticio"));
        Assert.Equal(3, persona.Consentimientos.Count);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-40/CA-2")]
    public void RevocarConsentimiento_SinConsentimientoVigenteOFinalidadVacia_RechazaConErrorFuncional()
    {
        var persona = CrearPersona();
        var ahora = DateTimeOffset.UtcNow;

        Assert.Equal(
            "E-PER-FINALIDAD-INVALIDA",
            persona.RevocarConsentimiento(Guid.CreateVersion7(), "   ", ahora).Error.Codigo);
        Assert.Equal(
            "E-PER-SIN-CONSENTIMIENTO",
            persona.RevocarConsentimiento(Guid.CreateVersion7(), "Marketing", ahora).Error.Codigo);
    }

    private static Persona CrearPersona() =>
        Persona.Reconstruir(
            Guid.CreateVersion7(),
            "N",
            "C",
            "0102030411",
            "María",
            "Cárdenas",
            razonSocial: null);
}
