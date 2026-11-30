using SICAFIN.Dominio.Comun;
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

    [Fact]
    [Trait("Historia", "SCRUM-39")]
    [Trait("Criterio", "SCRUM-39/CA-3")]
    public void ValidarIdentificacion_CedulaYRucModulo10Y11_AceptaValidosYRechazaInvalidosConMensajeExacto()
    {
        Assert.True(Persona.EsCedulaEcuatorianaValida("0102030418"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("0102030412"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("2502030418"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("0160000010"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("1190001233"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("1760001551"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("0160000001"));
        Assert.False(Persona.EsCedulaEcuatorianaValida("123456789"));

        foreach (var cedulaNoMod10 in new[] { "0102030412", "1190001233", "1760001551", "0160000001" })
        {
            var res = Persona.ValidarIdentificacion("C", cedulaNoMod10);
            Assert.True(res.EsFallo);
            Assert.Equal("Cédula inválida — verifique el número", res.Error.Mensaje);
        }

        var rucInvalido = Persona.ValidarIdentificacion("R", "0102030418000");
        Assert.True(rucInvalido.EsFallo);
        Assert.Equal("Cédula inválida — verifique el número", rucInvalido.Error.Mensaje);

        var rucDigitoInvalido = Persona.ValidarIdentificacion("R", "0102030412001");
        Assert.True(rucDigitoInvalido.EsFallo);
        Assert.Equal("Cédula inválida — verifique el número", rucDigitoInvalido.Error.Mensaje);

        var rucValido = Persona.ValidarIdentificacion("R", "0102030418001");
        Assert.True(rucValido.EsExito);

        var pasaporteValido = Persona.ValidarIdentificacion("P", "AB-90812");
        Assert.True(pasaporteValido.EsExito);
        Assert.True(Persona.ValidarIdentificacion("F", "R1").EsFallo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-39")]
    [Trait("Criterio", "SCRUM-39/CA-1")]
    public void PersonaCrear_DireccionesContactosYRelaciones_ValidaInvariantesYSolapes()
    {
        var fechaRegistro = new DateTimeOffset(2026, 11, 29, 20, 0, 0, TimeSpan.Zero);
        var personaRes = Persona.Crear(
            Guid.CreateVersion7(),
            "N",
            "C",
            "0102030418",
            "María José",
            "Cárdenas",
            null,
            new DateOnly(1992, 4, 15),
            "F",
            "SOLTERO",
            "ECU",
            "ECU",
            "SUPERIOR",
            "EMPLEADO",
            "SERVICIOS",
            Dinero.DeDolares(950.50m),
            "Remuneración mensual",
            "0102030418001",
            enRegistroEmprendimiento: false,
            esPep: false,
            fechaRegistro);
        Assert.True(personaRes.EsExito, personaRes.EsFallo ? personaRes.Error.Mensaje : string.Empty);

        var persona = personaRes.Valor;
        var dir1 = persona.AgregarDireccion(
            Guid.CreateVersion7(),
            "010150",
            "DOMICILIO",
            "Av. Solano 12-40",
            "Frente al parque",
            new DateOnly(2026, 1, 1));
        Assert.True(dir1.EsExito);

        var dirSolape = persona.AgregarDireccion(
            Guid.CreateVersion7(),
            "010150",
            "DOMICILIO",
            "Calle Larga 100",
            null,
            new DateOnly(2026, 6, 1));
        Assert.True(dirSolape.EsFallo);
        Assert.Equal(CodigosError.Dat006, dirSolape.Error.Codigo);

        Assert.True(dir1.Valor.CerrarVigencia(new DateOnly(2026, 5, 31)).EsExito);
        var segundoCierreDir = dir1.Valor.CerrarVigencia(new DateOnly(2026, 6, 30));
        Assert.True(segundoCierreDir.EsFallo);
        Assert.Equal(CodigosError.Dat004, segundoCierreDir.Error.Codigo);

        var contacto = persona.AgregarContacto(Guid.CreateVersion7(), "CELULAR", "0991234567", principal: true);
        Assert.True(contacto.EsExito);

        var otraPersonaId = Guid.CreateVersion7();
        var tipoRelacionId = Guid.CreateVersion7();
        var autoRel = persona.RelacionarCon(
            Guid.CreateVersion7(),
            persona.PersonaId,
            tipoRelacionId,
            grado: 1,
            porcentajeMillonesimas: null,
            new DateOnly(2026, 1, 1));
        Assert.True(autoRel.EsFallo);

        var rel1 = persona.RelacionarCon(
            Guid.CreateVersion7(),
            otraPersonaId,
            tipoRelacionId,
            grado: 1,
            porcentajeMillonesimas: null,
            new DateOnly(2026, 1, 1));
        Assert.True(rel1.EsExito);

        var relSolape = persona.RelacionarCon(
            Guid.CreateVersion7(),
            otraPersonaId,
            tipoRelacionId,
            grado: 1,
            porcentajeMillonesimas: null,
            new DateOnly(2026, 3, 1));
        Assert.True(relSolape.EsFallo);
        Assert.Equal(CodigosError.Dat006, relSolape.Error.Codigo);

        Assert.True(rel1.Valor.CerrarVigencia(new DateOnly(2026, 4, 1)).EsExito);
        var segundoCierreRel = rel1.Valor.CerrarVigencia(new DateOnly(2026, 4, 2));
        Assert.True(segundoCierreRel.EsFallo);
        Assert.Equal(CodigosError.Dat004, segundoCierreRel.Error.Codigo);

        // Correo mal formado en ContactoPersona
        foreach (var correoInvalido in new[] { "@", "a@", "a@@b", "a@b\tc", "sin-dominio@nodo" })
        {
            Assert.True(persona.AgregarContacto(Guid.CreateVersion7(), "EMAIL", correoInvalido, false).EsFallo);
        }

        // Longitudes cruzadas (>200) y RucPersonaNatural restringido a natural con tercer dígito 0..5
        var razonLargaEnNatural = Persona.Crear(
            Guid.CreateVersion7(), "N", "C", "0102030418", "Ana", "Gómez", new string('A', 201),
            new DateOnly(1990, 1, 1), "F", "SOLTERO", "ECU", "ECU", "SUPERIOR", "EMPLEADO", "SERVICIOS",
            Dinero.DeDolares(500m), null, null, false, null, fechaRegistro);
        Assert.True(razonLargaEnNatural.EsFallo);

        var apellidosLargosEnJuridica = Persona.Crear(
            Guid.CreateVersion7(), "J", "R", "1790016919001", "Empresa Demo", new string('B', 201), "Empresa Demo S.A.",
            new DateOnly(2015, 1, 1), "NO_APLICA", "NO_APLICA", "ECU", "ECU", "NO_APLICA", "COMERCIO", "COMERCIO",
            Dinero.DeDolares(2000m), null, null, false, null, fechaRegistro);
        Assert.True(apellidosLargosEnJuridica.EsFallo);

        var rucSociedadComoNatural = Persona.Crear(
            Guid.CreateVersion7(), "N", "C", "0102030418", "Ana", "Gómez", null,
            new DateOnly(1990, 1, 1), "F", "SOLTERO", "ECU", "ECU", "SUPERIOR", "EMPLEADO", "SERVICIOS",
            Dinero.DeDolares(500m), null, "1790016919001", false, null, fechaRegistro);
        Assert.True(rucSociedadComoNatural.EsFallo);

        var rucNaturalEnJuridica = Persona.Crear(
            Guid.CreateVersion7(), "J", "R", "1790016919001", "Empresa Demo", null, "Empresa Demo S.A.",
            new DateOnly(2015, 1, 1), "NO_APLICA", "NO_APLICA", "ECU", "ECU", "NO_APLICA", "COMERCIO", "COMERCIO",
            Dinero.DeDolares(2000m), null, "0102030418001", false, null, fechaRegistro);
        Assert.True(rucNaturalEnJuridica.EsFallo);

        var contactoExistenteId = contacto.Valor.ContactoId;
        var contactoCorregido = persona.ActualizarContacto(contactoExistenteId, "CELULAR", "0987654321", principal: true);
        Assert.True(contactoCorregido.EsExito);
        Assert.Single(persona.Contactos);
        Assert.Equal("0987654321", persona.Contactos[0].Valor);

        var contactoAjeno = persona.ActualizarContacto(Guid.CreateVersion7(), "EMAIL", "ajeno@ejemplo.ec", false);
        Assert.True(contactoAjeno.EsFallo);
        Assert.Equal("E-PER-CONTACTO-NO-ENCONTRADO", contactoAjeno.Error.Codigo);
    }
}
