using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Bitacora;

namespace SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;

/// <summary>Proyección resumida de un sello de bitácora con metadatos de su comprobante archivado.</summary>
public sealed record SelloBitacoraResumen(
    Guid SelloId,
    DateOnly Fecha,
    long EventoDesde,
    long? EventoHasta,
    string HashRaiz,
    Guid? ComprobanteArchivoId,
    string? ComprobanteNombre,
    string? ComprobanteHuellaSha256,
    long? ComprobanteTamanoBytes,
    DateTimeOffset? EmitidoEnUtc);

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="SelloBitacora"/>
/// (<c>aud_sello_bitacora</c>; <c>SCRUM-61</c>, <c>ADR-035</c>).
/// </summary>
public interface ISelloBitacoraRepositorio
{
    /// <summary>Inserta el sello diario o por rango dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        SelloBitacora sello,
        CancellationToken ct = default);

    /// <summary>Asocia una única vez el comprobante digital al sello registrado.</summary>
    Task AdjuntarArchivo(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid selloId,
        Guid archivoId,
        CancellationToken ct = default);

    /// <summary>Obtiene un sello registrado por su identificador.</summary>
    Task<SelloBitacora?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid selloId,
        CancellationToken ct = default);

    /// <summary>Verifica en solo lectura si el usuario tiene rol Auditor o el permiso indicado.</summary>
    Task<bool> UsuarioPuedeConsultar(
        Guid usuarioId,
        string permisoSellarBitacora,
        CancellationToken ct = default);

    /// <summary>Lista los sellos registrados, filtrando opcionalmente por fecha.</summary>
    Task<IReadOnlyList<SelloBitacoraResumen>> ListarResumenes(
        DateOnly? fecha = null,
        CancellationToken ct = default);
}
