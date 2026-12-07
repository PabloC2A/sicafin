using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ReportesEIndicadores;

/// <summary>Detalle de una diferencia detectada al validar un reporte o una estructura regulatoria.</summary>
public sealed record DiferenciaCuadre(
    string Concepto,
    long ValorReportadoCentavos,
    long ValorContableCentavos,
    long DiferenciaCentavos);

/// <summary>
/// Reglas puras de dominio para validar ecuaciones y totales de control contables
/// (<c>SCRUM-146</c> CA-3, <c>SCRUM-92</c> CA-5).
/// </summary>
public static class ValidadorCuadreContable
{
    /// <summary>
    /// Verifica la ecuación contable del Balance General y del balance B11:
    /// <c>Activo = Pasivo + Patrimonio + Resultado</c>.
    /// </summary>
    public static Resultado ValidarEcuacionBalance(
        long activoCentavos,
        long pasivoCentavos,
        long patrimonioCentavos,
        long resultadoCentavos)
    {
        var ladoDerecho = checked(pasivoCentavos + patrimonioCentavos + resultadoCentavos);
        var diferencia = checked(activoCentavos - ladoDerecho);
        if (diferencia != 0L)
        {
            return Error.Funcional(
                "E-REP-NO-CUADRA",
                $"El balance no cuadra: Activo ({Dinero.DeCentavos(activoCentavos)}) difiere de Pasivo + Patrimonio + Resultado ({Dinero.DeCentavos(ladoDerecho)}) en {Dinero.DeCentavos(diferencia)}.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Verifica los totales de control del Balance de Comprobación:
    /// <c>SumaDebe = SumaHaber</c> y <c>SaldoDeudor = SaldoAcreedor</c>.
    /// </summary>
    public static Resultado ValidarBalanceComprobacion(
        long sumaDebeCentavos,
        long sumaHaberCentavos,
        long saldoDeudorCentavos,
        long saldoAcreedorCentavos)
    {
        if (sumaDebeCentavos != sumaHaberCentavos)
        {
            return Error.Funcional(
                "E-REP-NO-CUADRA",
                $"El balance de comprobación no cuadra en sumas: Debe ({Dinero.DeCentavos(sumaDebeCentavos)}) difiere de Haber ({Dinero.DeCentavos(sumaHaberCentavos)}).");
        }

        if (saldoDeudorCentavos != saldoAcreedorCentavos)
        {
            return Error.Funcional(
                "E-REP-NO-CUADRA",
                $"El balance de comprobación no cuadra en saldos: Deudor ({Dinero.DeCentavos(saldoDeudorCentavos)}) difiere de Acreedor ({Dinero.DeCentavos(saldoAcreedorCentavos)}).");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Verifica la consistencia de saldo corrido en el Mayor General:
    /// <c>SaldoInicial + Movimientos = SaldoFinal</c>.
    /// </summary>
    public static Resultado ValidarMayorGeneral(
        long saldoInicialCentavos,
        long variacionMovimientosCentavos,
        long saldoFinalCentavos)
    {
        var esperado = checked(saldoInicialCentavos + variacionMovimientosCentavos);
        if (esperado != saldoFinalCentavos)
        {
            return Error.Funcional(
                "E-REP-NO-CUADRA",
                $"El mayor general no cuadra: saldo esperado {Dinero.DeCentavos(esperado)} difiere del saldo final {Dinero.DeCentavos(saldoFinalCentavos)}.");
        }

        return Resultado.Exito();
    }
}
