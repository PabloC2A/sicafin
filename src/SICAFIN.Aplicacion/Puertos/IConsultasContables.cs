using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Definición de columna en una tabla contable proyectada al corte.</summary>
public sealed record ColumnaReporte(string Nombre, string Etiqueta);

/// <summary>Resultado tabular de un reporte contable obtenido al corte elegido.</summary>
public sealed record TablaReporte(
    string Titulo,
    DateOnly FechaCorte,
    bool EsPreliminar,
    IReadOnlyList<ColumnaReporte> Columnas,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Filas);

/// <summary>
/// Puerto de consultas contables sobre <c>v_con_*</c> y <c>06_consultas_reportes_basicos.sql</c>
/// (U-01 CA-3).
/// </summary>
public interface IConsultasContables
{
    /// <summary>Balance general al corte hasta el nivel indicado.</summary>
    Task<Resultado<TablaReporte>> BalanceGeneral(DateOnly corte, int? nivel = null, CancellationToken ct = default);

    /// <summary>Estado de resultados del ejercicio vigente al corte.</summary>
    Task<Resultado<TablaReporte>> EstadoResultados(DateOnly corte, int? nivel = null, CancellationToken ct = default);

    /// <summary>Balance de comprobación de sumas y saldos al corte.</summary>
    Task<Resultado<TablaReporte>> BalanceComprobacion(DateOnly corte, int? nivel = null, CancellationToken ct = default);

    /// <summary>Mayor general entre <paramref name="desde"/> y <paramref name="corte"/>.</summary>
    Task<Resultado<TablaReporte>> MayorGeneral(Guid? cuentaContableId, DateOnly desde, DateOnly corte, CancellationToken ct = default);

    /// <summary>Diario general de asientos aprobados en el rango.</summary>
    Task<Resultado<TablaReporte>> DiarioGeneral(DateOnly desde, DateOnly hasta, CancellationToken ct = default);

    /// <summary>Saldos al corte para los grupos contables indicados.</summary>
    Task<Resultado<TablaReporte>> SaldosAlCorte(DateOnly corte, IReadOnlyList<string> grupos, CancellationToken ct = default);

    /// <summary>Flujo de efectivo por actividades al corte.</summary>
    Task<Resultado<TablaReporte>> FlujoEfectivo(DateOnly corte, CancellationToken ct = default);

    /// <summary>Comparativo presupuestario contra ejecución real del ejercicio.</summary>
    Task<Resultado<TablaReporte>> PresupuestoContraReal(Guid ejercicioId, CancellationToken ct = default);

    /// <summary>Plan de cuentas contables vigente.</summary>
    Task<Resultado<TablaReporte>> PlanDeCuentas(CancellationToken ct = default);
}
