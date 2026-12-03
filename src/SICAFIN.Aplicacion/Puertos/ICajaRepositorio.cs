using SICAFIN.Dominio.CajaYTesoreria;

namespace SICAFIN.Aplicacion.Puertos.CajaYTesoreria;

/// <summary>
/// Puerto de persistencia para las cajas y fondos operativos (<c>tes_caja</c>;
/// <c>SCRUM-35</c>, <c>ADR-035</c>).
/// </summary>
public interface ICajaRepositorio
{
    /// <summary>Obtiene una caja por su identificador, o <c>null</c> si no existe.</summary>
    Task<Caja?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid cajaId,
        CancellationToken ct = default);

    /// <summary>Lista las cajas registradas, opcionalmente filtradas por <paramref name="oficinaId"/>.</summary>
    Task<IReadOnlyList<Caja>> Listar(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid? oficinaId = null,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva caja dentro de la transacción activa.</summary>
    Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Caja caja,
        CancellationToken ct = default);

    /// <summary>Actualiza la oficina, el tipo y el límite de efectivo de una caja existente.</summary>
    Task Actualizar(
        ITransaccionUnidadDeTrabajo transaccion,
        Caja caja,
        CancellationToken ct = default);
}
