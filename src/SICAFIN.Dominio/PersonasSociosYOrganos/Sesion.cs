using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Clase de sesión permitida por <c>gob_sesion.clase</c> (<c>SCRUM-43</c>).</summary>
public enum ClaseSesion
{
    /// <summary>Sesión ordinaria convocada según estatuto.</summary>
    Ordinaria,

    /// <summary>Sesión extraordinaria para asuntos específicos.</summary>
    Extraordinaria,

    /// <summary>Sesión informativa ante socios o representantes.</summary>
    Informativa,
}

/// <summary>Modalidad de realización permitida por <c>gob_sesion.modalidad</c> (<c>SCRUM-43</c>).</summary>
public enum ModalidadSesion
{
    /// <summary>Sesión presencial en sede institucional.</summary>
    Presencial,

    /// <summary>Sesión remota por videoconferencia.</summary>
    Virtual,
}

/// <summary>Materia de resolución permitida por <c>gob_resolucion_organo.materia</c> (<c>SCRUM-43</c>).</summary>
public enum MateriaResolucion
{
    /// <summary>Aprobación de estados financieros.</summary>
    AprobacionEeff,

    /// <summary>Política o aprobación de crédito.</summary>
    Credito,

    /// <summary>Fijación o revisión de tasas.</summary>
    Tasas,

    /// <summary>Distribución de excedentes o reservas.</summary>
    Excedentes,

    /// <summary>Designación o informe de auditoría.</summary>
    Auditor,

    /// <summary>Exclusión o sanción societaria.</summary>
    Exclusion,

    /// <summary>Aprobación o reforma de reglamento interno.</summary>
    Reglamento,

    /// <summary>Otra resolución institucional debidamente motivada.</summary>
    Otra,
}

/// <summary>Tipo de mayoría exigible para la aprobación de una resolución (<c>SEPS-2025-0148</c> Arts. 33 y 35).</summary>
public enum TipoMayoriaResolucion
{
    /// <summary>Mayoría simple: más de la mitad de los asistentes presentes.</summary>
    MayoriaSimple = 1,

    /// <summary>Mayoría calificada de al menos dos tercios de los asistentes presentes.</summary>
    MayoriaCalificadaDosTerciosAsistentes = 2,

    /// <summary>Mayoría calificada de al menos dos tercios de los socios o integrantes habilitados.</summary>
    MayoriaCalificadaDosTerciosHabilitados = 3,
}

/// <summary>
/// Clasificación normativa obligatoria de la decisión adoptada (<c>SEPS-2025-0148</c> Arts. 33, 56 y 318).
/// </summary>
public enum ClasificacionDecisionResolucion
{
    /// <summary>Decisión general sujeta al tipo de mayoría explícitamente declarado.</summary>
    Ordinaria = 1,

    /// <summary>Elección o remoción de directivos o representante legal (Art. 33; exige voto secreto).</summary>
    EleccionORemocionDignatario = 2,

    /// <summary>Exclusión de socio (Art. 33; exige materia EXCLUSION y voto secreto).</summary>
    ExclusionSocio = 3,

    /// <summary>Disolución voluntaria (Art. 318 / SEPS-2025-0148 Art. 56; exige 2/3 de habilitados).</summary>
    DisolucionVoluntaria = 4,
}

/// <summary>
/// Resolución adoptada dentro de una sesión de órgano con quórum válido y respaldada por acta
/// digital firmada (<c>gob_resolucion_organo</c>; <c>SCRUM-43 / CU-D4.3</c>).
/// </summary>
public sealed class ResolucionOrgano
{
    /// <summary>Longitud máxima del número o código de resolución.</summary>
    public const int LongitudMaximaNumero = 200;

    /// <summary>Longitud máxima del texto resolutivo.</summary>
    public const int LongitudMaximaTexto = 2000;

