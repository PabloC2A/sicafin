using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>
/// Oficial de cumplimiento titular o temporal de la caja (<c>pla_oficial_cumplimiento</c>;
/// Flujo 3a, <c>SEPS-2025-0174</c> Arts. 20, 21, 24, 25, 26 y 32,
/// <c>JPRF-T-2025-0158</c> Art. 27).
/// </summary>
public sealed class OficialCumplimiento
{
    /// <summary>Longitud máxima de <c>numero_calificacion_seps</c>.</summary>
    public const int LongitudMaximaCalificacionSeps = 200;

    /// <summary>Longitud máxima de <c>codigo_uafe</c>.</summary>
    public const int LongitudMaximaCodigoUafe = 20;

    private OficialCumplimiento(
        Guid oficialId,
        Guid contraparteId,
        string modalidad,
        string calidad,
        Guid resolucionDesignacionId,
        string numeroCalificacionSeps,
        DateOnly fechaCalificacion,
        DateOnly? vigenciaHasta,
        string codigoUafe,
        int horasCapacitacionPla,
        DateOnly? fechaVerificacionImpedimentos,
        DateOnly? fechaSeparacion,
        Guid? archivoInformeFinId,
        DateOnly? fechaAvisoSalidaSeps,
        Guid? archivoAvisoSalidaSepsId,
        DateOnly? fechaAvisoSalidaUafe,
        Guid? archivoAvisoSalidaUafeId)
    {
        OficialId = oficialId;
        ContraparteId = contraparteId;
        Modalidad = modalidad;
        Calidad = calidad;
        ResolucionDesignacionId = resolucionDesignacionId;
        NumeroCalificacionSeps = numeroCalificacionSeps;
        FechaCalificacion = fechaCalificacion;
        VigenciaHasta = vigenciaHasta;
        CodigoUafe = codigoUafe;
        HorasCapacitacionPla = horasCapacitacionPla;
        FechaVerificacionImpedimentos = fechaVerificacionImpedimentos;
        FechaSeparacion = fechaSeparacion;
        ArchivoInformeFinId = archivoInformeFinId;
        FechaAvisoSalidaSeps = fechaAvisoSalidaSeps;
        ArchivoAvisoSalidaSepsId = archivoAvisoSalidaSepsId;
        FechaAvisoSalidaUafe = fechaAvisoSalidaUafe;
        ArchivoAvisoSalidaUafeId = archivoAvisoSalidaUafeId;
    }

    /// <summary>Identificador único del registro (<c>pla_oficial_cumplimiento.oficial_id</c>).</summary>
    public Guid OficialId { get; }

    /// <summary>Identificador de la contraparte asociada (<c>pla_contraparte.contraparte_id</c>).</summary>
    public Guid ContraparteId { get; }

    /// <summary>Modalidad de ejercicio: <c>INTERNO</c> o <c>TERCERIZADO</c>.</summary>
    public string Modalidad { get; }

    /// <summary>Calidad de designación: <c>TITULAR</c> o <c>TEMPORAL</c>.</summary>
    public string Calidad { get; }

    /// <summary>Resolución del órgano que designa al oficial (<c>gob_resolucion_organo.resolucion_id</c>).</summary>
    public Guid ResolucionDesignacionId { get; }

    /// <summary>Número de calificación emitido por la SEPS.</summary>
    public string NumeroCalificacionSeps { get; }

    /// <summary>Fecha de calificación otorgada por la SEPS.</summary>
    public DateOnly FechaCalificacion { get; }

    /// <summary>Fecha límite de vigencia de la calificación SEPS.</summary>
    public DateOnly? VigenciaHasta { get; }

    /// <summary>Código de registro asignado por la UAFE.</summary>
    public string CodigoUafe { get; }

    /// <summary>Horas de capacitación PLA acreditadas al momento de la designación.</summary>
    public int HorasCapacitacionPla { get; }

    /// <summary>Fecha de verificación anual de inexistencia de impedimentos (constancia clase B).</summary>
    public DateOnly? FechaVerificacionImpedimentos { get; }

    /// <summary>Fecha de separación definitiva cuando cesa como oficial vigente.</summary>
    public DateOnly? FechaSeparacion { get; private set; }

    /// <summary>Archivo digital del informe de fin de gestión cuando se registra.</summary>
    public Guid? ArchivoInformeFinId { get; private set; }

    /// <summary>Fecha de aviso de salida remitido a la SEPS.</summary>
    public DateOnly? FechaAvisoSalidaSeps { get; private set; }

    /// <summary>Archivo digital del aviso de salida a la SEPS.</summary>
    public Guid? ArchivoAvisoSalidaSepsId { get; private set; }

    /// <summary>Fecha de aviso de salida remitido a la UAFE.</summary>
    public DateOnly? FechaAvisoSalidaUafe { get; private set; }

    /// <summary>Archivo digital del aviso de salida a la UAFE.</summary>
    public Guid? ArchivoAvisoSalidaUafeId { get; private set; }

