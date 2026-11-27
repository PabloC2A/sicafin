using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>Estados válidos del ciclo de vida de una suplencia de rol (ES-24, SCRUM-32).</summary>
public enum EstadoSuplenciaRol
{
    /// <summary>Suplencia aprobada y activa dentro del término máximo autorizado.</summary>
    Vigente,

    /// <summary>Suplencia concluida por retorno del titular o cumplimiento del término.</summary>
    Finalizada,

    /// <summary>Suplencia retirada de forma anticipada.</summary>
    Revocada,
}

/// <summary>
/// Suplencia temporal del Representante Legal asumiendo funciones de Oficial de Cumplimiento
/// (<c>aud_suplencia_rol</c>; SCRUM-32, SEPS-2025-0174 Arts. 24 num. 4 y 25, DEC-87, DEC-92).
/// </summary>
public sealed class SuplenciaRol
{
    /// <summary>
    /// Tope legal máximo en días hábiles permitido por SEPS-2025-0174 Art. 25 inc. 3
    /// (excepción deliberada documentada en SCRUM-32 CA-12).
    /// </summary>
    public const int TopeLegalDiasTermino = 30;

    private SuplenciaRol(
        Guid suplenciaRolId,
        Guid usuarioSuplenteId,
        Guid rolTitularId,
        Guid rolSuplidoId,
        Guid? resolucionOrganoControlId,
        DateOnly desde,
        DateOnly hasta,
        string motivo,
        EstadoSuplenciaRol estado,
        Guid registradoPor,
        Guid? cerradoPor,
        DateOnly? fechaCierre)
    {
        SuplenciaRolId = suplenciaRolId;
        UsuarioSuplenteId = usuarioSuplenteId;
        RolTitularId = rolTitularId;
        RolSuplidoId = rolSuplidoId;
        ResolucionOrganoControlId = resolucionOrganoControlId;
        Desde = desde;
        Hasta = hasta;
        Motivo = motivo;
        Estado = estado;
        RegistradoPor = registradoPor;
        CerradoPor = cerradoPor;
        FechaCierre = fechaCierre;
    }

    /// <summary>Identificador único de la suplencia (<c>aud_suplencia_rol.suplencia_rol_id</c>).</summary>
    public Guid SuplenciaRolId { get; }

    /// <summary>Identificador del usuario suplente (<c>REPRESENTANTE_LEGAL</c>).</summary>
    public Guid UsuarioSuplenteId { get; }

    /// <summary>Identificador del rol titular ejercido por el suplente.</summary>
    public Guid RolTitularId { get; }

    /// <summary>Identificador del rol asumido temporalmente.</summary>
    public Guid RolSuplidoId { get; }

    /// <summary>Identificador opcional de resolución de respaldo sin exigir aprobación previa (DEC-87).</summary>
    public Guid? ResolucionOrganoControlId { get; }

    /// <summary>Fecha de inicio del período de suplencia.</summary>
    public DateOnly Desde { get; }

    /// <summary>Fecha límite obligatoria del período de suplencia.</summary>
    public DateOnly Hasta { get; }

    /// <summary>Motivo de ausencia temporal registrado para evidencia en bitácora.</summary>
    public string Motivo { get; }

    /// <summary>Estado actual de la suplencia (ES-24).</summary>
    public EstadoSuplenciaRol Estado { get; private set; }

    /// <summary>Usuario que registró la suplencia (debe coincidir con <see cref="UsuarioSuplenteId"/>).</summary>
    public Guid RegistradoPor { get; }

    /// <summary>Usuario que cerró o revocó la suplencia.</summary>
    public Guid? CerradoPor { get; private set; }

    /// <summary>Fecha efectiva de cierre o revocación.</summary>
    public DateOnly? FechaCierre { get; private set; }

    /// <summary>Convierte el literal persistido en SQLite hacia <see cref="EstadoSuplenciaRol"/>.</summary>
    public static EstadoSuplenciaRol ParsearEstado(string estadoTexto) => estadoTexto switch
    {
        "VIGENTE" => EstadoSuplenciaRol.Vigente,
        "FINALIZADA" => EstadoSuplenciaRol.Finalizada,
        "REVOCADA" => EstadoSuplenciaRol.Revocada,
        _ => throw new ArgumentOutOfRangeException(nameof(estadoTexto), estadoTexto, "Estado de suplencia desconocido."),
    };

    /// <summary>Devuelve el literal canónico persistido en <c>aud_suplencia_rol.estado</c>.</summary>
    public string EstadoComoTexto() => Estado switch
    {
        EstadoSuplenciaRol.Vigente => "VIGENTE",
        EstadoSuplenciaRol.Finalizada => "FINALIZADA",
        EstadoSuplenciaRol.Revocada => "REVOCADA",
        _ => throw new InvalidOperationException("Estado de suplencia no soportado."),
    };

