using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.RegulacionYLimites;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-41")]
public sealed class SocioPruebas
{
    private static readonly DateOnly FechaIngreso = new(2026, 11, 26);
    private static readonly DateOnly ProximaRevision = new(2027, 11, 26);

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-1")]
    [Trait("Criterio", "SCRUM-41/CA-3")]
    public void Admitir_PersonaNaturalConVinculoCompatible_CreaSocioActivoConHistorialYVerificacion()
    {
        var persona = CrearPersona("N", "0901020305");
        var vinculo = CrearVinculo(TipoEntidadInstitucion.Ahorro, TipoVinculoComun.Gremio);
        var solicitud = CrearFormulario();
        var evidencia = CrearEvidencia();
        var dignatarioId = Guid.CreateVersion7();
        var resolucionId = Guid.CreateVersion7();

        var numero = Socio.FormatearNumeroSocio(1);
        Assert.True(numero.EsExito);
        Assert.Equal("SOC-000001", numero.Valor);

        var resultado = Socio.Admitir(
            Guid.CreateVersion7(),
            persona,
            numero.Valor,
            FechaIngreso,
            FechaIngreso.AddDays(-2),
            ProximaRevision,
            TipoEntidadInstitucion.Ahorro,
            vinculo,
            solicitud,
            evidencia,
            "Carnet del gremio vigente",
            dignatarioId,
            resolucionId);

        Assert.True(resultado.EsExito, resultado.EsFallo ? resultado.Error.Mensaje : string.Empty);
        var socio = resultado.Valor;
        Assert.Equal(persona.PersonaId, socio.PersonaId);
        Assert.Equal("SOC-000001", socio.NumeroSocio);
        Assert.Equal(EstadoSocio.Activo, socio.Estado);
        Assert.Equal("ACTIVO", socio.EstadoComoTexto());
        Assert.Equal(FechaIngreso, socio.FechaIngreso);
        Assert.Null(socio.FechaSalida);
        Assert.False(socio.EsFundador);

        var verif = Assert.Single(socio.VerificacionVinculos);
        Assert.Equal(vinculo.VinculoId, verif.VinculoId);
        Assert.Equal(evidencia.ArchivoId, verif.ArchivoId);
        Assert.Equal(dignatarioId, verif.CertificadoPor);
        Assert.Contains($"solicitud_archivo_id={solicitud.ArchivoId:D}", verif.Evidencia, StringComparison.Ordinal);
        Assert.Equal(FechaIngreso, verif.Fecha);
        Assert.Equal(ProximaRevision, verif.ProximaRevision);

        var hist = Assert.Single(socio.HistorialEstados);
        Assert.Equal(EstadoSocio.Activo, hist.EstadoAnterior);
        Assert.Equal(EstadoSocio.Activo, hist.EstadoNuevo);
        Assert.Equal(CausaCambioEstadoSocio.Admision, hist.Causa);
        Assert.Equal(FechaIngreso.AddDays(-2), hist.FechaSolicitud);
        Assert.Equal(FechaIngreso, hist.FechaEfecto);
        Assert.Equal(resolucionId, hist.ResolucionId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-4")]
    public void Admitir_PersonaJuridica_RechazaConEPer001SinExcepcion()
    {
        var juridica = CrearPersona("J", "0991234567001");
        var vinculo = CrearVinculo(TipoEntidadInstitucion.Comunal, TipoVinculoComun.Geografico);

        var resultado = Socio.Admitir(
            Guid.CreateVersion7(),
            juridica,
            "SOC-000001",
            FechaIngreso,
            FechaIngreso,
            ProximaRevision,
            TipoEntidadInstitucion.Comunal,
            vinculo,
            CrearFormulario(),
            CrearEvidencia(),
            "Evidencia",
            Guid.CreateVersion7(),
            Guid.CreateVersion7());

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Per001, resultado.Error.Codigo);
    }

    [Theory]
    [InlineData(TipoEntidadInstitucion.Comunal, TipoVinculoComun.Gremio)]
    [InlineData(TipoEntidadInstitucion.Ahorro, TipoVinculoComun.Geografico)]
    [Trait("Criterio", "SCRUM-41/CA-3")]
    public void Admitir_VinculoIncompatibleConTipoEntidad_RechazaConEReg002(
        TipoEntidadInstitucion tipoEntidad,
        TipoVinculoComun tipoVinculoIncompat)
    {
        var persona = CrearPersona("N", "0901020305");
        var vinculo = VinculoComun.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            tipoVinculoIncompat,
            "Referencia",
            "Acta 01",
            new DateOnly(2026, 1, 1),
            null);

        var resultado = Socio.Admitir(
            Guid.CreateVersion7(),
            persona,
            "SOC-000001",
            FechaIngreso,
            FechaIngreso,
            ProximaRevision,
            tipoEntidad,
            vinculo,
            CrearFormulario(),
            CrearEvidencia(),
            null,
            Guid.CreateVersion7(),
            Guid.CreateVersion7());

        Assert.True(resultado.EsFallo);
        Assert.Equal(CodigosError.Reg002, resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-3")]
    public void Admitir_VinculoNoVigenteEnFechaIngreso_RechazaConErrorFuncional()
    {
        var persona = CrearPersona("N", "0901020305");
        var vinculoCerrado = VinculoComun.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            TipoVinculoComun.Barrial,
            "Barrio Norte",
            "Estatuto",
            new DateOnly(2025, 1, 1),
            new DateOnly(2026, 10, 31));

        var resultado = Socio.Admitir(
            Guid.CreateVersion7(),
            persona,
            "SOC-000001",
            FechaIngreso,
            FechaIngreso,
            ProximaRevision,
            TipoEntidadInstitucion.Ahorro,
            vinculoCerrado,
            CrearFormulario(),
            CrearEvidencia(),
            "Planilla de luz",
            Guid.CreateVersion7(),
            Guid.CreateVersion7());

        Assert.True(resultado.EsFallo);
        Assert.Equal("E-PER-VINCULO-NO-VIGENTE", resultado.Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-41/CA-1")]
    public void Admitir_RespaldosOTipoDocumentalOResolucionOFirmasInvalidas_RechazaConCodigo()
    {
        var persona = CrearPersona("N", "0901020305");
        var vinculo = CrearVinculo(TipoEntidadInstitucion.Comunal, TipoVinculoComun.Geografico);
        var form = CrearFormulario();
        var ev = CrearEvidencia();
        var dignatario = Guid.CreateVersion7();
        var resolucion = Guid.CreateVersion7();

        Assert.Equal("E-PER-SOLICITUD-REQUERIDA", Socio.Admitir(
            Guid.CreateVersion7(), persona, "SOC-000001", FechaIngreso, FechaIngreso, ProximaRevision,
            TipoEntidadInstitucion.Comunal, vinculo, ev, ev, null, dignatario, resolucion).Error.Codigo);

        Assert.Equal("E-PER-EVIDENCIA-REQUERIDA", Socio.Admitir(
            Guid.CreateVersion7(), persona, "SOC-000001", FechaIngreso, FechaIngreso, ProximaRevision,
            TipoEntidadInstitucion.Comunal, vinculo, form, form, null, dignatario, resolucion).Error.Codigo);

        Assert.Equal("E-PER-RESOLUCION-REQUERIDA", Socio.Admitir(
            Guid.CreateVersion7(), persona, "SOC-000001", FechaIngreso, FechaIngreso, ProximaRevision,
            TipoEntidadInstitucion.Comunal, vinculo, form, ev, null, dignatario, Guid.Empty).Error.Codigo);

        Assert.Equal("E-PER-DIGNATARIO-CERTIFICADOR", Socio.Admitir(
            Guid.CreateVersion7(), persona, "SOC-000001", FechaIngreso, FechaIngreso, ProximaRevision,
            TipoEntidadInstitucion.Comunal, vinculo, form, ev, null, Guid.Empty, resolucion).Error.Codigo);

        Assert.Equal("E-PER-FECHA-SOLICITUD", Socio.Admitir(
            Guid.CreateVersion7(), persona, "SOC-000001", FechaIngreso, FechaIngreso.AddDays(1), ProximaRevision,
            TipoEntidadInstitucion.Comunal, vinculo, form, ev, null, dignatario, resolucion).Error.Codigo);

        Assert.Equal("E-PER-VINCULO-REVISION", Socio.Admitir(
            Guid.CreateVersion7(), persona, "SOC-000001", FechaIngreso, FechaIngreso, FechaIngreso.AddDays(-1),
            TipoEntidadInstitucion.Comunal, vinculo, form, ev, null, dignatario, resolucion).Error.Codigo);

        Assert.Equal("E-PER-NUMERO-SOCIO", Socio.FormatearNumeroSocio(0).Error.Codigo);
    }

    private static Persona CrearPersona(string tipoPersona, string identificacion) =>
        Persona.Reconstruir(
            Guid.CreateVersion7(),
            tipoPersona,
            tipoPersona == "N" ? "C" : "R",
            identificacion,
            tipoPersona == "N" ? "María José" : "Empresa",
            tipoPersona == "N" ? "Paredes León" : null,
            tipoPersona == "J" ? "Empresa S.A." : null,
            new DateOnly(1992, 4, 15),
            tipoPersona == "N" ? "F" : "NA",
            tipoPersona == "N" ? "SOLTERO" : "NO_APLICA",
            "ECU",
            "ECU",
            "SUPERIOR",
            "EMPLEADO",
            "SERVICIOS",
            Dinero.DeCentavos(120000),
            null,
            null,
            enRegistroEmprendimiento: false,
            esPep: false,
            DateTimeOffset.UtcNow,
            [],
            [],
            [],
            []);

    private static VinculoComun CrearVinculo(TipoEntidadInstitucion tipoEntidad, TipoVinculoComun tipoVinculo) =>
        VinculoComun.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            tipoEntidad,
            tipoVinculo,
            "Referencia de prueba",
            "Estatuto aprobado",
            new DateOnly(2026, 1, 1)).Valor;

    private static ArchivoDigital CrearFormulario()
    {
        var bytes = "%PDF-1.4\nSolicitud firmada.\n"u8.ToArray();
        return ArchivoDigital.RegistrarDocumento(
            Guid.CreateVersion7(),
            "solicitud-ingreso.pdf",
            TipoDocumental.Formulario,
            ClasificacionArchivo.Confidencial,
            bytes,
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;
    }

    private static ArchivoDigital CrearEvidencia()
    {
        var bytes = "%PDF-1.4\nEvidencia vinculo comun.\n"u8.ToArray();
        return ArchivoDigital.RegistrarEvidencia(
            Guid.CreateVersion7(),
            "evidencia-vinculo.pdf",
            ClasificacionArchivo.Confidencial,
            bytes,
            DateTimeOffset.UtcNow,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;
    }
}
