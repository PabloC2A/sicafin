using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Renglón de la tabla de amortización.
/// Los pagos (PagarCuota) llenan CapitalPagado/InteresPagado.
/// </summary>
public sealed class CuotaCredito : ValueObject
{
    public int Numero { get; private init; }
    public DateOnly Vencimiento { get; private init; }
    public decimal Capital { get; private init; }
    public decimal Interes { get; private init; }
    public decimal Total => Capital + Interes;
    public decimal CapitalPagado { get; private set; }
    public decimal InteresPagado { get; private set; }
    public decimal MoraPagada { get; private set; }
    public DateOnly? FechaUltimoAbono { get; private set; }
    public decimal MoraPendienteAnterior { get; private set; }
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

    internal void AplicarAbono(decimal aCapital, decimal aInteres, decimal aMora = 0, DateOnly? fechaAbono = null, decimal moraExigibleAntesDelPago = 0)
    {
        if (aCapital < 0 || aInteres < 0 || aMora < 0)
            throw new DomainException("El abono no puede ser negativo.");

        CapitalPagado += aCapital;
        InteresPagado += aInteres;
        MoraPagada += aMora;
        if (fechaAbono.HasValue && fechaAbono.Value > Vencimiento)
        {
            FechaUltimoAbono = fechaAbono.Value;
            MoraPendienteAnterior = Math.Max(0, moraExigibleAntesDelPago - aMora);
        }
        if (SaldoCuota == 0)
            Estado = EstadoCuota.Pagada;
    }

    /// <summary>
    /// Devuelve un abono (reversión): reabre la cuota si tenía saldo.
    /// </summary>
    internal void RevertirAbono(decimal aCapital, decimal aInteres, decimal aMora)
    {
        if (aCapital < 0 || aInteres < 0 || aMora < 0)
            throw new DomainException("La reversión no puede ser negativa.");
        if (aCapital > CapitalPagado || aInteres > InteresPagado || aMora > MoraPagada)
            throw new DomainException("La reversión excede lo abonado a la cuota.");

        CapitalPagado -= aCapital;
        InteresPagado -= aInteres;
        MoraPagada -= aMora;
        // Restaura la mora pendiente al valor previo al abono revertido: lo que
        // quedó pendiente tras el abono más lo que ese abono había cubierto.
        if (FechaUltimoAbono.HasValue)
            MoraPendienteAnterior += aMora;
        if (CapitalPagado == 0 && InteresPagado == 0 && MoraPagada == 0)
        {
            FechaUltimoAbono = null;
            MoraPendienteAnterior = 0;
        }
        if (Estado == EstadoCuota.Pagada && SaldoCuota > 0)
            Estado = EstadoCuota.Pendiente;
    }

    internal void RestaurarEstadoMora(DateOnly? fechaUltimoAbono, decimal moraPendienteAnterior)
    {
        FechaUltimoAbono = fechaUltimoAbono;
        MoraPendienteAnterior = Math.Max(0m, moraPendienteAnterior);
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
        yield return FechaUltimoAbono;
        yield return MoraPendienteAnterior;
        yield return Estado;
    }
}
