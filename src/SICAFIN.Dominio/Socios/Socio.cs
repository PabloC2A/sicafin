using System.Globalization;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.GestionDocumental;


using SICAFIN.Dominio.Identidad;

using SICAFIN.Dominio.Institucion;


namespace SICAFIN.Dominio.Socios;

/// <summary>Estados permitidos de un socio (<c>per_socio.estado</c>; <c>ES-01 Socio</c>).</summary>
public enum EstadoSocio
{
    /// <summary>Socio activo habilitado para operar.</summary>
    Activo,

    /// <summary>Socio que se retiró voluntariamente.</summary>
    Retirado,

    /// <summary>Socio excluido por resolución de órgano competente.</summary>
    Excluido,

    /// <summary>Socio fallecido.</summary>
    Fallecido,
}

/// <summary>Causas de transición histórica en <c>per_socio_estado_hist.causa</c>.</summary>
public enum CausaCambioEstadoSocio
{
    /// <summary>Admisión inicial del socio.</summary>
    Admision,

    /// <summary>Retiro voluntario.</summary>
    Retiro,

    /// <summary>Exclusión resuelta por órgano competente.</summary>
    Exclusion,

    /// <summary>Pérdida del vínculo común institucional.</summary>
    PerdidaDeVinculo,

    /// <summary>Fallecimiento del socio.</summary>
    Fallecimiento,
}

/// <summary>
/// Verificación documentada del vínculo común de un socio (<c>per_verificacion_vinculo</c>;
/// <c>SCRUM-41 / CU-D3.3</c>).
/// </summary>
public sealed class VerificacionVinculo
{
    /// <summary>Longitud máxima de <c>per_verificacion_vinculo.evidencia</c>.</summary>
    public const int LongitudMaximaEvidencia = 2000;

    private VerificacionVinculo(
        Guid verificacionVinculoId,
        Guid socioId,
        Guid vinculoId,
        string evidencia,
        Guid? archivoId,
        Guid certificadoPor,
        DateOnly fecha,
        DateOnly proximaRevision)
    {
        VerificacionVinculoId = verificacionVinculoId;
        SocioId = socioId;
        VinculoId = vinculoId;
        Evidencia = evidencia;
        ArchivoId = archivoId;
        CertificadoPor = certificadoPor;
        Fecha = fecha;
        ProximaRevision = proximaRevision;
    }

    /// <summary>Identificador único de la verificación (<c>per_verificacion_vinculo.verificacion_vinculo_id</c>).</summary>
    public Guid VerificacionVinculoId { get; }

    /// <summary>Identificador del socio verificado.</summary>
    public Guid SocioId { get; }

    /// <summary>Identificador del vínculo común institucional (<c>reg_vinculo_comun.vinculo_id</c>).</summary>
    public Guid VinculoId { get; }

    /// <summary>Descripción de evidencia y referencia documental de la solicitud.</summary>
    public string Evidencia { get; }

    /// <summary>Respaldo digital archivado de la evidencia (<c>cmp_archivo_digital.archivo_id</c>).</summary>
    public Guid? ArchivoId { get; }

    /// <summary>Dignatario vigente que certifica la verificación (<c>gob_dignatario.dignatario_id</c>).</summary>
    public Guid CertificadoPor { get; }

    /// <summary>Fecha de verificación del vínculo.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Fecha límite de la próxima revisión periódica.</summary>
    public DateOnly ProximaRevision { get; }

    /// <summary>Crea una nueva verificación de vínculo común validando sus invariantes.</summary>
    public static Resultado<VerificacionVinculo> Crear(
        Guid verificacionVinculoId,
        Guid socioId,
        Guid vinculoId,
        string evidencia,
        Guid? archivoId,
        Guid certificadoPor,
        DateOnly fecha,
        DateOnly proximaRevision)
    {
        if (verificacionVinculoId == Guid.Empty || socioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-VERIFICACION-ID",
                "El identificador de la verificación y del socio es obligatorio.");
        }

