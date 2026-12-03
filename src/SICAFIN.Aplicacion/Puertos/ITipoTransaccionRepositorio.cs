using SICAFIN.Dominio.CajaYTesoreria;

namespace SICAFIN.Aplicacion.Puertos.CajaYTesoreria;

/// <summary>
/// Puerto de persistencia para el catálogo configurable de tipos de transacción
/// (<c>tes_tipo_transaccion</c>; <c>SCRUM-35</c>, <c>ADR-035</c>).
/// </summary>
public interface ITipoTransaccionRepositorio
{
    /// <summary>Obtiene un tipo de transacción por su identificador, o <c>null</c> si no existe.</summary>
    Task<TipoTransaccion?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid tipoId,
        CancellationToken ct = default);

    /// <summary>Obtiene un tipo de transacción por su código único, o <c>null</c> si no existe.</summary>
    Task<TipoTransaccion?> ObtenerPorCodigo(
        ITransaccionUnidadDeTrabajo transaccion,
        string codigo,
        CancellationToken ct = default);

    /// <summary>Lista los tipos de transacción registrados, opcionalmente restringidos a los permitidos por la norma.</summary>
    Task<IReadOnlyList<TipoTransaccion>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        bool soloPermitidosNorma = false,
        CancellationToken ct = default);

    /// <summary>Inserta un nuevo tipo de transacción dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoTransaccion tipoTransaccion,
        CancellationToken ct = default);

    /// <summary>Actualiza los atributos configurables de un tipo de transacción existente.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        TipoTransaccion tipoTransaccion,
        CancellationToken ct = default);
}
