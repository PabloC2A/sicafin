using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.Socios;

/// <summary>
/// Registro inmutable del historial de estados del socio (<c>per_socio_estado_hist</c>).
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
        Guid? resolucionId,
        Guid? archivoRespaldoId = null,
        Guid? autorizacionId = null)
    {
        HistId = histId;
        SocioId = socioId;
        EstadoAnterior = estadoAnterior;
        EstadoNuevo = estadoNuevo;
        Causa = causa;
        FechaSolicitud = fechaSolicitud;
        FechaEfecto = fechaEfecto;
        ResolucionId = resolucionId;
        ArchivoRespaldoId = archivoRespaldoId;
        AutorizacionId = autorizacionId;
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

    /// <summary>Solicitud firmada de ingreso o retiro, o acta de defunción, según la causa.</summary>
    public Guid? ArchivoRespaldoId { get; }

    /// <summary>Referencia de autorización institucional externa cuando Gobierno no se administra internamente.</summary>
    public Guid? AutorizacionId { get; }

    /// <summary>Crea un asiento histórico validando sus fechas y referencias.</summary>
    public static Resultado<HistorialEstadoSocio> Crear(
        Guid histId,
        Guid socioId,
        EstadoSocio estadoAnterior,
        EstadoSocio estadoNuevo,
        CausaCambioEstadoSocio causa,
        DateOnly fechaSolicitud,
        DateOnly fechaEfecto,
        Guid? resolucionId,
        Guid? archivoRespaldoId = null,
        Guid? autorizacionId = null)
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

        if (!Enum.IsDefined(estadoAnterior) || !Enum.IsDefined(estadoNuevo))
        {
            return Error.Funcional("E-PER-ESTADO-SOCIO", "El estado de socio indicado no es válido.");
        }

        if (!Enum.IsDefined(causa))
        {
            return Error.Funcional("E-PER-CAUSA-ESTADO", "La causa de cambio de estado del socio no es válida.");
        }

        if (archivoRespaldoId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-ARCHIVO-ID", "El identificador del respaldo no puede ser vacío.");
        }

        if (resolucionId == Guid.Empty || autorizacionId == Guid.Empty)
        {
            return Error.Funcional("E-PER-RESOLUCION-REQUERIDA", "El identificador de autorización o resolución no puede ser vacío.");
        }

        if (causa == CausaCambioEstadoSocio.Admision && resolucionId is null && autorizacionId is null)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La admisión del socio requiere una referencia de autorización externa o resolución del órgano directivo.");
        }

        if (causa is CausaCambioEstadoSocio.Exclusion or CausaCambioEstadoSocio.PerdidaDeVinculo
            && resolucionId is null && autorizacionId is null)
        {
            return Error.Funcional(
                "E-PER-RESOLUCION-REQUERIDA",
                "La exclusión del socio requiere una referencia de autorización externa o resolución del órgano competente.");
        }

        return new HistorialEstadoSocio(
            histId,
            socioId,
            estadoAnterior,
            estadoNuevo,
            causa,
            fechaSolicitud,
            fechaEfecto,
            resolucionId,
            archivoRespaldoId,
            autorizacionId);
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
        Guid? resolucionId,
        Guid? archivoRespaldoId = null,
        Guid? autorizacionId = null) =>
        new(
            histId,
            socioId,
            estadoAnterior,
            estadoNuevo,
            causa,
            fechaSolicitud,
            fechaEfecto,
            resolucionId,
            archivoRespaldoId,
            autorizacionId);
}