    /// <summary>
    /// Cuenta los días hábiles inclusivos entre <paramref name="desde"/> y <paramref name="hasta"/>
    /// descontando sábados, domingos y los feriados vigentes indicados en días laborables (CA-11, DEC-92).
    /// </summary>
    public static int ContarDiasHabiles(
        DateOnly desde,
        DateOnly hasta,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (hasta < desde)
        {
            return 0;
        }

        var diasTotales = hasta.DayNumber - desde.DayNumber + 1;
        var semanasCompletas = diasTotales / 7;
        var remanente = diasTotales % 7;

        var diaSemanaInicio = (int)desde.DayOfWeek; // Domingo = 0 .. Sábado = 6
        var ajusteFinDeSemana = remanente switch
        {
            0 => 0,
            _ when diaSemanaInicio == 0 => 1,
            _ when diaSemanaInicio == 6 => remanente >= 2 ? 2 : 1,
            _ when diaSemanaInicio + remanente > 7 => 2,
            _ when diaSemanaInicio + remanente == 7 => 1,
            _ => 0,
        };

        var habilesSinFeriados = semanasCompletas * 5 + remanente - ajusteFinDeSemana;
        if (feriadosVigentes is null || feriadosVigentes.Count == 0)
        {
            return habilesSinFeriados;
        }

        var feriadosDescontados = new HashSet<DateOnly>();
        foreach (var feriado in feriadosVigentes)
        {
            if (feriado >= desde
                && feriado <= hasta
                && feriado.DayOfWeek is >= DayOfWeek.Monday and <= DayOfWeek.Friday)
            {
                feriadosDescontados.Add(feriado);
            }
        }

        return Math.Max(0, habilesSinFeriados - feriadosDescontados.Count);
    }

    /// <summary>
    /// Registra en estado <c>VIGENTE</c> una suplencia temporal del Representante Legal vigente
    /// asumiendo Oficial de Cumplimiento, validando plazo hábil contra <c>PLAZO_SUPLENCIA_OC</c> y
    /// ausencia de solapamientos (CA-7, CA-10, CA-11, CA-12, CA-13).
    /// </summary>
    public static Resultado<SuplenciaRol> Registrar(
        Guid suplenciaRolId,
        Guid usuarioSuplenteId,
        Guid rolTitularId,
        Guid rolSuplidoId,
        Guid? resolucionOrganoControlId,
        DateOnly desde,
        DateOnly hasta,
        string motivo,
        Guid registradoPor,
        IReadOnlyCollection<AsignacionRolUsuario> asignacionesSuplente,
        IReadOnlyCollection<SuplenciaRol> suplenciasExistentes,
        int? plazoMaximoDiasTermino,
        IReadOnlyCollection<DateOnly>? feriadosVigentes = null)
    {
        if (suplenciaRolId == Guid.Empty || usuarioSuplenteId == Guid.Empty
            || rolTitularId == Guid.Empty || rolSuplidoId == Guid.Empty
            || registradoPor == Guid.Empty)
        {
            return Error.Funcional("E-AUD-017", "Todos los identificadores obligatorios de la suplencia deben estar completos.");
        }

        if (resolucionOrganoControlId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-017", "La resolución de respaldo indicada no tiene un identificador válido.");
        }

        if (rolTitularId == rolSuplidoId
            || rolTitularId != Rol.RepresentanteLegalId
            || rolSuplidoId != Rol.OficialCumplimientoId)
        {
            return Error.Funcional(
                "E-AUD-017",
                "La suplencia temporal solo aplica al Representante Legal vigente asumiendo Oficial de Cumplimiento.");
        }

        if (registradoPor != usuarioSuplenteId)
        {
            return Error.Funcional(
                "E-AUD-017",
                "La suplencia temporal debe ser registrada directamente por el propio Representante Legal suplente.");
        }

        ArgumentNullException.ThrowIfNull(asignacionesSuplente);
        ArgumentNullException.ThrowIfNull(suplenciasExistentes);

        if (hasta < desde)
        {
            return Error.Funcional(
                "E-AUD-016",
                "La fecha de fin de la suplencia no puede ser anterior a la fecha de inicio.");
        }

        if (string.IsNullOrWhiteSpace(motivo) || motivo.Trim().Length > 2000)
        {
            return Error.Funcional(
                "E-AUD-016",
                "El motivo de la suplencia es obligatorio y no puede superar 2000 caracteres.");
        }

        var tieneRepresentanteLegalVigente = asignacionesSuplente.Any(a =>
            a.RolId == Rol.RepresentanteLegalId
            && a.Desde <= desde
            && (a.Hasta is null || a.Hasta.Value >= hasta));
        if (!tieneRepresentanteLegalVigente)
        {
            return Error.Funcional(
                "E-AUD-017",
                "El usuario suplente no tiene asignado el rol de Representante Legal vigente durante todo el período indicado.");
        }

        if (plazoMaximoDiasTermino is null || plazoMaximoDiasTermino.Value <= 0)
        {
            return Error.Funcional(
                "E-AUD-018",
                "No existe un parámetro normativo PLAZO_SUPLENCIA_OC vigente para autorizar la suplencia.");
        }

        if (plazoMaximoDiasTermino.Value > TopeLegalDiasTermino)
        {
            return Error.Funcional(
                "E-REG-007",
                "El parámetro PLAZO_SUPLENCIA_OC no puede superar el tope legal de 30 días término.");
        }

        var diasHabiles = ContarDiasHabiles(desde, hasta, feriadosVigentes);
        if (diasHabiles > plazoMaximoDiasTermino.Value)
        {
            return Error.Funcional(
                "E-AUD-018",
                $"La duración solicitada ({diasHabiles} días hábiles) excede el parámetro vigente PLAZO_SUPLENCIA_OC ({plazoMaximoDiasTermino.Value} días término).");
        }

        var existeSolapamiento = suplenciasExistentes.Any(s =>
            s.Estado == EstadoSuplenciaRol.Vigente
            && s.UsuarioSuplenteId == usuarioSuplenteId
            && s.RolSuplidoId == rolSuplidoId
            && s.Desde <= hasta
            && desde <= s.Hasta);
        if (existeSolapamiento)
        {
            return Error.Funcional(
                "E-DAT-006",
                "Ya existe una suplencia VIGENTE solapada para el mismo usuario y rol suplido.");
        }

        return new SuplenciaRol(
            suplenciaRolId,
            usuarioSuplenteId,
            rolTitularId,
            rolSuplidoId,
            resolucionOrganoControlId,
            desde,
            hasta,
            motivo.Trim(),
            EstadoSuplenciaRol.Vigente,
            registradoPor,
            cerradoPor: null,
            fechaCierre: null);
    }

