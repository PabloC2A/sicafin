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

        var segundaConvocatoriaSinQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Virtual,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 5,
            convocatoriaNumero: 2);
        Assert.True(segundaConvocatoriaSinQuorum.EsExito);
        Assert.False(segundaConvocatoriaSinQuorum.Valor.Quorum);

        var segundaConvocatoriaConQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Virtual,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 6,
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
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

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
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-EMPATE-SIN-DIRIMENTE", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Empate sin voto dirimente expreso.",
            3,
            3,
            1,
            false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Rechazo por mayoría en contra.",
            2,
            4,
            1,
            false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-ACTA-REQUERIDA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Documento equivocado.",
            6,
            1,
            0,
            false,
            formulario,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        var adoptada = conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "  RES-2026-001  ",
            MateriaResolucion.AprobacionEeff,
            "  Aprobación de estados financieros anuales.  ",
            6,
            1,
            0,
            votoSecreto: true,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria);

        Assert.True(adoptada.EsExito);
        Assert.Equal("RES-2026-001", adoptada.Valor.Numero);
        Assert.Equal("APROBACION_EEFF", adoptada.Valor.MateriaComoTexto());
        Assert.Equal(acta.ArchivoId, adoptada.Valor.ArchivoId);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    [Trait("Criterio", "SCRUM-43/CA-2")]
    public void Crear_OrganosColegiadosEnPrimeraSegundaYTerceraConvocatoria_ExigenMasDeLaMitadDeHabilitados()
    {
        var organoId = Guid.CreateVersion7();

        foreach (var convocatoria in new[] { 1, 2, 3 })
        {
            var mitadCuatro = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Ordinaria,
                ModalidadSesion.Presencial,
                Inicio,
                finUtc: null,
                sociosHabilitados: 4,
                presentes: 2,
                convocatoriaNumero: convocatoria);
            Assert.True(mitadCuatro.EsExito);
            Assert.False(mitadCuatro.Valor.Quorum);

            var mayoriaCuatro = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Ordinaria,
                ModalidadSesion.Presencial,
                Inicio,
                finUtc: null,
                sociosHabilitados: 4,
                presentes: 3,
                convocatoriaNumero: convocatoria);
            Assert.True(mayoriaCuatro.EsExito);
            Assert.True(mayoriaCuatro.Valor.Quorum);

            var mitadDiez = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Extraordinaria,
                ModalidadSesion.Virtual,
                Inicio,
                finUtc: null,
                sociosHabilitados: 10,
                presentes: 5,
                convocatoriaNumero: convocatoria);
            Assert.True(mitadDiez.EsExito);
            Assert.False(mitadDiez.Valor.Quorum);

            var mayoriaDiez = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Extraordinaria,
                ModalidadSesion.Virtual,
                Inicio,
                finUtc: null,
                sociosHabilitados: 10,
                presentes: 6,
                convocatoriaNumero: convocatoria);
            Assert.True(mayoriaDiez.EsExito);
            Assert.True(mayoriaDiez.Valor.Quorum);
        }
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
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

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
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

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
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-MITAD-01",
            MateriaResolucion.Reglamento,
            "Mitad exacta tampoco alcanza más de la mitad.",
            votosFavor: 5,
            votosContra: 0,
            abstenciones: 5,
            false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        var aprobada = sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-MAY-01",
            MateriaResolucion.Reglamento,
            "Aprobada con más de la mitad de asistentes.",
            votosFavor: 6,
            votosContra: 4,
            abstenciones: 0,
            false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria);
        Assert.True(aprobada.EsExito);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public void Adoptar_MayoriasDiferenciadas_ValidaSimpleDosTerciosAsistentesYDosTerciosHabilitados()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);

        var sesionNuevePresentes = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 10,
            presentes: 9,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionNuevePresentes.Adoptar(
            Guid.CreateVersion7(),
            "RES-23A-FAIL",
            MateriaResolucion.Reglamento,
            "5 de 9 no alcanza dos tercios de asistentes.",
            votosFavor: 5,
            votosContra: 4,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        var dosTerciosAsistentesExacto = sesionNuevePresentes.Adoptar(
            Guid.CreateVersion7(),
            "RES-23A-PASS",
            MateriaResolucion.Reglamento,
            "6 de 9 alcanza exactamente dos tercios de asistentes.",
            votosFavor: 6,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.Ordinaria);
        Assert.True(dosTerciosAsistentesExacto.EsExito);
        Assert.Equal(TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes, dosTerciosAsistentesExacto.Valor.TipoMayoria);

        var sesionDiezPresentes = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 10,
            presentes: 10,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionDiezPresentes.Adoptar(
            Guid.CreateVersion7(),
            "RES-23A10-FAIL",
            MateriaResolucion.Reglamento,
            "6 de 10 es menor a dos tercios de asistentes.",
            votosFavor: 6,
            votosContra: 4,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.True(sesionDiezPresentes.Adoptar(
            Guid.CreateVersion7(),
            "RES-23A10-PASS",
            MateriaResolucion.Reglamento,
            "7 de 10 supera dos tercios de asistentes.",
            votosFavor: 7,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.Ordinaria).EsExito);

        var sesionHabilitadosNueve = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 9,
            presentes: 7,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionHabilitadosNueve.Adoptar(
            Guid.CreateVersion7(),
            "RES-23H-FAIL",
            MateriaResolucion.Otra,
            "5 de 9 habilitados no alcanza dos tercios del padrón.",
            votosFavor: 5,
            votosContra: 2,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados,
            ClasificacionDecisionResolucion.DisolucionVoluntaria).Error.Codigo);

        var dosTerciosHabilitadosExacto = sesionHabilitadosNueve.Adoptar(
            Guid.CreateVersion7(),
            "RES-23H-PASS",
            MateriaResolucion.Otra,
            "6 de 9 habilitados alcanza exactamente dos tercios del padrón.",
            votosFavor: 6,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados,
            ClasificacionDecisionResolucion.DisolucionVoluntaria);
        Assert.True(dosTerciosHabilitadosExacto.EsExito);
        Assert.Equal(TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados, dosTerciosHabilitadosExacto.Valor.TipoMayoria);
        Assert.Equal(ClasificacionDecisionResolucion.DisolucionVoluntaria, dosTerciosHabilitadosExacto.Valor.ClasificacionDecision);

        Assert.Equal("E-GOB-TIPO-MAYORIA", ResolucionOrgano.ParsearTipoMayoria(null).Error.Codigo);
        Assert.Equal("E-GOB-TIPO-MAYORIA", ResolucionOrgano.ParsearTipoMayoria("   ").Error.Codigo);
        Assert.Equal("E-GOB-TIPO-MAYORIA", ResolucionOrgano.ParsearTipoMayoria("UNANIMIDAD").Error.Codigo);
        Assert.Equal("E-GOB-CLASIFICACION-DECISION", ResolucionOrgano.ParsearClasificacionDecision(null).Error.Codigo);
        Assert.Equal("E-GOB-CLASIFICACION-DECISION", ResolucionOrgano.ParsearClasificacionDecision("   ").Error.Codigo);
        Assert.Equal("E-GOB-CLASIFICACION-DECISION", ResolucionOrgano.ParsearClasificacionDecision("NO_EXISTE").Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public void Adoptar_VotoDirimentePresidente_ExigeDecisionHumanaExpresaYRechazaCasosImprocedentes()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);

        var sesionSeis = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 8,
            presentes: 6,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-EMPATE-SIN-DIRIMENTE", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-EMP-01",
            MateriaResolucion.Reglamento,
            "Empate 3 a 3 sin voto dirimente expreso.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        var resueltaConDirimente = sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-EMP-02",
            MateriaResolucion.Reglamento,
            "Empate 3 a 3 resuelto con voto dirimente de presidencia.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true);
        Assert.True(resueltaConDirimente.EsExito);
        Assert.True(resueltaConDirimente.Valor.VotoDirimentePresidente);

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-NO-EMPATE",
            MateriaResolucion.Reglamento,
            "Dirimente sin empate.",
            votosFavor: 4,
            votosContra: 2,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true).Error.Codigo);

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-CERO",
            MateriaResolucion.Reglamento,
            "Dirimente con cero votos a favor.",
            votosFavor: 0,
            votosContra: 0,
            abstenciones: 6,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true).Error.Codigo);

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-CALIF-A",
            MateriaResolucion.Reglamento,
            "Dirimente improcedente en mayoría calificada de asistentes.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true).Error.Codigo);

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-CALIF-H",
            MateriaResolucion.Otra,
            "Dirimente improcedente en mayoría calificada de habilitados.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true).Error.Codigo);

        var sesionOchoConAbstenciones = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 10,
            presentes: 8,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", sesionOchoConAbstenciones.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-ABST",
            MateriaResolucion.Reglamento,
            "Con 3 a favor, 3 en contra y 2 abstenciones, el voto dirimente solo llega a 4 de 8.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 2,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true).Error.Codigo);

        var sesionUnipersonal = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: true,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 1,
            presentes: 1,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", sesionUnipersonal.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-UNI",
            MateriaResolucion.Otra,
            "Voto dirimente improcedente en órgano unipersonal.",
            votosFavor: 1,
            votosContra: 0,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria,
            votoDirimentePresidente: true).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-ABST-0-0",
            MateriaResolucion.Reglamento,
            "Abstención total 0-0 no es empate dirimible.",
            votosFavor: 0,
            votosContra: 0,
            abstenciones: 6,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionOchoConAbstenciones.Adoptar(
            Guid.CreateVersion7(),
            "RES-EMP-NO-DIRIMIBLE",
            MateriaResolucion.Reglamento,
            "Empate 3-3 con 2 abstenciones sobre 8 no es dirimible.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 2,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-23A-EMPATE",
            MateriaResolucion.Reglamento,
            "Empate 3-3 en mayoría calificada de asistentes no admite voto dirimente.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionSeis.Adoptar(
            Guid.CreateVersion7(),
            "RES-23H-EMPATE",
            MateriaResolucion.Otra,
            "Empate 3-3 en mayoría calificada de habilitados no admite voto dirimente.",
            votosFavor: 3,
            votosContra: 3,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", sesionUnipersonal.Adoptar(
            Guid.CreateVersion7(),
            "RES-UNI-ABST",
            MateriaResolucion.Otra,
            "Abstención 0-0 en órgano unipersonal no es empate dirimible.",
            votosFavor: 0,
            votosContra: 0,
            abstenciones: 1,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-1")]
    public void Adoptar_ClasificacionObligatoriaVotoSecretoYDisolucionVoluntaria_ValidaReglasSinOmisiones()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);
        var sesion = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            sociosHabilitados: 9,
            presentes: 8,
            convocatoriaNumero: 1).Valor;

        Assert.Equal("E-GOB-TIPO-MAYORIA", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-SIN-MAY",
            MateriaResolucion.Reglamento,
            "Tipo de mayoría no especificado.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            (TipoMayoriaResolucion)0,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-CLASIFICACION-DECISION", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-SIN-CLAS",
            MateriaResolucion.Reglamento,
            "Clasificación normativa no especificada.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            (ClasificacionDecisionResolucion)0).Error.Codigo);

        Assert.Equal("E-GOB-CLASIFICACION-INCOMPATIBLE", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-EXC-INCOMP-1",
            MateriaResolucion.Exclusion,
            "Materia EXCLUSION con clasificación ORDINARIA.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: true,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.Ordinaria).Error.Codigo);

        Assert.Equal("E-GOB-CLASIFICACION-INCOMPATIBLE", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-EXC-INCOMP-2",
            MateriaResolucion.Reglamento,
            "Materia REGLAMENTO con clasificación EXCLUSION_SOCIO.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: true,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.ExclusionSocio).Error.Codigo);

        Assert.Equal("E-GOB-MAYORIA-INSUFICIENTE-CLASIFICACION", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIS-SIMPLE",
            MateriaResolucion.Otra,
            "Disolución voluntaria con mayoría simple.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.DisolucionVoluntaria).Error.Codigo);

        Assert.Equal("E-GOB-MAYORIA-INSUFICIENTE-CLASIFICACION", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIS-23A",
            MateriaResolucion.Otra,
            "Disolución voluntaria con 2/3 de asistentes.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            ClasificacionDecisionResolucion.DisolucionVoluntaria).Error.Codigo);

        var disolucionValida = sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIS-23H",
            MateriaResolucion.Otra,
            "Disolución voluntaria con 2/3 de habilitados.",
            votosFavor: 6,
            votosContra: 2,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados,
            ClasificacionDecisionResolucion.DisolucionVoluntaria);
        Assert.True(disolucionValida.EsExito);
        Assert.Equal(ClasificacionDecisionResolucion.DisolucionVoluntaria, disolucionValida.Valor.ClasificacionDecision);

        Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-EXC-NO-SEC",
            MateriaResolucion.Exclusion,
            "Exclusión de socio sin voto secreto.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.ExclusionSocio).Error.Codigo);

        var exclusionSecreta = sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-EXC-SEC",
            MateriaResolucion.Exclusion,
            "Exclusión de socio mediante votación secreta.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: true,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.ExclusionSocio);
        Assert.True(exclusionSecreta.EsExito);
        Assert.True(exclusionSecreta.Valor.VotoSecreto);
        Assert.Equal(ClasificacionDecisionResolucion.ExclusionSocio, exclusionSecreta.Valor.ClasificacionDecision);

        Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIG-NO-SEC",
            MateriaResolucion.Otra,
            "Elección de dignatario sin voto secreto.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: false,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.EleccionORemocionDignatario).Error.Codigo);

        var eleccionSecreta = sesion.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIG-SEC",
            MateriaResolucion.Otra,
            "Remoción de dignatario mediante votación secreta.",
            votosFavor: 7,
            votosContra: 1,
            abstenciones: 0,
            votoSecreto: true,
            acta,
            TipoMayoriaResolucion.MayoriaSimple,
            ClasificacionDecisionResolucion.EleccionORemocionDignatario);
        Assert.True(eleccionSecreta.EsExito);
        Assert.True(eleccionSecreta.Valor.VotoSecreto);
        Assert.Equal(ClasificacionDecisionResolucion.EleccionORemocionDignatario, eleccionSecreta.Valor.ClasificacionDecision);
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