    /// <summary>Indica si el oficial continúa vigente (<c>fecha_separacion IS NULL</c>).</summary>
    public bool EstaVigente => FechaSeparacion is null;

    /// <summary>Valida y normaliza la modalidad del oficial de cumplimiento.</summary>
    public static Resultado<string> ValidarModalidad(string? modalidad) =>
        (modalidad?.Trim().ToUpperInvariant()) switch
        {
            "INTERNO" => "INTERNO",
            "TERCERIZADO" => "TERCERIZADO",
            _ => Error.Funcional("E-PLA-OC-MODALIDAD", "La modalidad del oficial de cumplimiento debe ser INTERNO o TERCERIZADO."),
        };

    /// <summary>Valida y normaliza la calidad del oficial de cumplimiento.</summary>
    public static Resultado<string> ValidarCalidad(string? calidad) =>
        (calidad?.Trim().ToUpperInvariant()) switch
        {
            "TITULAR" => "TITULAR",
            "TEMPORAL" => "TEMPORAL",
            _ => Error.Funcional("E-PLA-OC-CALIDAD", "La calidad del oficial de cumplimiento debe ser TITULAR o TEMPORAL."),
        };

    /// <summary>
    /// Crea y valida una nueva designación de oficial de cumplimiento calculando la vigencia
    /// de calificación SEPS con los meses del parámetro <c>VIGENCIA_CALIFICACION_OC</c>.
    /// </summary>
    public static Resultado<OficialCumplimiento> Designar(
        Guid oficialId,
        Guid contraparteId,
        string? modalidad,
        string? calidad,
        Guid resolucionDesignacionId,
        string? numeroCalificacionSeps,
        DateOnly fechaCalificacion,
        int mesesVigenciaCalificacion,
        string? codigoUafe,
        int horasCapacitacionPla = 0,
        DateOnly? fechaVerificacionImpedimentos = null)
    {
        if (oficialId == Guid.Empty || contraparteId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-OC-DATOS", "Los identificadores del oficial y su contraparte son obligatorios.");
        }

        if (resolucionDesignacionId == Guid.Empty)
        {
            return Error.Funcional("E-PLA-OC-RESOLUCION", "La resolución del órgano que designa al oficial de cumplimiento es obligatoria.");
        }

        var modalidadValida = ValidarModalidad(modalidad);
        if (modalidadValida.EsFallo)
        {
            return modalidadValida.Error;
        }

        var calidadValida = ValidarCalidad(calidad);
        if (calidadValida.EsFallo)
        {
            return calidadValida.Error;
        }

        var calificacionValida = TextoObligatorio.Validar(
            numeroCalificacionSeps,
            LongitudMaximaCalificacionSeps,
            "E-PLA-OC-CALIFICACION-SEPS",
            "el número de calificación de la SEPS");
        if (calificacionValida.EsFallo)
        {
            return calificacionValida.Error;
        }

        if (fechaCalificacion == default)
        {
            return Error.Funcional("E-PLA-OC-FECHA-CALIFICACION", "La fecha de calificación de la SEPS es obligatoria.");
        }

        if (mesesVigenciaCalificacion <= 0)
        {
            return Error.Funcional("E-REG-PARAMETRO-INVALIDO", "La vigencia de calificación del oficial debe ser mayor a cero meses.");
        }

        var codigoUafeValido = TextoObligatorio.Validar(
            codigoUafe,
            LongitudMaximaCodigoUafe,
            "E-PLA-OC-CODIGO-UAFE",
            "el código UAFE");
        if (codigoUafeValido.EsFallo)
        {
            return codigoUafeValido.Error;
        }

        if (horasCapacitacionPla < 0)
        {
            return Error.Funcional("E-PLA-OC-HORAS", "Las horas de capacitación PLA no pueden ser negativas.");
        }

        var vigenciaHasta = fechaCalificacion.AddMonths(mesesVigenciaCalificacion);
        return new OficialCumplimiento(
            oficialId,
            contraparteId,
            modalidadValida.Valor,
            calidadValida.Valor,
            resolucionDesignacionId,
            calificacionValida.Valor,
            fechaCalificacion,
            vigenciaHasta,
            codigoUafeValido.Valor,
            horasCapacitacionPla,
            fechaVerificacionImpedimentos,
            fechaSeparacion: null,
            archivoInformeFinId: null,
            fechaAvisoSalidaSeps: null,
            archivoAvisoSalidaSepsId: null,
            fechaAvisoSalidaUafe: null,
            archivoAvisoSalidaUafeId: null);
    }

