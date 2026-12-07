using SICAFIN.Dominio.ContabilidadYNomina;
using SICAFIN.Dominio.ProductosYAhorro;

namespace SICAFIN.Aplicacion.Puertos.Contabilidad;

/// <summary>Puerto de persistencia para cortes mensuales congelados de cuentas de ahorro (<c>aho_corte_cuenta_ahorro</c>, <c>SCRUM-57</c>).</summary>
public interface ICorteCuentaAhorroRepositorio
{
    /// <summary>Calcula las fotos de todas las cuentas de ahorro abiertas hasta la fecha de corte del periodo.</summary>
    Task<IReadOnlyList<CorteCuentaAhorro>> CalcularCortesParaCierre(
        ITransaccionUnidadDeTrabajo transaccion,
        PeriodoContable periodo,
        CancellationToken ct = default);

    /// <summary>Inserta en lote los cortes congelados en <c>aho_corte_cuenta_ahorro</c>.</summary>
    Task InsertarLote(
        ITransaccionUnidadDeTrabajo transaccion,
        IReadOnlyList<CorteCuentaAhorro> cortes,
        CancellationToken ct = default);
}