    private ResolucionOrgano(
        Guid resolucionId,
        Guid sesionId,
        string numero,
        MateriaResolucion materia,
        string texto,
        int votosFavor,
        int votosContra,
        int abstenciones,
        bool votoSecreto,
        Guid archivoId,
        TipoMayoriaResolucion tipoMayoria,
        ClasificacionDecisionResolucion clasificacionDecision,
        bool votoDirimentePresidente)
    {
        ResolucionId = resolucionId;
        SesionId = sesionId;
        Numero = numero;
        Materia = materia;
        Texto = texto;
        VotosFavor = votosFavor;
        VotosContra = votosContra;
        Abstenciones = abstenciones;
        VotoSecreto = votoSecreto;
        ArchivoId = archivoId;
        TipoMayoria = tipoMayoria;
        ClasificacionDecision = clasificacionDecision;
        VotoDirimentePresidente = votoDirimentePresidente;
    }

    /// <summary>Identificador único de la resolución (<c>gob_resolucion_organo.resolucion_id</c>).</summary>
    public Guid ResolucionId { get; }

    /// <summary>Identificador de la sesión en que se adoptó la resolución.</summary>
    public Guid SesionId { get; }

    /// <summary>Número o código de resolución único dentro de la sesión.</summary>
    public string Numero { get; }

    /// <summary>Materia regulada por la resolución.</summary>
    public MateriaResolucion Materia { get; }

    /// <summary>Texto completo o parte resolutiva adoptada por el órgano.</summary>
    public string Texto { get; }

    /// <summary>Cantidad de votos a favor.</summary>
    public int VotosFavor { get; }

    /// <summary>Cantidad de votos en contra.</summary>
    public int VotosContra { get; }

    /// <summary>Cantidad de abstenciones registradas.</summary>
    public int Abstenciones { get; }

    /// <summary>Indica si la votación fue secreta.</summary>
    public bool VotoSecreto { get; }

    /// <summary>Identificador del acta digital firmada que respalda la resolución (<c>cmp_archivo_digital.archivo_id</c>).</summary>
    public Guid ArchivoId { get; }

    /// <summary>Tipo de mayoría reglamentaria evaluada para aprobar la resolución.</summary>
    public TipoMayoriaResolucion TipoMayoria { get; }

    /// <summary>Clasificación normativa explícita de la decisión adoptada (Arts. 33, 56 y 318).</summary>
    public ClasificacionDecisionResolucion ClasificacionDecision { get; }

    /// <summary>Indica si la presidencia ejerció voto dirimente expreso para resolver un empate en mayoría simple.</summary>
    public bool VotoDirimentePresidente { get; }

    internal static ResolucionOrgano CrearInterna(
        Guid resolucionId,
        Guid sesionId,
        string numero,
        MateriaResolucion materia,
        string texto,
        int votosFavor,
        int votosContra,
        int abstenciones,
        bool votoSecreto,
        Guid archivoId,
        TipoMayoriaResolucion tipoMayoria,
        ClasificacionDecisionResolucion clasificacionDecision,
        bool votoDirimentePresidente) =>
        new(
            resolucionId,
            sesionId,
            numero,
            materia,
            texto,
            votosFavor,
            votosContra,
            abstenciones,
            votoSecreto,
            archivoId,
            tipoMayoria,
            clasificacionDecision,
            votoDirimentePresidente);

    /// <summary>Reconstruye una resolución existente desde almacenamiento confiable.</summary>
    public static ResolucionOrgano Reconstruir(
        Guid resolucionId,
        Guid sesionId,
        string numero,
        MateriaResolucion materia,
        string texto,
        int votosFavor,
        int votosContra,
        int abstenciones,
        bool votoSecreto,
        Guid archivoId,
        TipoMayoriaResolucion tipoMayoria,
        ClasificacionDecisionResolucion clasificacionDecision,
        bool votoDirimentePresidente = false) =>
        new(
            resolucionId,
            sesionId,
            numero,
            materia,
            texto,
            votosFavor,
            votosContra,
            abstenciones,
            votoSecreto,
            archivoId,
            tipoMayoria,
            clasificacionDecision,
            votoDirimentePresidente);

