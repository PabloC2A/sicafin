using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Institucion;

/// <summary>Códigos canónicos de capacidades funcionales de SICAFIN.</summary>
public static class CodigosCapacidad
{
    public const string Socios = "SOCIOS";
    public const string Ahorro = "AHORRO";
    public const string Credito = "CREDITO";
    public const string Recaudacion = "RECAUDACION";
    public const string CajaOperativa = "CAJA_OPERATIVA";
    public const string Tesoreria = "TESORERIA";
    public const string Contabilidad = "CONTABILIDAD";
    public const string Documentos = "DOCUMENTOS";
    public const string Reportes = "REPORTES";
    public const string Seguridad = "SEGURIDAD";
    public const string ProteccionDatos = "PROTECCION_DATOS";
    public const string HistorialAuditoria = "HISTORIAL_AUDITORIA";
    public const string Aportaciones = "APORTACIONES";
    public const string FondosInstitucionales = "FONDOS_INSTITUCIONALES";
    public const string Garantias = "GARANTIAS";
    public const string Inversiones = "INVERSIONES";
    public const string Cobranza = "COBRANZA";
    public const string PrevencionLavado = "PREVENCION_LAVADO";
    public const string Presupuesto = "PRESUPUESTO";
    public const string Nomina = "NOMINA";
    public const string Gobierno = "GOBIERNO";
    public const string AuditoriaInterna = "AUDITORIA_INTERNA";
    public const string GestionNormativa = "GESTION_NORMATIVA";
}

/// <summary>Categoría arquitectónica de una capacidad institucional.</summary>
public enum CategoriaCapacidad
{
    /// <summary>Funcionalidad esencial del Core Banking; siempre activa.</summary>
    Nucleo,

    /// <summary>Producto o capacidad financiera habilitable según la institución.</summary>
    Configurable,

    /// <summary>Capacidad transversal permanente (seguridad, privacidad, audit trail).</summary>
    Transversal,

    /// <summary>Funcionalidad administrativa complementaria deshabilitada por defecto.</summary>
    Complementaria,

    /// <summary>Proceso gestionado normalmente fuera del sistema financiero.</summary>
    Externa,
}

/// <summary>Ciclo de vida operativo de una capacidad en una institución.</summary>
public enum EstadoCapacidadInstitucional
{
    NoConfigurada,
    Configuracion,
    Activa,
    EnLiquidacion,
    SoloConsulta,
    Deshabilitada,
}

/// <summary>Modalidad de gestión de una capacidad institucional.</summary>
public enum ModalidadCapacidad
{
    /// <summary>Operada internamente dentro de SICAFIN.</summary>
    Interna,

    /// <summary>Gestionada fuera de SICAFIN; el sistema solo conserva referencias o evidencias.</summary>
    Externa,
}

/// <summary>
/// Configuración vigente de una capacidad funcional para la institución (<c>cfg_capacidad</c> + <c>cfg_capacidad_institucion</c>).
/// Protege la máquina de estados e impide deshabilitar capacidades esenciales del núcleo o transversales.
/// </summary>
public sealed class CapacidadInstitucional
{
    private CapacidadInstitucional(
        Guid capacidadInstitucionId,
        Guid capacidadId,
        string codigo,
        string nombre,
        CategoriaCapacidad categoria,
        bool puedeDeshabilitarse,
        bool permiteModalidadExterna,
        string descripcion,
        EstadoCapacidadInstitucional estado,
        ModalidadCapacidad modalidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? motivoCambio,
        Guid? actualizadoPor,
        DateTimeOffset actualizadoEn)
    {
        CapacidadInstitucionId = capacidadInstitucionId;
        CapacidadId = capacidadId;
        Codigo = codigo;
        Nombre = nombre;
        Categoria = categoria;
        PuedeDeshabilitarse = puedeDeshabilitarse;
        PermiteModalidadExterna = permiteModalidadExterna;
        Descripcion = descripcion;
        Estado = estado;
        Modalidad = modalidad;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
        MotivoCambio = motivoCambio;
        ActualizadoPor = actualizadoPor;
        ActualizadoEn = actualizadoEn;
    }

    public Guid CapacidadInstitucionId { get; }
    public Guid CapacidadId { get; }
    public string Codigo { get; }
    public string Nombre { get; }
    public CategoriaCapacidad Categoria { get; }
    public bool PuedeDeshabilitarse { get; }
    public bool PermiteModalidadExterna { get; }
    public string Descripcion { get; }
    public EstadoCapacidadInstitucional Estado { get; }
    public ModalidadCapacidad Modalidad { get; }
    public DateOnly VigenteDesde { get; }
    public DateOnly? VigenteHasta { get; }
    public string? MotivoCambio { get; }
    public Guid? ActualizadoPor { get; }
    public DateTimeOffset ActualizadoEn { get; }

    /// <summary>Indica si la capacidad está dentro de su rango temporal de vigencia en la fecha operativa indicada.</summary>
    public bool EstaVigenteEn(DateOnly fechaOperativa) =>
        fechaOperativa >= VigenteDesde && (VigenteHasta is null || fechaOperativa <= VigenteHasta);

    /// <summary>Indica si la capacidad permite nuevas operaciones de escritura dentro de SICAFIN (sin filtro de fecha).</summary>
    public bool PermiteOperacionEscritura =>
        Estado == EstadoCapacidadInstitucional.Activa && Modalidad == ModalidadCapacidad.Interna;

    /// <summary>Indica si la capacidad permite nuevas operaciones de escritura vigentes en la fecha operativa indicada.</summary>
    public bool PermiteOperacionEscrituraEn(DateOnly fechaOperativa) =>
        PermiteOperacionEscritura && EstaVigenteEn(fechaOperativa);

