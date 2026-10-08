using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Foto de una cuota pendiente retirada por reestructura: conserva los
/// términos originales (capital, interés, vencimiento y lo ya abonado)
/// para trazabilidad SEPS. Inmutable, solo la escribe el agregado.
/// </summary>
public sealed class CuotaRetirada : ValueObject
{
    public int Numero { get; private init; }
    public DateOnly Vencimiento { get; private init; }
    public decimal Capital { get; private init; }
    public decimal Interes { get; private init; }
    public decimal CapitalPagado { get; private init; }
    public decimal InteresPagado { get; private init; }
    public decimal MoraPagada { get; private init; }
    public DateOnly FechaRetiro { get; private init; }

    public CuotaRetirada(
        int numero,
        DateOnly vencimiento,
        decimal capital,
        decimal interes,
        decimal capitalPagado,
        decimal interesPagado,
        decimal moraPagada,
        DateOnly fechaRetiro)
    {
        if (numero <= 0)
            throw new DomainException("El número de cuota debe ser mayor a cero.");
        if (capital < 0 || interes < 0 || capitalPagado < 0 || interesPagado < 0 || moraPagada < 0)
            throw new DomainException("Los importes no pueden ser negativos.");

        Numero = numero;
        Vencimiento = vencimiento;
        Capital = capital;
        Interes = interes;
        CapitalPagado = capitalPagado;
        InteresPagado = interesPagado;
        MoraPagada = moraPagada;
        FechaRetiro = fechaRetiro;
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
        yield return FechaRetiro;
    }
}
