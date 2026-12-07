using SICAFIN.Dominio.TesoreriaEInversiones;

namespace SICAFIN.Aplicacion.Puertos.TesoreriaEInversiones;

/// <summary>
/// Puerto de persistencia de la raíz de agregado <see cref="EntidadSfn"/>
/// (<c>tes_entidad_sfn</c>; <c>SCRUM-98</c>, <c>ADR-035</c>).
/// </summary>
public interface IEntidadSfnRepositorio
{
    /// <summary>Verifica si existe la persona jurídica asociada en <c>per_persona</c>.</summary>
    Task<bool> ExistePersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene una entidad financiera por su identificador.</summary>
    Task<EntidadSfn?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid entidadSfnId,
        CancellationToken ct = default);

    /// <summary>Obtiene una entidad financiera por la persona jurídica asociada.</summary>
    Task<EntidadSfn?> ObtenerPorPersona(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid personaId,
        CancellationToken ct = default);

    /// <summary>Obtiene una entidad financiera por su código oficial.</summary>
    Task<EntidadSfn?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigoEntidad,
        CancellationToken ct = default);

    /// <summary>Inserta una entidad financiera dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        EntidadSfn entidad,
        CancellationToken ct = default);

    /// <summary>Actualiza el tipo o el código oficial de una entidad financiera existente.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        EntidadSfn entidad,
        CancellationToken ct = default);
}