    /// <summary>Indica si la capacidad permite consultas sobre registros operativos o históricos (sin filtro de fecha).</summary>
    public bool PermiteConsulta =>
        Estado is EstadoCapacidadInstitucional.Activa
            or EstadoCapacidadInstitucional.EnLiquidacion
            or EstadoCapacidadInstitucional.SoloConsulta;

    /// <summary>Indica si la capacidad permite consultas vigentes en la fecha operativa indicada.</summary>
    public bool PermiteConsultaEn(DateOnly fechaOperativa) =>
        PermiteConsulta && EstaVigenteEn(fechaOperativa);

    /// <summary>Reconstruye una capacidad institucional persistida en base de datos.</summary>
    public static CapacidadInstitucional Reconstruir(
        Guid capacidadInstitucionId,
        Guid capacidadId,
        string codigo,
        string nombre,
        CategoriaCapacidad categoria,
        bool puedeDeshabilitarse,
        bool permiteModalidadExterna,
        string descripcion,
        EstadoCapacidadInstitucional estado,
        ModalidadCapacidad modalidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? motivoCambio,
        Guid? actualizadoPor,
        DateTimeOffset actualizadoEn)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombre);
        return new CapacidadInstitucional(
            capacidadInstitucionId,
            capacidadId,
            codigo.Trim().ToUpperInvariant(),
            nombre.Trim(),
            categoria,
            puedeDeshabilitarse,
            permiteModalidadExterna,
            descripcion.Trim(),
            estado,
            modalidad,
            vigenteDesde,
            vigenteHasta,
            motivoCambio,
            actualizadoPor,
            actualizadoEn);
    }

    /// <summary>
    /// Aplica una transición controlada de estado y modalidad validando invariantes institucionales.
    /// </summary>
    public Resultado<CapacidadInstitucional> CambiarConfiguracion(
        EstadoCapacidadInstitucional nuevoEstado,
        ModalidadCapacidad nuevaModalidad,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta,
        string? motivoCambio,
        Guid? actualizadoPor,
        DateTimeOffset actualizadoEn)
    {
        if (vigenteDesde == default)
        {
            return Error.Funcional("E-INS-CAPACIDAD-VIGENCIA", "La fecha de inicio de vigencia es obligatoria.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-VIGENCIA",
                "La fecha de fin de vigencia no puede ser anterior a la fecha de inicio.");
        }

        if (!PuedeDeshabilitarse && nuevoEstado != EstadoCapacidadInstitucional.Activa)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-OBLIGATORIA",
                $"La capacidad esencial '{Codigo}' no puede deshabilitarse ni restringirse.");
        }

        if (!PermiteModalidadExterna && nuevaModalidad == ModalidadCapacidad.Externa)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-MODALIDAD",
                $"La capacidad '{Codigo}' no admite modalidad externa.");
        }

        if (nuevoEstado == EstadoCapacidadInstitucional.Activa && nuevaModalidad == ModalidadCapacidad.Externa)
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-MODALIDAD",
                $"La capacidad '{Codigo}' no puede estar activa internamente con modalidad externa.");
        }

        if (!EsTransicionValida(Estado, nuevoEstado))
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-TRANSICION",
                $"No se permite pasar la capacidad '{Codigo}' de {Estado} a {nuevoEstado}.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivoCambio) ? null : motivoCambio.Trim();
        if (motivoLimpio is { Length: > 500 })
        {
            return Error.Funcional(
                "E-INS-CAPACIDAD-MOTIVO",
                "El motivo de cambio de capacidad no puede superar 500 caracteres.");
        }

        return new CapacidadInstitucional(
            CapacidadInstitucionId,
            CapacidadId,
            Codigo,
            Nombre,
            Categoria,
            PuedeDeshabilitarse,
            PermiteModalidadExterna,
            Descripcion,
            nuevoEstado,
            nuevaModalidad,
            vigenteDesde,
            vigenteHasta,
            motivoLimpio,
            actualizadoPor,
            actualizadoEn);
    }

    private static bool EsTransicionValida(EstadoCapacidadInstitucional actual, EstadoCapacidadInstitucional destino)
    {
        if (actual == destino)
        {
            return true;
        }

        return actual switch
        {
            EstadoCapacidadInstitucional.NoConfigurada => destino is EstadoCapacidadInstitucional.Configuracion
                or EstadoCapacidadInstitucional.Activa
                or EstadoCapacidadInstitucional.Deshabilitada,
            EstadoCapacidadInstitucional.Configuracion => destino is EstadoCapacidadInstitucional.Activa
                or EstadoCapacidadInstitucional.Deshabilitada,
            EstadoCapacidadInstitucional.Activa => destino is EstadoCapacidadInstitucional.EnLiquidacion
                or EstadoCapacidadInstitucional.SoloConsulta
                or EstadoCapacidadInstitucional.Deshabilitada,
            EstadoCapacidadInstitucional.EnLiquidacion => destino is EstadoCapacidadInstitucional.Activa
                or EstadoCapacidadInstitucional.SoloConsulta
                or EstadoCapacidadInstitucional.Deshabilitada,
            EstadoCapacidadInstitucional.SoloConsulta => destino is EstadoCapacidadInstitucional.Activa
                or EstadoCapacidadInstitucional.Deshabilitada,
            EstadoCapacidadInstitucional.Deshabilitada => destino is EstadoCapacidadInstitucional.Configuracion
                or EstadoCapacidadInstitucional.Activa
                or EstadoCapacidadInstitucional.SoloConsulta,
            _ => false,
        };
    }
}
