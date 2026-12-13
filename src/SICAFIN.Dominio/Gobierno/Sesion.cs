using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Credito;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Socios;


namespace SICAFIN.Dominio.Gobierno;

/// <summary>Clase de sesión permitida por <c>gob_sesion.clase</c>.</summary>
public enum ClaseSesion
{
    /// <summary>Sesión ordinaria convocada según estatuto.</summary>
    Ordinaria,

    /// <summary>Sesión extraordinaria para asuntos específicos.</summary>
    Extraordinaria,

    /// <summary>Sesión informativa ante socios o representantes (<c>SEPS-2025-0148</c> Art. 20 c).</summary>
    Informativa,
}

/// <summary>Modalidad de realización permitida por <c>gob_sesion.modalidad</c>.</summary>
public enum ModalidadSesion
{
    /// <summary>Sesión presencial en sede institucional.</summary>
    Presencial,

    /// <summary>Sesión remota por videoconferencia.</summary>
    Virtual,
}

/// <summary>Materia de resolución permitida por <c>gob_resolucion_organo.materia</c>.</summary>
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

    /// <summary>Exclusión de socios (voto secreto obligatorio, Art. 33).</summary>
    Exclusion,

    /// <summary>Elección o remoción de directivos o representante legal (voto secreto obligatorio, Art. 33).</summary>
    Eleccion,

    /// <summary>Aprobación o reforma de reglamento interno.</summary>
    Reglamento,

    /// <summary>Otra resolución institucional debidamente motivada.</summary>
    Otra,
}

/// <summary>
/// Resolución adoptada dentro de una sesión de órgano con quórum válido y respaldada por acta
/// digital firmada (<c>gob_resolucion_organo</c>).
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
        Guid? archivoId,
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
        ArchivoActaId = archivoId == Guid.Empty ? null : archivoId;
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
    public Guid ArchivoId => ArchivoActaId.GetValueOrDefault();

    /// <summary>Referencia al acta cuando ya se adjuntó a la resolución del comité.</summary>
    public Guid? ArchivoActaId { get; }

    /// <summary>Indica si la presidencia ejerció voto dirimente expreso para resolver un empate (<c>SEPS-2025-0148</c> Art. 35).</summary>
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
        Guid? archivoId,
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
            "ELECCION" => MateriaResolucion.Eleccion,
            "REGLAMENTO" => MateriaResolucion.Reglamento,
            "OTRA" => MateriaResolucion.Otra,
            _ => Error.Funcional("E-GOB-MATERIA-RESOLUCION", "La materia indicada para la resolución no es válida."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>gob_resolucion_organo.materia</c>.</summary>
    public string MateriaComoTexto() => Materia switch
    {
        MateriaResolucion.AprobacionEeff => "APROBACION_EEFF",
        MateriaResolucion.Credito => "CREDITO",
        MateriaResolucion.Tasas => "TASAS",
        MateriaResolucion.Excedentes => "EXCEDENTES",
        MateriaResolucion.Auditor => "AUDITOR",
        MateriaResolucion.Exclusion => "EXCLUSION",
        MateriaResolucion.Eleccion => "ELECCION",
        MateriaResolucion.Reglamento => "REGLAMENTO",
        MateriaResolucion.Otra => "OTRA",
        _ => throw new InvalidOperationException("Materia de resolución no soportada."),
    };
}

