using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-43")]
public sealed class SesionPruebas
{
    private static readonly DateTimeOffset Inicio = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public void Crear_EvaluaQuorumPrimeraSegundaConvocatoriaYOrganoUnipersonal()
    {
        var organoId = Guid.CreateVersion7();

        var conQuorumPrimera = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            Inicio.AddHours(2),
            sociosHabilitados: 10,
            presentes: 6,
            convocatoriaNumero: 1);
        Assert.True(conQuorumPrimera.EsExito);
        Assert.True(conQuorumPrimera.Valor.Quorum);

        var empateExactoSinQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 5,
            convocatoriaNumero: 1);
        Assert.True(empateExactoSinQuorum.EsExito);
        Assert.False(empateExactoSinQuorum.Valor.Quorum);

        var segundaConvocatoriaConQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Virtual,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 2,
            convocatoriaNumero: 2);
        Assert.True(segundaConvocatoriaConQuorum.EsExito);
        Assert.True(segundaConvocatoriaConQuorum.Valor.Quorum);

        var unipersonalPresente = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: true,
            ClaseSesion.Informativa,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 1,
            presentes: 1,
            convocatoriaNumero: 1);
        Assert.True(unipersonalPresente.EsExito);
        Assert.True(unipersonalPresente.Valor.Quorum);

        var unipersonalAusente = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: true,
            ClaseSesion.Informativa,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 1,
            presentes: 0,
            convocatoriaNumero: 1);
        Assert.True(unipersonalAusente.EsExito);
        Assert.False(unipersonalAusente.Valor.Quorum);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public void Crear_RechazaInvariantesRotas()
    {
        var organoId = Guid.CreateVersion7();

        Assert.Equal("E-GOB-FIN-ANTERIOR-INICIO", Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            Inicio.AddMinutes(-1),
            10,
            6,
            1).Error.Codigo);

        Assert.Equal("E-GOB-PRESENTES-EXCEDEN-HABILITADOS", Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            5,
            6,
            1).Error.Codigo);

        Assert.Equal("E-GOB-ORGANO-UNIPERSONAL", Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: true,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            2,
            1,
            1).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public void Adoptar_ExigeQuorumVotacionMayoritarialYActaFirmada()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);
        var formulario = CrearArchivoDePrueba(TipoDocumental.Formulario);

        var sinQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            10,
            4,
            1).Valor;

        Assert.Equal("E-GOB-SIN-QUORUM", sinQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Se aprueba reforma.",
            4,
            0,
            0,
            false,
            acta).Error.Codigo);

        var conQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            10,
            7,
            1).Valor;

        Assert.Equal("E-GOB-VOTOS-EXCEDEN-PRESENTES", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Se aprueba reforma.",
            6,
            1,
            1,
            false,
            acta).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Empate o rechazo.",
            3,
            3,
            1,
            false,
            acta).Error.Codigo);

        Assert.Equal("E-GOB-ACTA-REQUERIDA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Documento equivocado.",
            6,
            1,
            0,
            false,
            formulario).Error.Codigo);

        var adoptada = conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "  RES-2026-001  ",
            MateriaResolucion.AprobacionEeff,
            "  Aprobación de estados financieros anuales.  ",
            6,
            1,
            0,
            votoSecreto: true,
            acta);

        Assert.True(adoptada.EsExito);
        Assert.Equal("RES-2026-001", adoptada.Valor.Numero);
        Assert.Equal("APROBACION_EEFF", adoptada.Valor.MateriaComoTexto());
        Assert.Equal(acta.ArchivoId, adoptada.Valor.ArchivoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public void Crear_SegundaConvocatoriaRepresentantes_ExigeMasDeLaMitadDeHabilitados()
    {
        var organoId = Guid.CreateVersion7();

        var representantesSinQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 5,
            convocatoriaNumero: 2,
            modalidadAsamblea: "REPRESENTANTES");
        Assert.True(representantesSinQuorum.EsExito);
        Assert.False(representantesSinQuorum.Valor.Quorum);

        var representantesConEspaciosYMinusculas = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Virtual,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 5,
            convocatoriaNumero: 2,
            modalidadAsamblea: " representantes ");
        Assert.True(representantesConEspaciosYMinusculas.EsExito);
        Assert.False(representantesConEspaciosYMinusculas.Valor.Quorum);

        var representantesConQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 6,
            convocatoriaNumero: 2,
            modalidadAsamblea: "REPRESENTANTES");
        Assert.True(representantesConQuorum.EsExito);
        Assert.True(representantesConQuorum.Valor.Quorum);

        var sociosSegundaConvocatoria = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 2,
            convocatoriaNumero: 2,
            modalidadAsamblea: "SOCIOS");
        Assert.True(sociosSegundaConvocatoria.EsExito);
        Assert.True(sociosSegundaConvocatoria.Valor.Quorum);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public void Adoptar_RechazaSesionInformativaYVotacionMinoritariaConAbstenciones()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);

        var informativaConQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Informativa,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 10,
            presentes: 8,
            convocatoriaNumero: 1).Valor;

        Assert.True(informativaConQuorum.Quorum);
        Assert.Equal("E-GOB-SESION-INFORMATIVA", informativaConQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-INF-01",
            MateriaResolucion.Otra,
            "Intento de resolución en sesión informativa.",
            8,
            0,
            0,
            false,
            acta).Error.Codigo);

        var informativaSinQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Informativa,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 10,
            presentes: 2,
            convocatoriaNumero: 1).Valor;

        Assert.False(informativaSinQuorum.Quorum);
        Assert.Equal("E-GOB-SESION-INFORMATIVA", informativaSinQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-INF-02",
            MateriaResolucion.Otra,
            "Intento en informativa sin quórum.",
            2,
            0,
            0,
            false,
            acta).Error.Codigo);

        var sesion = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 12,
            presentes: 10,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-MIN-01",
            MateriaResolucion.Reglamento,
            "Mayoría relativa insuficiente por abstenciones.",
            votosFavor: 4,
            votosContra: 1,
            abstenciones: 5,
            false,
            acta).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-MITAD-01",
            MateriaResolucion.Reglamento,
            "Mitad exacta tampoco alcanza más de la mitad.",
            votosFavor: 5,
            votosContra: 0,
            abstenciones: 5,
            false,
            acta).Error.Codigo);

        var aprobada = sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-MAY-01",
            MateriaResolucion.Reglamento,
            "Aprobada con más de la mitad de asistentes.",
            votosFavor: 6,
            votosContra: 4,
            abstenciones: 0,
            false,
            acta);
        Assert.True(aprobada.EsExito);
    }

    private static ArchivoDigital CrearArchivoDePrueba(TipoDocumental tipo) =>
        ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            tipo == TipoDocumental.Acta ? "acta.pdf" : "formulario.pdf",
            tipo,
            ClasificacionArchivo.Interna,
            new string('a', 64),
            128,
            Inicio,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;
}