    /// <summary>Reconstituye una suplencia persistida desde la base de datos.</summary>
    public static SuplenciaRol Reconstituir(
        Guid suplenciaRolId,
        Guid usuarioSuplenteId,
        Guid rolTitularId,
        Guid rolSuplidoId,
        Guid? resolucionOrganoControlId,
        DateOnly desde,
        DateOnly hasta,
        string motivo,
        EstadoSuplenciaRol estado,
        Guid registradoPor,
        Guid? cerradoPor,
        DateOnly? fechaCierre)
    {
        if (suplenciaRolId == Guid.Empty || usuarioSuplenteId == Guid.Empty
            || rolTitularId == Guid.Empty || rolSuplidoId == Guid.Empty
            || registradoPor == Guid.Empty)
        {
            throw new ArgumentException("Los identificadores obligatorios de suplencia no pueden ser vacíos.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(motivo);

        return new SuplenciaRol(
            suplenciaRolId,
            usuarioSuplenteId,
            rolTitularId,
            rolSuplidoId,
            resolucionOrganoControlId,
            desde,
            hasta,
            motivo.Trim(),
            estado,
            registradoPor,
            cerradoPor,
            fechaCierre);
    }

    /// <summary>
    /// Determina si esta suplencia vigente autoriza la asignación temporal de
    /// <paramref name="rolSuplidoId"/> en el intervalo cerrado [<paramref name="desde"/>, <paramref name="hasta"/>]
    /// (CA-8).
    /// </summary>
    public bool PermiteAsignacionTemporal(
        Guid usuarioId,
        Guid rolTitularId,
        Guid rolSuplidoId,
        DateOnly desde,
        DateOnly? hasta) =>
        Estado == EstadoSuplenciaRol.Vigente
        && UsuarioSuplenteId == usuarioId
        && RolTitularId == rolTitularId
        && RolSuplidoId == rolSuplidoId
        && hasta is not null
        && Desde <= desde
        && Hasta >= hasta.Value;

    /// <summary>
    /// Finaliza una suplencia vigente por retorno del titular o cumplimiento del término
    /// (operación <c>SuplenciaRol.finalizar</c>, ES-24, CA-9).
    /// </summary>
    public Resultado Finalizar(Guid cerradoPor, DateOnly fechaCierre) =>
        Cerrar(EstadoSuplenciaRol.Finalizada, cerradoPor, fechaCierre);

    /// <summary>
    /// Revoca anticipadamente una suplencia vigente (operación <c>SuplenciaRol.revocar</c>, ES-24, CA-9).
    /// </summary>
    public Resultado Revocar(Guid cerradoPor, DateOnly fechaCierre) =>
        Cerrar(EstadoSuplenciaRol.Revocada, cerradoPor, fechaCierre);

    private Resultado Cerrar(EstadoSuplenciaRol nuevoEstado, Guid cerradoPor, DateOnly fechaCierre)
    {
        if (Estado != EstadoSuplenciaRol.Vigente)
        {
            return Error.Funcional(
                "E-AUD-016",
                "Solo se admite finalizar o revocar una suplencia en estado VIGENTE.");
        }

        if (cerradoPor == Guid.Empty)
        {
            return Error.Funcional(
                "E-AUD-016",
                "El actor que cierra la suplencia es obligatorio.");
        }

        if (fechaCierre < Desde)
        {
            return Error.Funcional(
                "E-AUD-016",
                "La fecha de cierre no puede ser anterior al inicio de la suplencia.");
        }

        Estado = nuevoEstado;
        CerradoPor = cerradoPor;
        FechaCierre = fechaCierre;
        return Resultado.Exito();
    }
}
