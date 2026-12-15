using System.Globalization;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.GestionDocumental;
using SICAFIN.Dominio.Identidad;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Dominio.Socios;

/// <summary>Estados permitidos de un socio (<c>per_socio.estado</c>; <c> Socio</c>).</summary>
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

/// <summary>Resultado de verificar precondiciones de baja para un socio garante.</summary>
public sealed record EvaluacionGarantiaBaja(
    bool EsGaranteVigente,
    bool RetenerAhorroEnLiquidacion);

/// <summary>
/// Raíz de agregado <c>Socio</c> (<c>per_socio</c>).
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
        bool esFundador,
        Guid? autorizacionId = null)
    {
        SocioId = socioId;
        PersonaId = personaId;
        NumeroSocio = numeroSocio;
        FechaIngreso = fechaIngreso;
        FechaSalida = fechaSalida;
        MotivoSalida = motivoSalida;
        Estado = estado;
        EsFundador = esFundador;
        AutorizacionId = autorizacionId;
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

    /// <summary>Estado vigente del socio (<c>Socio</c>).</summary>
    public EstadoSocio Estado { get; private set; }

    /// <summary>Indica si el socio pertenece al grupo fundador de la caja.</summary>
    public bool EsFundador { get; }

    /// <summary>Referencia de autorización institucional externa que respaldó la admisión (<c>aut_referencia_autorizacion</c>).</summary>
    public Guid? AutorizacionId { get; }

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
    /// directivo y dignatario certificador (<c>Socio.admitir</c>).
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
        Guid? certificadoPorDignatarioId,
        Guid? resolucionId,
        bool esFundador = false,
        Guid? autorizacionExternaId = null,
        Guid? certificadoPorUsuarioId = null)
    {
        if (socioId == Guid.Empty)
        {
            return Error.Funcional("E-PER-SOCIO-ID", "El identificador del socio es obligatorio.");
        }

        if (persona is null)
        {
            return Error.Funcional("E-PER-NO-ENCONTRADA", "La persona indicada no existe en el registro institucional.");
        }

        // JPRF Art. 306 trg_per_socio__persona_natural (regla replicada en dominio).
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

        if (!VinculoComun.EsCompatible(tipoEntidad, vinculoComun.Tipo))
        {
            return Error.Funcional(
                CodigosError.Reg002,
                tipoEntidad == TipoEntidadInstitucion.Comunal
                    ? "Una caja comunal solo admite socios bajo vínculo común geográfico (SEPS-2025-0148 Art. 4)."
                    : "Una caja de ahorro requiere un vínculo común gremial, institucional, laboral, familiar, barrial o cooperativa no AyC (SEPS-2025-0148 Art. 5).");
        }

        if (solicitudFirmada is null || solicitudFirmada.ArchivoId == Guid.Empty || solicitudFirmada.TipoDocumental != TipoDocumental.Formulario)
        {
            return Error.Funcional(
                "E-PER-SOLICITUD-REQUERIDA",
                "Debe adjuntar la solicitud de ingreso firmada como documento de tipo FORMULARIO.");
        }

        if (evidenciaVinculo is null || evidenciaVinculo.ArchivoId == Guid.Empty || evidenciaVinculo.TipoDocumental != TipoDocumental.Evidencia)
        {
            return Error.Funcional(
                "E-PER-EVIDENCIA-REQUERIDA",
                "Debe adjuntar la evidencia del vínculo común como documento de tipo EVIDENCIA.");
        }

        if (resolucionId == Guid.Empty || autorizacionExternaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La referencia de autorización o resolución de admisión no puede ser vacía.");
        }

        if (resolucionId is null && autorizacionExternaId is null)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La admisión del socio requiere una referencia de autorización externa o una resolución del órgano directivo.");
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
            esFundador,
            autorizacionExternaId);

        var verificacion = VerificacionVinculo.Crear(
            Guid.CreateVersion7(),
            socio.SocioId,
            vinculoComun.VinculoId,
            textoEvidencia,
            evidenciaVinculo.ArchivoId,
            certificadoPorDignatarioId,
            fechaIngreso,
            proximaRevisionVinculo,
            certificadoPorUsuarioId,
            solicitudFirmada.ArchivoId);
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
            resolucionId,
            solicitudFirmada.ArchivoId,
            autorizacionExternaId);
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
    /// cargo de dignatario en funciones (Flujo 2a) y regla institucional cuando es garante de
    /// créditos vigentes (Flujo 2b).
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

        if (!Enum.IsDefined(reglaSocioGarante))
        {
            return Error.Funcional("E-PER-REGLA-GARANTE", "La regla institucional del socio garante no es válida.");
        }

        if (esDignatarioEnFunciones)
        {
            return Error.Funcional(
                "E-PER-DIGNATARIO-EN-FUNCIONES",
                "El socio es dignatario en funciones. Debe registrar su cese en el órgano directivo antes de darlo de baja.");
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
    /// asiento inmutable en <c>per_socio_estado_hist</c> (<c>Socio.retirar</c>).
    /// </summary>
    public Resultado<HistorialEstadoSocio> Retirar(
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid solicitudArchivoId,
        string? motivoSalida = null,
        Guid? resolucionId = null,
        Guid? autorizacionExternaId = null)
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
            resolucionId,
            solicitudArchivoId,
            autorizacionExternaId);
    }

    /// <summary>
    /// Registra la exclusión del socio activo (o por pérdida de vínculo común) respaldada en una
    /// resolución del órgano competente o una referencia de autorización externa (<c>aut_referencia_autorizacion</c>)
    /// y agrega el asiento inmutable en <c>per_socio_estado_hist</c> (<c>Socio.excluir</c>).
    /// </summary>
    public Resultado<HistorialEstadoSocio> Excluir(
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid? resolucionId,
        bool porPerdidaDeVinculo = false,
        string? motivoSalida = null,
        Guid? autorizacionExternaId = null)
    {
        var tieneResolucion = resolucionId is { } r && r != Guid.Empty;
        var tieneAutorizacion = autorizacionExternaId is { } a && a != Guid.Empty;
        if (!tieneResolucion && !tieneAutorizacion)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La exclusión del socio requiere una resolución del órgano competente o una referencia de autorización externa.");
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
            tieneResolucion ? resolucionId : null,
            null,
            tieneAutorizacion ? autorizacionExternaId : null);
    }

    /// <summary>
    /// Registra la baja por fallecimiento del socio activo respaldada con el acta de defunción y
    /// agrega el asiento inmutable en <c>per_socio_estado_hist</c>
    /// (<c>Socio.registrarFallecimiento</c>).
    /// </summary>
    public Resultado<HistorialEstadoSocio> RegistrarFallecimiento(
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid actaArchivoId,
        string? motivoSalida = null,
        Guid? resolucionId = null,
        Guid? autorizacionExternaId = null)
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
            resolucionId,
            actaArchivoId,
            autorizacionExternaId);
    }

    /// <summary>
    /// Genera la liquidación de haberes de un socio previamente dado de baja (<c>RETIRADO</c>,
    /// <c>EXCLUIDO</c> o <c>FALLECIDO</c>) compensando deudas, cargos y retenciones por garantía
    /// (<c>Socio.liquidarHaberes</c>).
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
                "Solo se pueden liquidar haberes de un socio previamente dado de baja.");
        }

        if (plazoDiasEstatuto is <= 0 or > 3650)
        {
            return Error.Funcional(
                "E-PER-LIQ-PLAZO-INVALIDO",
                "El plazo de liquidación del estatuto debe estar entre 1 y 3650 días.");
        }

        var fechaPerdida = FechaSalida ?? fechaOperativa;
        if (fechaPerdida == default)
        {
            return Error.Funcional(
                "E-PER-LIQ-FECHA-PERDIDA",
                "Debe registrarse una fecha válida de pérdida de calidad de socio.");
        }

        if (plazoDiasEstatuto > DateOnly.MaxValue.DayNumber - fechaPerdida.DayNumber)
        {
            return Error.Funcional("E-PER-LIQ-PLAZO-INVALIDO", "El plazo de liquidación excede el calendario admitido.");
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
        Guid? resolucionId,
        Guid? archivoRespaldoId = null,
        Guid? autorizacionExternaId = null)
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
            resolucionId,
            archivoRespaldoId,
            autorizacionExternaId);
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
        // Conservar el formato persistido. VerificacionVinculo.Crear rechaza el exceso sin recortar evidencia.
        return string.Concat(detalleBase, sufijoSolicitud);
    }
}