    /// <summary>Convierte un literal persistido hacia <see cref="MateriaResolucion"/>.</summary>
    public static Resultado<MateriaResolucion> ParsearMateria(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "APROBACION_EEFF" => MateriaResolucion.AprobacionEeff,
            "CREDITO" => MateriaResolucion.Credito,
            "TASAS" => MateriaResolucion.Tasas,
            "EXCEDENTES" => MateriaResolucion.Excedentes,
            "AUDITOR" => MateriaResolucion.Auditor,
            "EXCLUSION" => MateriaResolucion.Exclusion,
            "REGLAMENTO" => MateriaResolucion.Reglamento,
            "OTRA" => MateriaResolucion.Otra,
            _ => Error.Funcional("E-GOB-MATERIA-RESOLUCION", "La materia indicada para la resolución no es válida."),
        };

    /// <summary>Convierte un literal canónico hacia <see cref="TipoMayoriaResolucion"/> sin valor por omisión.</summary>
    public static Resultado<TipoMayoriaResolucion> ParsearTipoMayoria(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "MAYORIA_SIMPLE" => TipoMayoriaResolucion.MayoriaSimple,
            "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES" => TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes,
            "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS" => TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados,
            _ => Error.Funcional("E-GOB-TIPO-MAYORIA", "Debe especificar explícitamente un tipo de mayoría válido para la resolución."),
        };

    /// <summary>Convierte un literal canónico hacia <see cref="ClasificacionDecisionResolucion"/> sin valor por omisión.</summary>
    public static Resultado<ClasificacionDecisionResolucion> ParsearClasificacionDecision(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ORDINARIA" => ClasificacionDecisionResolucion.Ordinaria,
            "ELECCION_O_REMOCION_DIGNATARIO" => ClasificacionDecisionResolucion.EleccionORemocionDignatario,
            "EXCLUSION_SOCIO" => ClasificacionDecisionResolucion.ExclusionSocio,
            "DISOLUCION_VOLUNTARIA" => ClasificacionDecisionResolucion.DisolucionVoluntaria,
            _ => Error.Funcional("E-GOB-CLASIFICACION-DECISION", "Debe especificar explícitamente una clasificación normativa válida para la decisión."),
        };

    /// <summary>Devuelve el literal canónico del tipo de mayoría indicado.</summary>
    public static string TextoTipoMayoria(TipoMayoriaResolucion tipoMayoria) => tipoMayoria switch
    {
        TipoMayoriaResolucion.MayoriaSimple => "MAYORIA_SIMPLE",
        TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes => "MAYORIA_CALIFICADA_DOS_TERCIOS_ASISTENTES",
        TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados => "MAYORIA_CALIFICADA_DOS_TERCIOS_HABILITADOS",
        _ => throw new InvalidOperationException("Tipo de mayoría de resolución no soportado."),
    };

    /// <summary>Devuelve el literal canónico de la clasificación normativa indicada.</summary>
    public static string TextoClasificacionDecision(ClasificacionDecisionResolucion clasificacion) => clasificacion switch
    {
        ClasificacionDecisionResolucion.Ordinaria => "ORDINARIA",
        ClasificacionDecisionResolucion.EleccionORemocionDignatario => "ELECCION_O_REMOCION_DIGNATARIO",
        ClasificacionDecisionResolucion.ExclusionSocio => "EXCLUSION_SOCIO",
        ClasificacionDecisionResolucion.DisolucionVoluntaria => "DISOLUCION_VOLUNTARIA",
        _ => throw new InvalidOperationException("Clasificación normativa de resolución no soportada."),
    };

    /// <summary>Devuelve el literal canónico del tipo de mayoría aplicado a esta resolución.</summary>
    public string TipoMayoriaComoTexto() => TextoTipoMayoria(TipoMayoria);

    /// <summary>Devuelve el literal canónico de la clasificación normativa aplicada a esta resolución.</summary>
    public string ClasificacionDecisionComoTexto() => TextoClasificacionDecision(ClasificacionDecision);