        if (vinculoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-VINCULO-REQUERIDO",
                "El identificador del vínculo común es obligatorio.");
        }

        var evidenciaLimpia = evidencia?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(evidenciaLimpia) || evidenciaLimpia.Length > LongitudMaximaEvidencia)
        {
            return Error.Funcional(
                "E-PER-EVIDENCIA-VINCULO",
                "La descripción de la evidencia del vínculo común es obligatoria y no debe superar 2000 caracteres.");
        }

        if (archivoId is { } idArchivo && idArchivo == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-ARCHIVO-ID",
                "El identificador del archivo digital de evidencia no puede ser vacío.");
        }

        if (certificadoPor == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-DIGNATARIO-CERTIFICADOR",
                "Debe indicarse el dignatario vigente que certifica el vínculo común.");
        }

        if (fecha == default || proximaRevision == default || proximaRevision < fecha)
        {
            return Error.Funcional(
                "E-PER-VINCULO-REVISION",
                "La fecha de próxima revisión del vínculo no puede ser anterior a la fecha de verificación.");
        }

        return new VerificacionVinculo(
            verificacionVinculoId,
            socioId,
            vinculoId,
            evidenciaLimpia,
            archivoId,
            certificadoPor,
            fecha,
            proximaRevision);
    }

    /// <summary>Reconstruye una verificación persistida en <c>per_verificacion_vinculo</c>.</summary>
    public static VerificacionVinculo Reconstruir(
        Guid verificacionVinculoId,
        Guid socioId,
        Guid vinculoId,
        string evidencia,
        Guid? archivoId,
        Guid certificadoPor,
        DateOnly fecha,
        DateOnly proximaRevision) =>
        new(
            verificacionVinculoId,
            socioId,
            vinculoId,
            evidencia,
            archivoId,
            certificadoPor,
            fecha,
            proximaRevision);
}

/// <summary>
/// Registro inmutable del historial de estados del socio (<c>per_socio_estado_hist</c>;
/// <c>SCRUM-41 / CU-D3.3</c>).
/// </summary>
public sealed class HistorialEstadoSocio
{
    private HistorialEstadoSocio(
        Guid histId,
        Guid socioId,
        EstadoSocio estadoAnterior,
        EstadoSocio estadoNuevo,
        CausaCambioEstadoSocio causa,
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid? resolucionId)
    {
        HistId = histId;
        SocioId = socioId;
        EstadoAnterior = estadoAnterior;
        EstadoNuevo = estadoNuevo;
        Causa = causa;
        FechaSolicitud = fechaSolicitud;
        FechaEfecto = fechaEfecto;
        ResolucionId = resolucionId;
    }

    /// <summary>Identificador del asiento histórico (<c>per_socio_estado_hist.hist_id</c>).</summary>
    public Guid HistId { get; }

    /// <summary>Identificador del socio.</summary>
    public Guid SocioId { get; }

    /// <summary>Estado anterior registrado en la transición.</summary>
    public EstadoSocio EstadoAnterior { get; }

    /// <summary>Estado resultante de la transición.</summary>
    public EstadoSocio EstadoNuevo { get; }

    /// <summary>Causa normativa de la transición.</summary>
    public CausaCambioEstadoSocio Causa { get; }

    /// <summary>Fecha de la solicitud que motivó el movimiento.</summary>
    public DateOnly FechaSolicitud { get; }

    /// <summary>Fecha efectiva del cambio de estado.</summary>
    public DateOnly FechaEfecto { get; }

    /// <summary>Resolución del órgano directivo vinculada cuando aplica (<c>gob_resolucion_organo.resolucion_id</c>).</summary>
    public Guid? ResolucionId { get; }