/// <summary>
/// Raíz de agregado de una sesión de órgano institucional (<c>gob_sesion</c>;
/// ). Evalúa el quórum reglamentario
/// sobre los conteos de habilitados y presentes y autoriza la adopción de resoluciones.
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

    /// <summary>Total de integrantes o socios habilitados verificados por el secretario.</summary>
    public int SociosHabilitados { get; }

    /// <summary>Total de integrantes o socios presentes al instalar la sesión.</summary>
    public int Presentes { get; }

    /// <summary>Indica si la sesión alcanzó el quórum reglamentario.</summary>
    public bool Quorum { get; }

    /// <summary>Número de convocatoria (únicamente <c>1</c> o <c>2</c>).</summary>
    public int ConvocatoriaNumero { get; }

    /// <summary>
    /// Crea una sesión verificando sus invariantes y evaluando el quórum conforme a
    /// y <c>SEPS-2025-0148</c> Arts. 30 y 31 (más de la mitad de habilitados en primera y segunda convocatoria).
    /// Cuando no existe quórum (Flujo 2a), la creación sigue siendo exitosa con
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

        if (convocatoriaNumero is < 1 or > 2)
        {
            return Error.Funcional(
                "E-GOB-CONVOCATORIA-INVALIDA",
                "El número de convocatoria debe ser 1 (primera) o 2 (segunda).");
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
            // SEPS-2025-0148 Arts. 30 y 31: más de la mitad de habilitados en convocatoria 1 y 2.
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
    /// Adopta una resolución válida únicamente si la sesión no es informativa, contó con quórum
    /// cumple mayoría favorable de más de la mitad de presentes o voto
    /// dirimente explícito del presidente ante empate, voto secreto obligatorio
    /// en <see cref="MateriaResolucion.Exclusion"/> y <see cref="MateriaResolucion.Eleccion"/>
    /// y acta firmada digitalmente.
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

        var totalVotos = (long)votosFavor + votosContra + abstenciones;
        if (totalVotos == 0)
        {
            return Error.Funcional(
                "E-GOB-SIN-VOTACION",
                "La resolución requiere al menos un voto registrado en la sesión.");
        }

        if (totalVotos > Presentes)
        {
            return Error.Funcional(
                "E-GOB-VOTOS-EXCEDEN-PRESENTES",
                "La suma de votos a favor, en contra y abstenciones no puede superar los presentes.");
        }

        if (materia is MateriaResolucion.Exclusion or MateriaResolucion.Eleccion && !votoSecreto)
        {
            return Error.Funcional(
                "E-GOB-VOTO-SECRETO-REQUERIDO",
                "Las resoluciones de exclusión de socios y de elección o remoción de dignatarios requieren votación secreta.");
        }

        var empateDirimible = !OrganoEsUnipersonal
            && votosFavor > 0
            && votosFavor == votosContra
            && (long)(votosFavor + 1) * 2L > Presentes;

        if (votoDirimentePresidente)
        {
            if (!empateDirimible)
            {
                return Error.Funcional(
                    "E-GOB-VOTO-DIRIMENTE-NO-APLICA",
                    "El voto dirimente de la presidencia solo aplica ante empate efectivo en un órgano colegiado cuando permite superar la mitad de presentes.");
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

            if ((long)votosFavor * 2L <= Presentes || votosFavor <= votosContra)
            {
                return Error.Funcional(
                    "E-GOB-VOTACION-NO-APROBADA",
                    "La resolución solo puede adoptarse con el voto favorable de más de la mitad de los asistentes presentes.");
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
            votoDirimentePresidente);
    }

    /// <summary>
    /// Registra una resolución formal de materia <see cref="MateriaResolucion.Credito"/> adoptada en
    /// sesión con quórum (ya sea aprobatoria o denegatoria de una solicitud).
    /// </summary>
    public Resultado<ResolucionOrgano> AdoptarResolucionCredito(
        Guid resolucionId,
        string numero,
        string texto,
        int votosFavor,
        int votosContra,
        int abstenciones,
        bool votoSecreto = false,
        Guid? archivoActaId = null)
    {
        if (Clase == ClaseSesion.Informativa)
        {
            return Error.Funcional(
                "E-GOB-SESION-INFORMATIVA",
                "Una sesión informativa no puede emitir resoluciones de crédito.");
        }

        if (!Quorum)
        {
            return Error.Funcional(
                "E-GOB-SIN-QUORUM",
                "No se pueden adoptar resoluciones de crédito en una sesión sin quórum reglamentario.");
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

        var totalVotos = (long)votosFavor + votosContra + abstenciones;
        if (totalVotos == 0)
        {
            return Error.Funcional(
                "E-GOB-SIN-VOTACION",
                "La resolución de crédito requiere al menos un voto registrado en la sesión.");
        }

        if (totalVotos > Presentes)
        {
            return Error.Funcional(
                "E-GOB-VOTOS-EXCEDEN-PRESENTES",
                "La suma de votos a favor, en contra y abstenciones no puede superar los presentes.");
        }

        if (archivoActaId is { } idArchivo && idArchivo == Guid.Empty)
        {
            return Error.Funcional("E-GOB-ACTA-REQUERIDA", "El identificador del acta digital no es válido.");
        }

        return ResolucionOrgano.CrearInterna(
            resolucionId,
            SesionId,
            numeroLimpio,
            MateriaResolucion.Credito,
            textoLimpio,
            votosFavor,
            votosContra,
            abstenciones,
            votoSecreto,
            archivoActaId,
            votoDirimentePresidente: false);
    }

    /// <summary>
    /// Crea un cargo pendiente por multa estatutaria sobre un socio activo a partir de esta sesión
    /// y de un concepto de cargo vigente aprobado por resolución.
    /// </summary>
    public Resultado<CargoSocio> Multar(
        Socio socio,
        ConceptoCargo concepto,
        DateOnly fechaOperativa,
        CausalMultaSocio causal = CausalMultaSocio.Inasistencia,
        Dinero? montoBase = null,
        Guid? cargoSocioId = null)
    {
        if (SesionId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SESION-ID", "El identificador de la sesión es obligatorio.");
        }

        if (Clase == ClaseSesion.Informativa)
        {
            return Error.Funcional("E-GOB-SESION-INFORMATIVA", "Una sesión informativa no puede imponer multas.");
        }

        if (!Quorum)
        {
            return Error.Funcional("E-GOB-SIN-QUORUM", "Una sesión sin quórum no puede imponer multas.");
        }

        if (socio is null || socio.SocioId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-SOCIO-REQUERIDO", "El socio a multar es obligatorio.");
        }

        if (socio.Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-GOB-SOCIO-INACTIVO",
                "Solo se puede aplicar una multa a un socio en estado ACTIVO.");
        }

        if (concepto is null || concepto.ConceptoId == Guid.Empty)
        {
            return Error.Funcional("E-GOB-CONCEPTO-ID", "El concepto de multa es obligatorio.");
        }

        if (concepto.ResolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-GOB-CONCEPTO-SIN-RESOLUCION",
                "El concepto de multa debe estar aprobado mediante una resolución de órgano.");
        }

        if (!Enum.IsDefined(causal))
        {
            return Error.Funcional(
                "E-GOB-CAUSAL-MULTA",
                "La causal de la multa debe ser INASISTENCIA u OTRA_FALTA_ESTATUTO.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional("E-OP-FECHA-NO-ABIERTA", "La fecha operativa es obligatoria para generar la multa.");
        }

        if (!concepto.EstaVigenteEn(fechaOperativa))
        {
            return Error.Funcional(
                "E-GOB-CONCEPTO-NO-VIGENTE",
                "El concepto de multa indicado no se encuentra vigente en la fecha operativa actual.");
        }

        var monto = concepto.CalcularMonto(montoBase);
        if (monto.EsFallo)
        {
            return monto.Error;
        }

        return CargoSocio.CrearParaMulta(
            cargoSocioId ?? Guid.CreateVersion7(),
            socio.SocioId,
            concepto.ConceptoId,
            SesionId,
            fechaOperativa,
            monto.Valor,
            causal);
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