    /// <summary>Devuelve el literal canónico persistido en <c>gob_resolucion_organo.materia</c>.</summary>
    public string MateriaComoTexto() => Materia switch
    {
        MateriaResolucion.AprobacionEeff => "APROBACION_EEFF",
        MateriaResolucion.Credito => "CREDITO",
        MateriaResolucion.Tasas => "TASAS",
        MateriaResolucion.Excedentes => "EXCEDENTES",
        MateriaResolucion.Auditor => "AUDITOR",
        MateriaResolucion.Exclusion => "EXCLUSION",
        MateriaResolucion.Reglamento => "REGLAMENTO",
        MateriaResolucion.Otra => "OTRA",
        _ => throw new InvalidOperationException("Materia de resolución no soportada."),
    };
}

/// <summary>
/// Raíz de agregado de una sesión de órgano institucional (<c>gob_sesion</c>;
/// <c>SCRUM-43 / CU-D4.3</c>). Evalúa el quórum reglamentario y autoriza la adopción de resoluciones.
/// </summary>
public sealed class Sesion
{
    private Sesion(
        Guid sesionId,
        Guid organoId,
        bool organoEsUnipersonal,
        ClaseSesion clase,
        ModalidadSesion modalidad,
        DateTimeOffset inicioUtc,
        DateTimeOffset? finUtc,
        int sociosHabilitados,
        int presentes,
        bool quorum,
        int convocatoriaNumero)
    {
        SesionId = sesionId;
        OrganoId = organoId;
        OrganoEsUnipersonal = organoEsUnipersonal;
        Clase = clase;
        Modalidad = modalidad;
        InicioUtc = inicioUtc;
        FinUtc = finUtc;
        SociosHabilitados = sociosHabilitados;
        Presentes = presentes;
        Quorum = quorum;
        ConvocatoriaNumero = convocatoriaNumero;
    }

    /// <summary>Identificador único de la sesión (<c>gob_sesion.sesion_id</c>).</summary>
    public Guid SesionId { get; }

    /// <summary>Identificador del órgano convocante (<c>gob_organo.organo_id</c>).</summary>
    public Guid OrganoId { get; }

    /// <summary>Indica si el órgano convocante es unipersonal.</summary>
    public bool OrganoEsUnipersonal { get; }

    /// <summary>Clase de sesión realizada.</summary>
    public ClaseSesion Clase { get; }

    /// <summary>Modalidad en la que sesionó el órgano.</summary>
    public ModalidadSesion Modalidad { get; }

    /// <summary>Fecha y hora UTC de inicio de la sesión.</summary>
    public DateTimeOffset InicioUtc { get; }

    /// <summary>Fecha y hora UTC de cierre cuando ya concluyó.</summary>
    public DateTimeOffset? FinUtc { get; }

    /// <summary>Total de integrantes o socios habilitados para sesionar.</summary>
    public int SociosHabilitados { get; }

    /// <summary>Total de integrantes o socios presentes al instalar la sesión.</summary>
    public int Presentes { get; }

    /// <summary>Indica si la sesión alcanzó el quórum reglamentario.</summary>
    public bool Quorum { get; }

    /// <summary>Número de convocatoria (1 para primera convocatoria, 2 o superior para siguientes).</summary>
    public int ConvocatoriaNumero { get; }

