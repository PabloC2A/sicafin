using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;

using SICAFIN.Dominio.Gobierno;

using SICAFIN.Dominio.Socios;


namespace SICAFIN.Pruebas.Dominio.PersonasSociosYOrganos;

[Trait("Categoria", "Dominio")]
[Trait("Historia", "SCRUM-43")]
public sealed class SesionPruebas
{
    private static readonly DateTimeOffset Inicio = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-6")]
    public void Crear_EvaluaQuorumPrimeraYSegundaConvocatoriaYOrganoUnipersonal()
    {
        var organoId = Guid.CreateVersion7();

        foreach (var convocatoria in new[] { 1, 2 })
        {
            var pocosSinQuorum = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Extraordinaria,
                ModalidadSesion.Virtual,
                Inicio,
                finUtc: null,
                sociosHabilitados: 10,
                presentes: 2,
                convocatoriaNumero: convocatoria);
            Assert.True(pocosSinQuorum.EsExito);
            Assert.False(pocosSinQuorum.Valor.Quorum);

            var mitadExactaSinQuorum = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Ordinaria,
                ModalidadSesion.Presencial,
                Inicio,
                finUtc: null,
                sociosHabilitados: 10,
                presentes: 5,
                convocatoriaNumero: convocatoria);
            Assert.True(mitadExactaSinQuorum.EsExito);
            Assert.False(mitadExactaSinQuorum.Valor.Quorum);