    /// <summary>Crea un asiento histórico validando sus fechas y referencias.</summary>
    public static Resultado<HistorialEstadoSocio> Crear(
        Guid histId,
        Guid socioId,
        EstadoSocio estadoAnterior,
        EstadoSocio estadoNuevo,
        CausaCambioEstadoSocio causa,
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid? resolucionId)
    {
        if (histId == Guid.Empty || socioId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-HISTORIAL-ID",
                "El identificador del historial y del socio es obligatorio.");
        }

        if (fechaSolicitud == default || fechaEfecto == default || fechaEfecto < fechaSolicitud)
        {
            return Error.Funcional(
                "E-PER-FECHA-SOLICITUD",
                "La fecha de solicitud no puede ser posterior a la fecha efectiva.");
        }

        if (causa == CausaCambioEstadoSocio.Admision && resolucionId is not { Version: > 0 })
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La admisión del socio requiere la resolución del órgano directivo.");
        }

        if (causa is CausaCambioEstadoSocio.Exclusion or CausaCambioEstadoSocio.PerdidaDeVinculo
            && (resolucionId is null || resolucionId.Value == Guid.Empty))
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La exclusión del socio requiere la resolución del órgano competente.");
        }

        return new HistorialEstadoSocio(
            histId,
            socioId,
            estadoAnterior,
            estadoNuevo,
            causa,
            fechaSolicitud,
            fechaEfecto,
            resolucionId);
    }

    /// <summary>Reconstruye un asiento histórico persistido en <c>per_socio_estado_hist</c>.</summary>
    public static HistorialEstadoSocio Reconstruir(
        Guid histId,
        Guid socioId,
        EstadoSocio estadoAnterior,
        EstadoSocio estadoNuevo,
        CausaCambioEstadoSocio causa,
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid? resolucionId) =>
        new(
            histId,
            socioId,
            estadoAnterior,
            estadoNuevo,
            causa,
            fechaSolicitud,
            fechaEfecto,
            resolucionId);
}

/// <summary>Resultado de verificar precondiciones de baja para un socio garante (<c>SCRUM-76</c>).</summary>
public sealed record EvaluacionGarantiaBaja(
    bool EsGaranteVigente,
    bool RetenerAhorroEnLiquidacion);

/// <summary>
/// Raíz de agregado <c>Socio</c> (<c>per_socio</c>; <c>SCRUM-41 / CU-D3.3</c>, <c>SCRUM-76 / CU-D3.5</c>, <c>ES-01</c>).
/// </summary>
public sealed class Socio
{
    /// <summary>Longitud máxima de <c>per_socio.numero_socio</c>.</summary>
    public const int LongitudMaximaNumeroSocio = 200;

    /// <summary>Longitud máxima de <c>per_socio.motivo_salida</c>.</summary>
    public const int LongitudMaximaMotivoSalida = 30;

    private readonly List<VerificacionVinculo> _verificacionVinculos = [];
    private readonly List<HistorialEstadoSocio> _historialEstados = [];

    private Socio(
        Guid socioId,
        Guid personaId,
        string numeroSocio,
        DateOnly fechaIngreso,
        DateOnly? fechaSalida,
        string? motivoSalida,
        EstadoSocio estado,
        bool esFundador)
    {
        SocioId = socioId;
        PersonaId = personaId;
        NumeroSocio = numeroSocio;
        FechaIngreso = fechaIngreso;
        FechaSalida = fechaSalida;
        MotivoSalida = motivoSalida;
        Estado = estado;
        EsFundador = esFundador;
    }

    /// <summary>Identificador único del socio (<c>per_socio.socio_id</c>).</summary>
    public Guid SocioId { get; }

    /// <summary>Identificador de la persona natural socia (<c>per_socio.persona_id</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Código correlativo determinista del socio (<c>SOC-000001</c>).</summary>
    public string NumeroSocio { get; }

    /// <summary>Fecha operativa de ingreso como socio.</summary>
    public DateOnly FechaIngreso { get; }

