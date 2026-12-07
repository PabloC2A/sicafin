using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

/// <summary>Transacción operativa sin asiento contable aprobado o con monto descuadrado (<c>v_tes_no_contabilizadas</c>).</summary>
public sealed record TransaccionSinAsiento(
    Guid TransaccionId,
    string Comprobante,
    DateOnly FechaContable,
    Dinero Valor,
    Guid? AsientoId,
    string? EstadoAsiento,
    Dinero? TotalDebeAsiento);

/// <summary>Diferencia interna entre <c>aho_saldo_componente</c> y movimientos netos en <c>v_aho_conciliacion_saldos</c>.</summary>
public sealed record DiscrepanciaSaldoAhorro(
    Guid CuentaAhorroId,
    Guid ComponenteId,
    Dinero SaldoGuardado,
    Dinero SaldoMovimientos)
{
    /// <summary>Diferencia exacta en centavos (<c>SaldoGuardado - SaldoMovimientos</c>).</summary>
    public Dinero Diferencia => Dinero.DeCentavos(checked(SaldoGuardado.Centavos - SaldoMovimientos.Centavos));
}

/// <summary>Par auxiliar/mayor leído al corte para evaluar el cuadre contable.</summary>
public sealed record PartidaAuxiliarContable(
    string Auxiliar,
    string CodigoCuenta,
    string NombreCuenta,
    Dinero SaldoAuxiliar,
    Dinero SaldoMayor,
    string FuenteMayor);

/// <summary>Resultado individual de conciliación entre un auxiliar y su cuenta del mayor contable.</summary>
public sealed record DiferenciaCuadreAuxiliar(
    string Auxiliar,
    string CodigoCuenta,
    string NombreCuenta,
    Dinero SaldoAuxiliar,
    Dinero SaldoMayor,
    Dinero Diferencia,
    bool Cuadra,
    string FuenteMayor);

/// <summary>Resultado de la verificación de integridad entre transacciones y asientos aprobados.</summary>
public sealed record ResultadoIntegridadContable(
    bool Integra,
    IReadOnlyList<TransaccionSinAsiento> TransaccionesSinAsiento);

/// <summary>Resultado completo del cuadre de auxiliares con el mayor contable al corte (<c>SCRUM-55</c>).</summary>
public sealed record ResultadoCuadreAuxiliares(
    DateOnly FechaCorte,
    Guid? PeriodoContableId,
    bool IntegridadAprobada,
    bool AuxiliaresCuadrados,
    IReadOnlyList<TransaccionSinAsiento> TransaccionesSinAsiento,
    IReadOnlyList<DiscrepanciaSaldoAhorro> DiscrepanciasAhorro,
    IReadOnlyList<DiferenciaCuadreAuxiliar> Partidas,
    IReadOnlyList<DiferenciaCuadreAuxiliar> Diferencias);

/// <summary>Evaluador de dominio que determina el cuadre exacto en centavos entre auxiliares y mayor contable.</summary>
public static class EvaluadorCuadreAuxiliares
{
    /// <summary>
    /// Evalúa primero la integridad contable (<c>CA-2</c>) y, solo si está íntegra, concilia cada auxiliar
    /// contra su saldo en el mayor contable (<c>CA-1</c>).
    /// </summary>
    public static ResultadoCuadreAuxiliares Evaluar(
        DateOnly fechaCorte,
        Guid? periodoContableId,
        ResultadoIntegridadContable integridad,
        IReadOnlyList<DiscrepanciaSaldoAhorro> discrepanciasAhorro,
        IReadOnlyList<PartidaAuxiliarContable> partidas)
    {
        ArgumentNullException.ThrowIfNull(integridad);
        ArgumentNullException.ThrowIfNull(discrepanciasAhorro);
        ArgumentNullException.ThrowIfNull(partidas);

        if (!integridad.Integra)
        {
            return new ResultadoCuadreAuxiliares(
                fechaCorte,
                periodoContableId,
                IntegridadAprobada: false,
                AuxiliaresCuadrados: false,
                integridad.TransaccionesSinAsiento,
                Array.Empty<DiscrepanciaSaldoAhorro>(),
                Array.Empty<DiferenciaCuadreAuxiliar>(),
                Array.Empty<DiferenciaCuadreAuxiliar>());
        }

        var evaluadas = new List<DiferenciaCuadreAuxiliar>(partidas.Count);
        var diferencias = new List<DiferenciaCuadreAuxiliar>();

        foreach (var partida in partidas)
        {
            var diferenciaCentavos = checked(partida.SaldoAuxiliar.Centavos - partida.SaldoMayor.Centavos);
            var cuadra = diferenciaCentavos == 0L;
            var evaluada = new DiferenciaCuadreAuxiliar(
                partida.Auxiliar,
                partida.CodigoCuenta,
                partida.NombreCuenta,
                partida.SaldoAuxiliar,
                partida.SaldoMayor,
                Dinero.DeCentavos(diferenciaCentavos),
                cuadra,
                partida.FuenteMayor);

            evaluadas.Add(evaluada);
            if (!cuadra)
            {
                diferencias.Add(evaluada);
            }
        }

        var ordenDiscrepancias = discrepanciasAhorro
            .OrderBy(static d => d.CuentaAhorroId)
            .ThenBy(static d => d.ComponenteId)
            .ToArray();

        var cuadraTodo = ordenDiscrepancias.Length == 0 && diferencias.Count == 0;

        return new ResultadoCuadreAuxiliares(
            fechaCorte,
            periodoContableId,
            IntegridadAprobada: true,
            AuxiliaresCuadrados: cuadraTodo,
            Array.Empty<TransaccionSinAsiento>(),
            ordenDiscrepancias,
            evaluadas,
            diferencias);
    }
}