    /// <summary>
    /// Crea una sesión verificando sus invariantes y evaluando el quórum conforme a SEPS-2025-0148
    /// Arts. 30 y 31 (más de la mitad de habilitados en órganos colegiados en cualquier convocatoria).
    /// Cuando no existe quórum (Flujo 2a / <c>CA-2</c>), la creación sigue siendo exitosa con
    /// <see cref="Quorum"/> en <c>false</c> para dejar constancia documental sin permitir resoluciones.
    /// </summary>
    public static Resultado<Sesion> Crear(
        Guid sesionId,
        Guid organoId,
        bool organoEsUnipersonal,
        ClaseSesion clase,
        ModalidadSesion modalidad,
        DateTimeOffset inicioUtc,
        DateTimeOffset? finUtc,
        int sociosHabilitados,
        int presentes,
        int convocatoriaNumero)
    {
        if (sesionId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SESION-ID", "El identificador de la sesión es obligatorio.");
        }

        if (organoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-ORGANO-REQUERIDO", "El identificador del órgano es obligatorio.");
        }

        if (!Enum.IsDefined(clase))
        {
            return Error.Funcional("E-GOB-CLASE-SESION", "La clase de sesión indicada no es válida.");
        }

        if (!Enum.IsDefined(modalidad))
        {
            return Error.Funcional("E-GOB-MODALIDAD-SESION", "La modalidad de sesión indicada no es válida.");
        }

        if (inicioUtc == default)
        {
            return Error.Funcional("E-GOB-INICIO-REQUERIDO", "La fecha y hora de inicio de la sesión son obligatorias.");
        }

        var inicioNormalizado = inicioUtc.ToUniversalTime();
        DateTimeOffset? finNormalizado = finUtc?.ToUniversalTime();
        if (finNormalizado.HasValue && finNormalizado.Value < inicioNormalizado)
        {
            return Error.Funcional("E-GOB-FIN-ANTERIOR-INICIO", "La hora de cierre de la sesión no puede ser anterior al inicio.");
        }

        if (convocatoriaNumero < 1)
        {
            return Error.Funcional("E-GOB-CONVOCATORIA-INVALIDA", "El número de convocatoria debe ser mayor o igual a uno.");
        }

        if (sociosHabilitados < 1)
        {
            return Error.Funcional("E-GOB-SOCIOS-HABILITADOS-INVALIDOS", "La cantidad de habilitados del órgano debe ser mayor a cero.");
        }

        if (presentes < 0)
        {
            return Error.Funcional("E-GOB-PRESENTES-INVALIDOS", "La cantidad de asistentes presentes no puede ser negativa.");
        }

        if (presentes > sociosHabilitados)
        {
            return Error.Funcional(
                "E-GOB-PRESENTES-EXCEDEN-HABILITADOS",
                "La cantidad de asistentes presentes no puede superar a los habilitados.");
        }

        bool quorum;
        if (organoEsUnipersonal)
        {
            if (sociosHabilitados != 1)
            {
                return Error.Funcional(
                    "E-GOB-ORGANO-UNIPERSONAL",
                    "Un órgano unipersonal debe registrar exactamente un integrante habilitado.");
            }

            quorum = presentes == 1;
        }
        else
        {
            // SEPS-2025-0148 Arts. 30 y 31: en primera, segunda y subsiguientes convocatorias,
            // todo órgano colegiado requiere más de la mitad de los socios o integrantes habilitados.
            quorum = (long)presentes * 2L > sociosHabilitados;
        }

        return new Sesion(
            sesionId,
            organoId,
            organoEsUnipersonal,
            clase,
            modalidad,
            inicioNormalizado,
            finNormalizado,
            sociosHabilitados,
            presentes,
            quorum,
            convocatoriaNumero);
    }

    /// <summary>Reconstruye una sesión persistida en <c>gob_sesion</c>.</summary>
    public static Sesion Reconstruir(
        Guid sesionId,
        Guid organoId,
        ClaseSesion clase,
        ModalidadSesion modalidad,
        DateTimeOffset inicioUtc,
        DateTimeOffset? finUtc,
        int sociosHabilitados,
        int presentes,
        bool quorum,
        int convocatoriaNumero,
        bool organoEsUnipersonal = false) =>
        new(
            sesionId,
            organoId,
            organoEsUnipersonal,
            clase,
            modalidad,
            inicioUtc.ToUniversalTime(),
            finUtc?.ToUniversalTime(),
            sociosHabilitados,
            presentes,
            quorum,
            convocatoriaNumero);