    /// <summary>Fecha de salida cuando deja de estar activo.</summary>
    public DateOnly? FechaSalida { get; private set; }

    /// <summary>Motivo de salida cuando deja de estar activo.</summary>
    public string? MotivoSalida { get; private set; }

    /// <summary>Estado vigente del socio según <c>ES-01 Socio</c>.</summary>
    public EstadoSocio Estado { get; private set; }

    /// <summary>Indica si el socio pertenece al grupo fundador de la caja.</summary>
    public bool EsFundador { get; }

    /// <summary>Verificaciones de vínculo común asociadas al socio.</summary>
    public IReadOnlyList<VerificacionVinculo> VerificacionVinculos => _verificacionVinculos.AsReadOnly();

    /// <summary>Historial inmutable de estados del socio.</summary>
    public IReadOnlyList<HistorialEstadoSocio> HistorialEstados => _historialEstados.AsReadOnly();

    /// <summary>Formatea el número correlativo determinista de socio (<c>SOC-000001</c>).</summary>
    public static Resultado<string> FormatearNumeroSocio(long correlativo) =>
        correlativo < 1
            ? Error.Funcional("E-PER-NUMERO-SOCIO", "El correlativo del número de socio debe ser mayor o igual a uno.")
            : string.Create(CultureInfo.InvariantCulture, $"SOC-{correlativo:D6}");

    /// <summary>
    /// Admite una persona natural como socio <c>ACTIVO</c> verificando vínculo común vigente y
    /// compatible con el tipo de caja, respaldos digitales archivados, resolución del órgano
    /// directivo y dignatario certificador (<c>Socio.admitir</c>; <c>SCRUM-41 / CU-D3.3</c>).
    /// </summary>
    public static Resultado<Socio> Admitir(
        Guid socioId,
        Persona persona,
        string numeroSocio,
        DateOnly fechaIngreso,
        DateOnly fechaSolicitud,
        DateOnly proximaRevisionVinculo,
        TipoEntidadInstitucion tipoEntidad,
        VinculoComun vinculoComun,
        ArchivoDigital solicitudFirmada,
        ArchivoDigital evidenciaVinculo,
        string? descripcionEvidencia,
        Guid certificadoPorDignatarioId,
        Guid resolucionId,
        bool esFundador = false)
    {
        if (socioId == Guid.Empty)
        {
            return Error.Funcional("E-PER-SOCIO-ID", "El identificador del socio es obligatorio.");
        }

        if (persona is null)
        {
            return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
        }

        // JPRF Art. 306 / trg_per_socio__persona_natural (regla replicada en dominio, ADR-034).
        if (!string.Equals(persona.TipoPersona, "N", StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigosError.Per001,
                "Solo una persona natural puede ser socia. Revise el tipo de persona seleccionada.");
        }

        var numeroLimpio = numeroSocio?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(numeroLimpio) || numeroLimpio.Length > LongitudMaximaNumeroSocio)
        {
            return Error.Funcional(
                "E-PER-NUMERO-SOCIO",
                "El número de socio es obligatorio y no debe superar 200 caracteres.");
        }

        if (fechaIngreso == default)
        {
            return Error.Funcional("E-PER-FECHA-INGRESO", "La fecha de ingreso del socio es obligatoria.");
        }

        if (vinculoComun is null)
        {
            return Error.Funcional(
                "E-PER-VINCULO-NO-VIGENTE",
                "La caja debe tener un vínculo común vigente configurado antes de admitir socios.");
        }

        if (vinculoComun.VigenteDesde > fechaIngreso
            || (vinculoComun.VigenteHasta is { } hasta && hasta < fechaIngreso))
        {
            return Error.Funcional(
                "E-PER-VINCULO-NO-VIGENTE",
                "El vínculo común seleccionado no se encuentra vigente en la fecha de admisión.");
        }

