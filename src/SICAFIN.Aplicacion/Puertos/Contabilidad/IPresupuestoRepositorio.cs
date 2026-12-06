using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ContabilidadYNomina;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Información básica de una cuenta contable para validación presupuestaria.</summary>
public sealed record CuentaContablePresupuestoInfo(
    Guid CuentaContableId,
    string Codigo,
    string Nombre,
    bool Movimiento,
    DateOnly VigenteDesde,
    DateOnly? VigenteHasta);

/// <summary>Fila de ejecución presupuestaria frente a contabilidad real desde <c>v_con_presupuesto_real</c>.</summary>
public sealed record EjecucionPresupuestariaPersistida(
    Guid EjercicioId,
    int Anio,
    int Mes,
    Guid CuentaContableId,
    string CodigoCuenta,
    string NombreCuenta,
    Dinero Presupuestado,
    Dinero Ejecutado);

/// <summary>Puerto de persistencia del agregado <see cref="Presupuesto"/> (<c>con_presupuesto</c>, <c>SCRUM-126</c>).</summary>
public interface IPresupuestoRepositorio
{
    /// <summary>Obtiene los metadatos de las cuentas contables solicitadas para validar movimiento y vigencia.</summary>
    Task<IReadOnlyDictionary<Guid, CuentaContablePresupuestoInfo>> ObtenerCuentasContablesPorIds(
        ITransaccionUnidadDeTrabajo tx,
        IReadOnlyCollection<Guid> cuentaIds,
        CancellationToken ct = default);

    /// <summary>Obtiene la resolución de órgano y su quórum/votación desde <c>gob_resolucion_organo</c>.</summary>
    Task<ResolucionAprobacionPresupuesto?> ObtenerResolucionCompetente(
        ITransaccionUnidadDeTrabajo tx,
        Guid resolucionId,
        CancellationToken ct = default);

    /// <summary>Lista las partidas presupuestarias registradas para un ejercicio contable.</summary>
    Task<IReadOnlyList<PartidaPresupuesto>> ListarPorEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        CancellationToken ct = default);

    /// <summary>Inserta una nueva partida presupuestaria o actualiza una reformada en <c>con_presupuesto</c>.</summary>
    Task GuardarPartida(
        ITransaccionUnidadDeTrabajo tx,
        PartidaPresupuesto partida,
        bool esNueva,
        CancellationToken ct = default);

    /// <summary>Consulta lo ejecutado contra lo presupuestado usando la vista <c>v_con_presupuesto_real</c>.</summary>
    Task<IReadOnlyList<EjecucionPresupuestariaPersistida>> ConsultarEjecucionPorEjercicio(
        ITransaccionUnidadDeTrabajo tx,
        Guid ejercicioId,
        int? mes = null,
        Guid? cuentaContableId = null,
        CancellationToken ct = default);
}