    /// <summary>
    /// Adopta una resolución válida únicamente si la sesión contó con quórum (<c>CA-1</c>, <c>CA-2</c>),
    /// cumple la clasificación normativa explícita, la mayoría diferenciada, el voto secreto obligatorio
    /// (Arts. 33, 35, 56 y 318) y el acta firmada digitalmente.
    /// </summary>
    public Resultado<ResolucionOrgano> Adoptar(
        Guid resolucionId,
        string numero,
        MateriaResolucion materia,
        string texto,
        int votosFavor,
        int votosContra,
        int abstenciones,
        bool votoSecreto,
        ArchivoDigital actaFirmada,
        TipoMayoriaResolucion tipoMayoria,
        ClasificacionDecisionResolucion clasificacionDecision,
        bool votoDirimentePresidente = false)
    {
        if (Clase == ClaseSesion.Informativa)
        {
            return Error.Funcional(
                "E-GOB-SESION-INFORMATIVA",
                "Una sesión informativa no puede emitir resoluciones vinculantes.");
        }

        if (!Quorum)
        {
            return Error.Funcional(
                "E-GOB-SIN-QUORUM",
                "No se pueden adoptar resoluciones en una sesión registrada sin quórum reglamentario.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-RESOLUCION-ID", "El identificador de la resolución es obligatorio.");
        }

        var numeroLimpio = numero?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(numeroLimpio) || numeroLimpio.Length > ResolucionOrgano.LongitudMaximaNumero)
        {
            return Error.Funcional(
                "E-GOB-NUMERO-RESOLUCION",
                "El número de resolución es obligatorio y no debe superar 200 caracteres.");
        }

        if (!Enum.IsDefined(materia))
        {
            return Error.Funcional("E-GOB-MATERIA-RESOLUCION", "La materia de la resolución no es válida.");
        }

        if (!Enum.IsDefined(tipoMayoria))
        {
            return Error.Funcional("E-GOB-TIPO-MAYORIA", "Debe especificar explícitamente un tipo de mayoría válido para la resolución.");
        }

        if (!Enum.IsDefined(clasificacionDecision))
        {
            return Error.Funcional("E-GOB-CLASIFICACION-DECISION", "Debe especificar explícitamente una clasificación normativa válida para la decisión.");
        }

        if ((materia == MateriaResolucion.Exclusion) != (clasificacionDecision == ClasificacionDecisionResolucion.ExclusionSocio))
        {
            return Error.Funcional(
                "E-GOB-CLASIFICACION-INCOMPATIBLE",
                "La materia EXCLUSION y la clasificación EXCLUSION_SOCIO deben corresponderse mutuamente.");
        }

        if (clasificacionDecision == ClasificacionDecisionResolucion.DisolucionVoluntaria
            && tipoMayoria != TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados)
        {
            return Error.Funcional(
                "E-GOB-MAYORIA-INSUFICIENTE-CLASIFICACION",
                "La disolución voluntaria exige mayoría calificada de al menos dos tercios de los socios o integrantes habilitados.");
        }