        var vinculoCompatible = tipoEntidad == TipoEntidadInstitucion.Comunal
            ? vinculoComun.Tipo == TipoVinculoComun.Geografico
            : vinculoComun.Tipo != TipoVinculoComun.Geografico;
        if (!vinculoCompatible)
        {
            return Error.Funcional(
                CodigosError.Reg002,
                tipoEntidad == TipoEntidadInstitucion.Comunal
                    ? "Una caja comunal solo admite socios bajo vínculo común geográfico (SEPS-2025-0148 Art. 4)."
                    : "Una caja de ahorro requiere un vínculo común gremial, institucional, laboral, familiar, barrial o cooperativa no AyC (SEPS-2025-0148 Art. 5).");
        }

        if (solicitudFirmada is null || solicitudFirmada.TipoDocumental != TipoDocumental.Formulario)
        {
            return Error.Funcional(
                "E-PER-SOLICITUD-REQUERIDA",
                "Debe adjuntar la solicitud de ingreso firmada como documento de tipo FORMULARIO.");
        }

        if (evidenciaVinculo is null || evidenciaVinculo.TipoDocumental != TipoDocumental.Evidencia)
        {
            return Error.Funcional(
                "E-PER-EVIDENCIA-REQUERIDA",
                "Debe adjuntar la evidencia del vínculo común como documento de tipo EVIDENCIA.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La admisión del socio requiere la resolución del órgano directivo.");
        }

        var textoEvidencia = ComponerEvidenciaVinculo(
            vinculoComun,
            solicitudFirmada.ArchivoId,
            descripcionEvidencia);

        var socio = new Socio(
            socioId,
            persona.PersonaId,
            numeroLimpio,
            fechaIngreso,
            fechaSalida: null,
            motivoSalida: null,
            EstadoSocio.Activo,
            esFundador);

        var verificacion = VerificacionVinculo.Crear(
            Guid.CreateVersion7(),
            socio.SocioId,
            vinculoComun.VinculoId,
            textoEvidencia,
            evidenciaVinculo.ArchivoId,
            certificadoPorDignatarioId,
            fechaIngreso,
            proximaRevisionVinculo);
        if (verificacion.EsFallo)
        {
            return verificacion.Error;
        }

        var historial = HistorialEstadoSocio.Crear(
            Guid.CreateVersion7(),
            socio.SocioId,
            EstadoSocio.Activo,
            EstadoSocio.Activo,
            CausaCambioEstadoSocio.Admision,
            fechaSolicitud,
            fechaIngreso,
            resolucionId);
        if (historial.EsFallo)
        {
            return historial.Error;
        }

