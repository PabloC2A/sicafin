using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Renglón de la tabla de amortización (equiv.
/// LoanRepaymentScheduleInstallment, m_loan_repayment_schedule).
/// Los pagos (PagarCuota, Fase 2) llenarán CapitalPagado/InteresPagado.
/// </summary>
public sealed class CuotaCredito : ValueObject
{
    public int Numero { get; init; }
    public DateOnly Vencimiento { get; init; }
    public decimal Capital { get; init; }
    public decimal Interes { get; init; }
    public decimal Total => Capital + Interes;
    public decimal CapitalPagado { get; private set; }
    public decimal InteresPagado { get; private set; }
    public decimal MoraPagada { get; private set; }
    public EstadoCuota Estado { get; private set; } = EstadoCuota.Pendiente;

    public CuotaCredito(int numero, DateOnly vencimiento, decimal capital, decimal interes)
    {
        if (numero <= 0)
            throw new DomainException("El número de cuota debe ser mayor a cero.");
        if (capital < 0 || interes < 0)
            throw new DomainException("Capital e interés no pueden ser negativos.");

        Numero = numero;
        Vencimiento = vencimiento;
        Capital = capital;
        Interes = interes;
    }

    public decimal SaldoCuota => Total - CapitalPagado - InteresPagado;

    internal void AplicarAbono(decimal aCapital, decimal aInteres, decimal aMora = 0)
    {
        if (aCapital < 0 || aInteres < 0 || aMora < 0)
            throw new DomainException("El abono no puede ser negativo.");

        CapitalPagado += aCapital;
        InteresPagado += aInteres;
        MoraPagada += aMora;
        if (SaldoCuota == 0)
            Estado = EstadoCuota.Pagada;
    }

    /// <summary>
    /// Devuelve un abono (reversión): reabre la cuota si tenía saldo.
    /// </summary>
    internal void RevertirAbono(decimal aCapital, decimal aInteres, decimal aMora)
    {
        if (aCapital > CapitalPagado || aInteres > InteresPagado || aMora > MoraPagada)
            throw new DomainException("La reversión excede lo abonado a la cuota.");

        CapitalPagado -= aCapital;
        InteresPagado -= aInteres;
        MoraPagada -= aMora;
        if (Estado == EstadoCuota.Pagada && SaldoCuota > 0)
            Estado = EstadoCuota.Pendiente;
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Numero;
        yield return Vencimiento;
        yield return Capital;
        yield return Interes;
        yield return CapitalPagado;
        yield return InteresPagado;
        yield return MoraPagada;
        yield return Estado;
    }
}
