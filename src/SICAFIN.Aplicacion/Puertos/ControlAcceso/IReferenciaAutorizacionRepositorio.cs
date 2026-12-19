using SICAFIN.Dominio.Autorizaciones;

namespace SICAFIN.Aplicacion.Puertos.ControlAcceso;

/// <summary>Persistencia de referencias de autorización institucional externa (<c>aut_referencia_autorizacion</c>).</summary>
public interface IReferenciaAutorizacionRepositorio
{
    /// <summary>Inserta una nueva referencia de autorización dentro de la transacción activa.</summary>
    Task Insertar(ITransaccionUnidadDeTrabajo tx, ReferenciaAutorizacion autorizacion, CancellationToken ct = default);

    /// <summary>Obtiene una referencia por identificador dentro de la transacción activa.</summary>
    Task<ReferenciaAutorizacion?> ObtenerPorId(ITransaccionUnidadDeTrabajo tx, Guid autorizacionId, CancellationToken ct = default);

    /// <summary>Obtiene una referencia por identificador fuera de transacción.</summary>
    Task<ReferenciaAutorizacion?> ObtenerPorId(Guid autorizacionId, CancellationToken ct = default);

    /// <summary>Lista las referencias recientes (con filtro opcional por texto).</summary>
    Task<IReadOnlyList<ReferenciaAutorizacion>> Listar(string? filtroReferencia = null, int limite = 100, CancellationToken ct = default);
}