        socio._verificacionVinculos.Add(verificacion.Valor);
        socio._historialEstados.Add(historial.Valor);
        return socio;
    }

    /// <summary>
    /// Verifica las precondiciones operativas de baja del socio: estado <c>ACTIVO</c>, ausencia de
    /// cargo de dignatario en funciones (CA-2 / Flujo 2a) y regla institucional cuando es garante de
    /// créditos vigentes (CA-3 / Flujo 2b; <c>SCRUM-76 / CU-D3.5</c>).
    /// </summary>
    public Resultado<EvaluacionGarantiaBaja> VerificarPrecondicionesBaja(
        bool esDignatarioEnFunciones,
        int creditosGarantizadosVigentes,
        ReglaSocioGarante reglaSocioGarante)
    {
        if (Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede darse de baja.");
        }

        if (esDignatarioEnFunciones)
        {
            return Error.Funcional(
                "E-PER-DIGNATARIO-EN-FUNCIONES",
                "El socio es dignatario en funciones. Debe cesarlo previamente mediante CU-D4.1 antes de darlo de baja.");
        }

        if (creditosGarantizadosVigentes < 0)
        {
            return Error.Funcional(
                "E-PER-GARANTIAS-INVALIDAS",
                "El conteo de créditos garantizados vigentes no puede ser negativo.");
        }

        if (creditosGarantizadosVigentes > 0)
        {
            if (reglaSocioGarante == ReglaSocioGarante.RechazarBaja)
            {
                return Error.Funcional(
                    "E-PER-SOCIO-GARANTE-VIGENTE",
                    "El socio es garante de créditos vigentes y la política institucional (RECHAZAR_BAJA) impide darlo de baja mientras subsistan garantías activas.");
            }

            return new EvaluacionGarantiaBaja(EsGaranteVigente: true, RetenerAhorroEnLiquidacion: true);
        }

        return new EvaluacionGarantiaBaja(EsGaranteVigente: false, RetenerAhorroEnLiquidacion: false);
    }

    /// <summary>
    /// Registra el retiro voluntario del socio activo con su solicitud respaldada y agrega el
    /// asiento inmutable en <c>per_socio_estado_hist</c> (<c>Socio.retirar</c>; <c>SCRUM-76 / CU-D3.5</c>).
    /// </summary>
    public Resultado<HistorialEstadoSocio> Retirar(
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid solicitudArchivoId,
        string? motivoSalida = null,
        Guid? resolucionId = null)
    {
        if (solicitudArchivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-SOLICITUD-RETIRO-REQUERIDA",
                "El retiro voluntario requiere adjuntar o referenciar la solicitud de retiro del socio.");
        }

        return AplicarBaja(
            EstadoSocio.Retirado,
            CausaCambioEstadoSocio.Retiro,
            fechaSolicitud,
            fechaEfecto,
            string.IsNullOrWhiteSpace(motivoSalida) ? "RETIRO_VOLUNTARIO" : motivoSalida,
            resolucionId);
    }

    /// <summary>
    /// Registra la exclusión del socio activo (o por pérdida de vínculo común) respaldada en una
    /// resolución del órgano competente y agrega el asiento inmutable en <c>per_socio_estado_hist</c>
    /// (<c>Socio.excluir</c>; <c>SCRUM-76 / CU-D3.5</c>).
    /// </summary>
    public Resultado<HistorialEstadoSocio> Excluir(
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid resolucionId,
        bool porPerdidaDeVinculo = false,
        string? motivoSalida = null)
    {
        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La exclusión del socio requiere una resolución del órgano competente.");
        }

        var causa = porPerdidaDeVinculo
            ? CausaCambioEstadoSocio.PerdidaDeVinculo
            : CausaCambioEstadoSocio.Exclusion;
        var motivoDefecto = porPerdidaDeVinculo ? "PERDIDA_DE_VINCULO" : "EXCLUSION";

        return AplicarBaja(
            EstadoSocio.Excluido,
            causa,
            fechaSolicitud,
            fechaEfecto,
            string.IsNullOrWhiteSpace(motivoSalida) ? motivoDefecto : motivoSalida,
            resolucionId);
    }

    /// <summary>
    /// Registra la baja por fallecimiento del socio activo respaldada con el acta de defunción y
    /// agrega el asiento inmutable en <c>per_socio_estado_hist</c>
    /// (<c>Socio.registrarFallecimiento</c>; <c>SCRUM-76 / CU-D3.5</c>).
    /// </summary>
    public Resultado<HistorialEstadoSocio> RegistrarFallecimiento(
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid actaArchivoId,
        string? motivoSalida = null,
        Guid? resolucionId = null)
    {
        if (actaArchivoId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-ACTA-FALLECIMIENTO-REQUERIDA",
                "El registro de fallecimiento requiere adjuntar o referenciar el acta de defunción.");
        }

        return AplicarBaja(
            EstadoSocio.Fallecido,
            CausaCambioEstadoSocio.Fallecimiento,
            fechaSolicitud,
            fechaEfecto,
            string.IsNullOrWhiteSpace(motivoSalida) ? "FALLECIMIENTO" : motivoSalida,
            resolucionId);
    }

    /// <summary>
    /// Genera la liquidación de haberes de un socio previamente dado de baja (<c>RETIRADO</c>,
    /// <c>EXCLUIDO</c> o <c>FALLECIDO</c>) compensando deudas, cargos y retenciones por garantía
    /// (<c>Socio.liquidarHaberes</c>; <c>SCRUM-77 / CU-D3.6</c>).
    /// </summary>
    public Resultado<LiquidacionHaberes> LiquidarHaberes(
        Guid liquidacionId,
        DateOnly fechaOperativa,
        Dinero saldoAhorro,
        Dinero interesPendiente,
        Dinero deudaCreditos,
        Dinero deudaCargos,
        Dinero retencionGarantia,
        int plazoDiasEstatuto = LiquidacionHaberes.PlazoEstatutoDefectoDias)
    {
        if (Estado == EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-ACTIVO-NO-LIQUIDABLE",
                "Solo se pueden liquidar haberes de un socio previamente dado de baja (CU-D3.5).");
        }

        if (plazoDiasEstatuto < 0)
        {
            return Error.Funcional(
                "E-PER-LIQ-PLAZO-INVALIDO",
                "El plazo de liquidación del estatuto no puede ser negativo.");
        }

        var fechaPerdida = FechaSalida ?? fechaOperativa;
        if (fechaPerdida == default)
        {
            return Error.Funcional(
                "E-PER-LIQ-FECHA-PERDIDA",
                "Debe registrarse una fecha válida de pérdida de calidad de socio.");
        }

        var fechaLimite = fechaPerdida.AddDays(plazoDiasEstatuto);
        return LiquidacionHaberes.Crear(
            liquidacionId,
            SocioId,
            fechaPerdida,
            saldoAhorro,
            interesPendiente,
            deudaCreditos,
            deudaCargos,
            retencionGarantia,
            fechaLimite);
    }

    private Resultado<HistorialEstadoSocio> AplicarBaja(
        EstadoSocio estadoNuevo,
        CausaCambioEstadoSocio causa,
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        string motivoSalida,
        Guid? resolucionId)
    {
        if (Estado != EstadoSocio.Activo)
        {
            return Error.Funcional(
                "E-PER-SOCIO-NO-ACTIVO",
                "Solo un socio en estado ACTIVO puede darse de baja.");
        }

        if (fechaEfecto == default || fechaEfecto < FechaIngreso)
        {
            return Error.Funcional(
                "E-PER-FECHA-SALIDA",
                "La fecha efectiva de baja no puede ser anterior a la fecha de ingreso del socio.");
        }

        var motivoLimpio = motivoSalida.Trim();
        if (string.IsNullOrEmpty(motivoLimpio) || motivoLimpio.Length > LongitudMaximaMotivoSalida)
        {
            return Error.Funcional(
                "E-PER-MOTIVO-SALIDA",
                "El motivo de salida es obligatorio y no debe superar 30 caracteres.");
        }

        if (resolucionId is { } rid && rid == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "El identificador de la resolución no puede ser vacío.");
        }

        var historial = HistorialEstadoSocio.Crear(
            Guid.CreateVersion7(),
            SocioId,
            Estado,
            estadoNuevo,
            causa,
            fechaSolicitud,
            fechaEfecto,
            resolucionId);
        if (historial.EsFallo)
        {
            return historial.Error;
        }

        Estado = estadoNuevo;
        FechaSalida = fechaEfecto;
        MotivoSalida = motivoLimpio;
        _historialEstados.Add(historial.Valor);
        return historial.Valor;
    }

    /// <summary>Reconstruye un agregado <see cref="Socio"/> desde almacenamiento confiable.</summary>
    public static Socio Reconstruir(
        Guid socioId,
        Guid personaId,
        string numeroSocio,
        DateOnly fechaIngreso,
        DateOnly? fechaSalida,
        string? motivoSalida,
        EstadoSocio estado,
        bool esFundador,
        IEnumerable<VerificacionVinculo>? verificaciones = null,
        IEnumerable<HistorialEstadoSocio>? historial = null)
    {
        var socio = new Socio(
            socioId,
            personaId,
            numeroSocio,
            fechaIngreso,
            fechaSalida,
            motivoSalida,
            estado,
            esFundador);

        if (verificaciones is not null)
        {
            socio._verificacionVinculos.AddRange(verificaciones);
        }

        if (historial is not null)
        {
            socio._historialEstados.AddRange(historial);
        }

        return socio;
    }

    /// <summary>Convierte texto canónico hacia <see cref="EstadoSocio"/>.</summary>
    public static Resultado<EstadoSocio> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ACTIVO" => EstadoSocio.Activo,
            "RETIRADO" => EstadoSocio.Retirado,
            "EXCLUIDO" => EstadoSocio.Excluido,
            "FALLECIDO" => EstadoSocio.Fallecido,
            _ => Error.Funcional("E-PER-ESTADO-SOCIO", "El estado del socio indicado no es válido."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>per_socio.estado</c>.</summary>
    public static string EstadoComoTexto(EstadoSocio estado) => estado switch
    {
        EstadoSocio.Activo => "ACTIVO",
        EstadoSocio.Retirado => "RETIRADO",
        EstadoSocio.Excluido => "EXCLUIDO",
        EstadoSocio.Fallecido => "FALLECIDO",
        _ => throw new InvalidOperationException("Estado de socio no soportado."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>per_socio.estado</c>.</summary>
    public string EstadoComoTexto() => EstadoComoTexto(Estado);

    /// <summary>Convierte texto canónico hacia <see cref="CausaCambioEstadoSocio"/>.</summary>
    public static Resultado<CausaCambioEstadoSocio> ParsearCausa(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "ADMISION" => CausaCambioEstadoSocio.Admision,
            "RETIRO" => CausaCambioEstadoSocio.Retiro,
            "EXCLUSION" => CausaCambioEstadoSocio.Exclusion,
            "PERDIDA_DE_VINCULO" => CausaCambioEstadoSocio.PerdidaDeVinculo,
            "FALLECIMIENTO" => CausaCambioEstadoSocio.Fallecimiento,
            _ => Error.Funcional("E-PER-CAUSA-ESTADO", "La causa de cambio de estado del socio no es válida."),
        };

    /// <summary>Devuelve el literal canónico persistido en <c>per_socio_estado_hist.causa</c>.</summary>
    public static string CausaComoTexto(CausaCambioEstadoSocio causa) => causa switch
    {
        CausaCambioEstadoSocio.Admision => "ADMISION",
        CausaCambioEstadoSocio.Retiro => "RETIRO",
        CausaCambioEstadoSocio.Exclusion => "EXCLUSION",
        CausaCambioEstadoSocio.PerdidaDeVinculo => "PERDIDA_DE_VINCULO",
        CausaCambioEstadoSocio.Fallecimiento => "FALLECIMIENTO",
        _ => throw new InvalidOperationException("Causa de cambio de estado no soportada."),
    };

    private static string ComponerEvidenciaVinculo(
        VinculoComun vinculoComun,
        Guid solicitudArchivoId,
        string? descripcionEvidencia)
    {
        var detalleBase = string.IsNullOrWhiteSpace(descripcionEvidencia)
            ? $"Vínculo {vinculoComun.TipoComoTexto()} respaldado con {vinculoComun.DocumentoLegal}"
            : descripcionEvidencia.Trim();

        var sufijoSolicitud = $" [solicitud_archivo_id={solicitudArchivoId:D}]";
        var maximoDetalle = VerificacionVinculo.LongitudMaximaEvidencia - sufijoSolicitud.Length;
        if (detalleBase.Length > maximoDetalle)
        {
            detalleBase = detalleBase[..maximoDetalle];
        }

        return string.Concat(detalleBase, sufijoSolicitud);
    }
}