            var mitadExactaCuatroSinQuorum = Sesion.Crear(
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
            Assert.True(mitadExactaCuatroSinQuorum.EsExito);
            Assert.False(mitadExactaCuatroSinQuorum.Valor.Quorum);

            var mayoriaConQuorum = Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Ordinaria,
                ModalidadSesion.Presencial,
                Inicio,
                Inicio.AddHours(2),
                sociosHabilitados: 10,
                presentes: 6,
                convocatoriaNumero: convocatoria);
            Assert.True(mayoriaConQuorum.EsExito);
            Assert.True(mayoriaConQuorum.Valor.Quorum);
        }

        var unipersonalPresente = Sesion.Crear(
            Guid.CreateVersion7(),
            organoId,
            organoEsUnipersonal: true,
            ClaseSesion.Ordinaria,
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
            ClaseSesion.Ordinaria,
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
    [Trait("Criterio", "SCRUM-43/CA-6")]
    public void Crear_RechazaConvocatoriaFueraDe1O2YInvariantesRotas()
    {
        var organoId = Guid.CreateVersion7();

        foreach (var convocatoriaInvalida in new[] { -1, 0, 3, 4 })
        {
            Assert.Equal("E-GOB-CONVOCATORIA-INVALIDA", Sesion.Crear(
                Guid.CreateVersion7(),
                organoId,
                organoEsUnipersonal: false,
                ClaseSesion.Ordinaria,
                ModalidadSesion.Presencial,
                Inicio,
                null,
                10,
                6,
                convocatoriaInvalida).Error.Codigo);
        }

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
    [Trait("Criterio", "SCRUM-43/CA-2")]
    [Trait("Criterio", "SCRUM-43/CA-7")]
    public void Adoptar_RechazaSesionSinQuorumYSesionInformativa()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);

        var sinQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            10,
            5,
            2).Valor;
        Assert.False(sinQuorum.Quorum);

        Assert.Equal("E-GOB-SIN-QUORUM", sinQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Intento sin quórum.",
            5,
            0,
            0,
            false,
            acta).Error.Codigo);

        var informativa = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            false,
            ClaseSesion.Informativa,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            10,
            8,
            1).Valor;
        Assert.True(informativa.Quorum);

        Assert.Equal("E-GOB-SESION-INFORMATIVA", informativa.Adoptar(
            Guid.CreateVersion7(),
            "RES-INF-001",
            MateriaResolucion.Otra,
            "Intento en sesión informativa.",
            8,
            0,
            0,
            false,
            acta).Error.Codigo);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-8")]
    public void Adoptar_ValidaMayoriaSimpleSumaDeVotosYVotoDirimenteDePresidencia()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);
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
            "Suma superior a presentes.",
            6,
            1,
            1,
            false,
            acta).Error.Codigo);

        Assert.Equal("E-GOB-VOTACION-NO-APROBADA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Abstenciones impiden superar mitad de presentes.",
            3,
            1,
            3,
            false,
            acta).Error.Codigo);

        Assert.Equal("E-GOB-EMPATE-SIN-DIRIMENTE", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-001",
            MateriaResolucion.Reglamento,
            "Empate sin voto dirimente expreso.",
            3,
            3,
            1,
            false,
            acta).Error.Codigo);

        var dirimida = conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-DIR-001",
            MateriaResolucion.Reglamento,
            "Aprobada con voto dirimente de la presidencia.",
            3,
            3,
            1,
            false,
            acta,
            votoDirimentePresidente: true);
        Assert.True(dirimida.EsExito);
        Assert.True(dirimida.Valor.VotoDirimentePresidente);

        Assert.Equal("E-GOB-VOTO-DIRIMENTE-NO-APLICA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-NO-EMPATE",
            MateriaResolucion.Reglamento,
            "Voto dirimente sin empate real.",
            5,
            2,
            0,
            false,
            acta,
            votoDirimentePresidente: true).Error.Codigo);

        var adoptada = conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "  RES-2026-001  ",
            MateriaResolucion.AprobacionEeff,
            "  Aprobación de estados financieros anuales.  ",
            4,
            3,
            0,
            votoSecreto: false,
            acta);
        Assert.True(adoptada.EsExito);
        Assert.Equal("RES-2026-001", adoptada.Valor.Numero);
        Assert.Equal("APROBACION_EEFF", adoptada.Valor.MateriaComoTexto());
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-9")]
    public void Adoptar_ExigeVotoSecretoEnExclusionYEleccion()
    {
        var acta = CrearArchivoDePrueba(TipoDocumental.Acta);
        var conQuorum = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            false,
            ClaseSesion.Extraordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            null,
            10,
            8,
            1).Valor;

        Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-EXC-01",
            MateriaResolucion.Exclusion,
            "Exclusión de socio sin voto secreto.",
            6,
            2,
            0,
            votoSecreto: false,
            acta).Error.Codigo);

        Assert.Equal("E-GOB-VOTO-SECRETO-REQUERIDO", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-ELE-01",
            MateriaResolucion.Eleccion,
            "Elección de directivo sin voto secreto.",
            6,
            2,
            0,
            votoSecreto: false,
            acta).Error.Codigo);

        var exclusionOk = conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-EXC-02",
            MateriaResolucion.Exclusion,
            "Exclusión de socio con voto secreto.",
            6,
            2,
            0,
            votoSecreto: true,
            acta);
        Assert.True(exclusionOk.EsExito);
        Assert.Equal("EXCLUSION", exclusionOk.Valor.MateriaComoTexto());

        var eleccionOk = conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-ELE-02",
            MateriaResolucion.Eleccion,
            "Elección de presidente del directorio con voto secreto.",
            6,
            2,
            0,
            votoSecreto: true,
            acta);
        Assert.True(eleccionOk.EsExito);
        Assert.Equal("ELECCION", eleccionOk.Valor.MateriaComoTexto());
        Assert.Equal(MateriaResolucion.Eleccion, ResolucionOrgano.ParsearMateria("eleccion").Valor);
    }

    [Fact]
    [Trait("Criterio", "SCRUM-43/CA-10")]
    public void Adoptar_ExigeActaDeTipoDocumentalActa()
    {
        var formulario = CrearArchivoDePrueba(TipoDocumental.Formulario);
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

        Assert.Equal("E-GOB-ACTA-REQUERIDA", conQuorum.Adoptar(
            Guid.CreateVersion7(),
            "RES-ACTA-01",
            MateriaResolucion.Reglamento,
            "Documento que no es acta.",
            6,
            1,
            0,
            false,
            formulario).Error.Codigo);
    }

    [Fact]
    [Trait("Historia", "SCRUM-108")]
    [Trait("Criterio", "SCRUM-108/CA-1")]
    public void Multar_CreaCargoPendienteFijoYPorcentualYRechazaInvariantesRotas()
    {
        var fechaOperativa = new DateOnly(2026, 11, 26);
        var sesion = Sesion.Crear(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            organoEsUnipersonal: false,
            ClaseSesion.Ordinaria,
            ModalidadSesion.Presencial,
            Inicio,
            finUtc: null,
            sociosHabilitados: 10,
            presentes: 7,
            convocatoriaNumero: 1).Valor;

        var socioActivo = Socio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "SOC-000001",
            new DateOnly(2026, 1, 1),
            fechaSalida: null,
            motivoSalida: null,
            EstadoSocio.Activo,
            esFundador: true);

        var socioRetirado = Socio.Reconstruir(
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            "SOC-000002",
            new DateOnly(2026, 1, 1),
            fechaSalida: new DateOnly(2026, 6, 1),
            motivoSalida: "Retiro voluntario",
            EstadoSocio.Retirado,
            esFundador: false);

        var conceptoFijo = ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "MULTA_INASIST",
            TipoValorCargo.Fijo,
            valor: 500,
            vigenteDesde: fechaOperativa,
            vigenteHasta: fechaOperativa.AddYears(1),
            fechaOperativa: fechaOperativa,
            resolucionId: Guid.CreateVersion7()).Valor;

        var cargoFijo = sesion.Multar(socioActivo, conceptoFijo, fechaOperativa, CausalMultaSocio.Inasistencia);
        Assert.True(cargoFijo.EsExito);
        Assert.Equal(EstadoCargoSocio.Pendiente, cargoFijo.Valor.Estado);
        Assert.Equal(500L, cargoFijo.Valor.Valor);
        Assert.Equal(0L, cargoFijo.Valor.Pagado);
        Assert.Equal(socioActivo.SocioId, cargoFijo.Valor.SocioId);
        Assert.Equal(sesion.SesionId, cargoFijo.Valor.SesionId);
        Assert.Equal(conceptoFijo.ConceptoId, cargoFijo.Valor.ConceptoId);

        var conceptoPct = ConceptoCargo.Crear(
            Guid.CreateVersion7(),
            "MULTA_PCT",
            TipoValorCargo.Porcentaje,
            valor: 25_000, // 2.5 %
            vigenteDesde: fechaOperativa,
            vigenteHasta: null,
            fechaOperativa: fechaOperativa,
            resolucionId: Guid.CreateVersion7()).Valor;

        var cargoPct = sesion.Multar(
            socioActivo,
            conceptoPct,
            fechaOperativa,
            CausalMultaSocio.OtraFaltaEstatuto,
            Dinero.DeCentavos(10_000));
        Assert.True(cargoPct.EsExito);
        Assert.Equal(250L, cargoPct.Valor.Valor);

        Assert.Equal("E-GOB-SOCIO-INACTIVO", sesion.Multar(socioRetirado, conceptoFijo, fechaOperativa).Error.Codigo);

        var conceptoSinResolucion = ConceptoCargo.Reconstruir(
            Guid.CreateVersion7(),
            "SIN_RES",
            TipoValorCargo.Fijo,
            500,
            fechaOperativa,
            null,
            Guid.Empty);
        Assert.Equal("E-GOB-CONCEPTO-SIN-RESOLUCION", sesion.Multar(socioActivo, conceptoSinResolucion, fechaOperativa).Error.Codigo);

        var conceptoExpirado = ConceptoCargo.Reconstruir(
            Guid.CreateVersion7(),
            "EXPIRADO",
            TipoValorCargo.Fijo,
            500,
            fechaOperativa.AddMonths(-2),
            fechaOperativa.AddDays(-1),
            Guid.CreateVersion7());
        Assert.Equal("E-GOB-CONCEPTO-NO-VIGENTE", sesion.Multar(socioActivo, conceptoExpirado, fechaOperativa).Error.Codigo);

        Assert.Equal("E-GOB-MONTO-BASE-NO-APLICA", sesion.Multar(socioActivo, conceptoFijo, fechaOperativa, montoBase: Dinero.DeCentavos(1000)).Error.Codigo);
        Assert.Equal("E-GOB-MONTO-BASE-REQUERIDO", sesion.Multar(socioActivo, conceptoPct, fechaOperativa).Error.Codigo);
    }

    private static ArchivoDigital CrearArchivoDePrueba(TipoDocumental tipoDocumental) =>
        ArchivoDigital.Crear(
            Guid.CreateVersion7(),
            "acta-sesion-001.pdf",
            tipoDocumental,
            ClasificacionArchivo.Interna,
            new string('a', 64),
            128,
            Inicio,
            Guid.CreateVersion7(),
            Guid.CreateVersion7()).Valor;
}