    /// <summary>Reconstruye un oficial de cumplimiento desde <c>pla_oficial_cumplimiento</c>.</summary>
    public static OficialCumplimiento Reconstruir(
        Guid oficialId,
        Guid contraparteId,
        string modalidad,
        string calidad,
        Guid resolucionDesignacionId,
        string numeroCalificacionSeps,
        DateOnly fechaCalificacion,
        DateOnly? vigenciaHasta,
        string codigoUafe,
        int horasCapacitacionPla,
        DateOnly? fechaVerificacionImpedimentos,
        DateOnly? fechaSeparacion,
        Guid? archivoInformeFinId,
        DateOnly? fechaAvisoSalidaSeps,
        Guid? archivoAvisoSalidaSepsId,
        DateOnly? fechaAvisoSalidaUafe,
        Guid? archivoAvisoSalidaUafeId) =>
        new(
            oficialId,
            contraparteId,
            modalidad,
            calidad,
            resolucionDesignacionId,
            numeroCalificacionSeps,
            fechaCalificacion,
            vigenciaHasta,
            codigoUafe,
            horasCapacitacionPla,
            fechaVerificacionImpedimentos,
            fechaSeparacion,
            archivoInformeFinId,
            fechaAvisoSalidaSeps,
            archivoAvisoSalidaSepsId,
            fechaAvisoSalidaUafe,
            archivoAvisoSalidaUafeId);

    /// <summary>
    /// Registra la separación del oficial de cumplimiento vigente y las constancias opcionales de
    /// informe de fin de gestión y avisos de salida a SEPS y UAFE.
    /// </summary>
    public Resultado Separar(
        DateOnly fechaSeparacion,
        Guid? archivoInformeFinId = null,
        DateOnly? fechaAvisoSalidaSeps = null,
        Guid? archivoAvisoSalidaSepsId = null,
        DateOnly? fechaAvisoSalidaUafe = null,
        Guid? archivoAvisoSalidaUafeId = null)
    {
        if (!EstaVigente)
        {
            return Error.Funcional(
                "E-PLA-OC-YA-SEPARADO",
                "El oficial de cumplimiento ya registra una fecha de separación.");
        }

        if (fechaSeparacion == default || fechaSeparacion < FechaCalificacion)
        {
            return Error.Funcional(
                "E-PLA-OC-FECHA-SEPARACION",
                "La fecha de separación del oficial de cumplimiento es obligatoria y no puede ser anterior a su calificación.");
        }

        if ((fechaAvisoSalidaSeps is { } avisoSeps && (avisoSeps == default || avisoSeps < fechaSeparacion))
            || (fechaAvisoSalidaUafe is { } avisoUafe && (avisoUafe == default || avisoUafe < fechaSeparacion)))
        {
            return Error.Funcional(
                "E-PLA-OC-FECHA-AVISO",
                "La fecha de aviso de salida a SEPS o UAFE debe ser válida y no puede preceder a la fecha de separación.");
        }

        if (archivoInformeFinId == Guid.Empty
            || archivoAvisoSalidaSepsId == Guid.Empty
            || archivoAvisoSalidaUafeId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PLA-OC-ARCHIVO-INVALIDO",
                "El identificador del archivo de respaldo de salida no puede ser vacío.");
        }

        FechaSeparacion = fechaSeparacion;
        ArchivoInformeFinId = archivoInformeFinId ?? ArchivoInformeFinId;
        FechaAvisoSalidaSeps = fechaAvisoSalidaSeps ?? FechaAvisoSalidaSeps;
        ArchivoAvisoSalidaSepsId = archivoAvisoSalidaSepsId ?? ArchivoAvisoSalidaSepsId;
        FechaAvisoSalidaUafe = fechaAvisoSalidaUafe ?? FechaAvisoSalidaUafe;
        ArchivoAvisoSalidaUafeId = archivoAvisoSalidaUafeId ?? ArchivoAvisoSalidaUafeId;
        return Resultado.Exito();
    }

    /// <summary>
    /// Registra el plan anual de prevención de lavado de activos del año indicado
    ///
    /// </summary>
    public Resultado<PlanAnualPla> PlanificarAnio(
        Guid planPlaId,
        int anio,
        Guid? resolucionAprobacionId = null,
        Guid? archivoInformeAnualId = null)
    {
        if (!EstaVigente)
        {
            return Error.Funcional(
                "E-PLA-OC-NO-VIGENTE",
                "Solo un oficial de cumplimiento vigente puede registrar el plan anual de prevención.");
        }

        return PlanAnualPla.Crear(planPlaId, anio, OficialId, resolucionAprobacionId, archivoInformeAnualId);
    }

    /// <summary>
    /// Registra una capacitación en prevención y su lista de asistentes bajo un plan anual
    ///
    /// </summary>
    public Resultado<CapacitacionPla> Capacitar(
        PlanAnualPla plan,
        Guid capacitacionId,
        string? tema,
        DateOnly fecha,
        int horas,
        IReadOnlyList<(Guid ContraparteId, bool Aprobada)>? asistentes = null)
    {
        if (!EstaVigente)
        {
            return Error.Funcional(
                "E-PLA-OC-NO-VIGENTE",
                "Solo un oficial de cumplimiento vigente puede registrar capacitaciones en prevención.");
        }

        if (plan is null)
        {
            return Error.Funcional(
                PlanAnualPla.CodigoErrorDatos,
                "El plan anual de prevención es obligatorio para registrar una capacitación.");
        }

        return CapacitacionPla.Crear(capacitacionId, plan.PlanPlaId, tema, fecha, horas, asistentes);
    }
}