        var textoLimpio = texto?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(textoLimpio) || textoLimpio.Length > ResolucionOrgano.LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-GOB-TEXTO-RESOLUCION",
                "El texto resolutivo es obligatorio y no debe superar 2000 caracteres.");
        }

        if (votosFavor < 0 || votosContra < 0 || abstenciones < 0)
        {
            return Error.Funcional("E-GOB-VOTOS-NEGATIVOS", "El conteo de votos y abstenciones no puede ser negativo.");
        }

        if ((long)votosFavor + votosContra + abstenciones > Presentes)
        {
            return Error.Funcional(
                "E-GOB-VOTOS-EXCEDEN-PRESENTES",
                "La suma de votos a favor, en contra y abstenciones no puede superar los presentes.");
        }

        if (clasificacionDecision is ClasificacionDecisionResolucion.EleccionORemocionDignatario
            or ClasificacionDecisionResolucion.ExclusionSocio
            && !votoSecreto)
        {
            return Error.Funcional(
                "E-GOB-VOTO-SECRETO-REQUERIDO",
                "Las resoluciones de exclusión de socios o de elección y remoción de dignatarios requieren votación secreta.");
        }

        var empateDirimible = tipoMayoria == TipoMayoriaResolucion.MayoriaSimple
            && !OrganoEsUnipersonal
            && votosFavor > 0
            && votosFavor == votosContra
            && (long)(votosFavor + 1) * 2L > Presentes;

        if (votoDirimentePresidente)
        {
            if (!empateDirimible)
            {
                return Error.Funcional(
                    "E-GOB-VOTO-DIRIMENTE-NO-APLICA",
                    "El voto dirimente de la presidencia solo aplica ante empate efectivo en mayoría simple de un órgano colegiado cuando permite superar la mitad de presentes.");
            }
        }
        else
        {
            if (empateDirimible)
            {
                return Error.Funcional(
                    "E-GOB-EMPATE-SIN-DIRIMENTE",
                    "Existe empate en la votación y no se registró el voto dirimente expreso de la presidencia.");
            }

            var aprobada = tipoMayoria switch
            {
                TipoMayoriaResolucion.MayoriaSimple =>
                    (long)votosFavor * 2L > Presentes && votosFavor > votosContra,
                TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes =>
                    (long)votosFavor * 3L >= (long)Presentes * 2L && votosFavor > votosContra,
                TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados =>
                    (long)votosFavor * 3L >= (long)SociosHabilitados * 2L && votosFavor > votosContra,
                _ => false,
            };

            if (!aprobada)
            {
                var mensajeMayoria = tipoMayoria switch
                {
                    TipoMayoriaResolucion.MayoriaCalificadaDosTerciosAsistentes =>
                        "La resolución requiere el voto favorable de al menos dos tercios de los asistentes presentes.",
                    TipoMayoriaResolucion.MayoriaCalificadaDosTerciosHabilitados =>
                        "La resolución requiere el voto favorable de al menos dos tercios de los socios o integrantes habilitados.",
                    _ =>
                        "La resolución solo puede adoptarse con el voto favorable de más de la mitad de los asistentes presentes.",
                };
                return Error.Funcional("E-GOB-VOTACION-NO-APROBADA", mensajeMayoria);
            }
        }

        if (actaFirmada is null || actaFirmada.TipoDocumental != TipoDocumental.Acta)
        {
            return Error.Funcional(
                "E-GOB-ACTA-REQUERIDA",
                "Toda resolución adoptada debe contar con un acta digital firmada archivada.");
        }

        return ResolucionOrgano.CrearInterna(
            resolucionId,
            SesionId,
            numeroLimpio,
            materia,
            textoLimpio,
            votosFavor,
            votosContra,
            abstenciones,
            votoSecreto,
            actaFirmada.ArchivoId,
            tipoMayoria,
            clasificacionDecision,
            votoDirimentePresidente);
    }

    /// <summary>Convierte un literal persistido hacia <see cref="ClaseSesion"/>.</summary>
    public static Resultado<ClaseSesion> ParsearClase(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ORDINARIA" => ClaseSesion.Ordinaria,
            "EXTRAORDINARIA" => ClaseSesion.Extraordinaria,
            "INFORMATIVA" => ClaseSesion.Informativa,
            _ => Error.Funcional("E-GOB-CLASE-SESION", "La clase de sesión indicada no es válida."),
        };

    /// <summary>Convierte un literal persistido hacia <see cref="ModalidadSesion"/>.</summary>
    public static Resultado<ModalidadSesion> ParsearModalidad(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "PRESENCIAL" => ModalidadSesion.Presencial,
            "VIRTUAL" => ModalidadSesion.Virtual,
            _ => Error.Funcional("E-GOB-MODALIDAD-SESION", "La modalidad de sesión indicada no es válida."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>gob_sesion.clase</c>.</summary>
    public string ClaseComoTexto() => Clase switch
    {
        ClaseSesion.Ordinaria => "ORDINARIA",
        ClaseSesion.Extraordinaria => "EXTRAORDINARIA",
        ClaseSesion.Informativa => "INFORMATIVA",
        _ => throw new InvalidOperationException("Clase de sesión no soportada."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>gob_sesion.modalidad</c>.</summary>
    public string ModalidadComoTexto() => Modalidad switch
    {
        ModalidadSesion.Presencial => "PRESENCIAL",
        ModalidadSesion.Virtual => "VIRTUAL",
        _ => throw new InvalidOperationException("Modalidad de sesión no soportada."),
    };
}
