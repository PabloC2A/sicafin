using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Prenda que respalda el crédito (equiv. LoanCollateralManagement, simplificado):
/// descripción + avalúo vigente + cobertura exigible (% sobre el monto).
/// Sin peritaje externo automatizado: el avalúo lo registra el oficial.
/// </summary>
public sealed class GarantiaCredito : ValueObject
{
    public string Descripcion { get; private init; } = null!;
    public decimal ValorDeclarado { get; private init; }
    public decimal Avaluo { get; private set; }
    public DateOnly? FechaAvaluo { get; private set; }
    /// <summary>Cobertura efectiva: avalúo/monto del crédito al aprobar.</summary>
    public decimal CoberturaPorcentaje { get; private set; }

    private GarantiaCredito() { }

    public GarantiaCredito(string descripcion, decimal valorDeclarado)
    {
        if (string.IsNullOrWhiteSpace(descripcion))
            throw new DomainException("La descripción de la garantía es obligatoria.");
        if (valorDeclarado <= 0)
            throw new DomainException("El valor debe ser mayor a cero.");

        Descripcion = descripcion.Trim();
        ValorDeclarado = valorDeclarado;
        Avaluo = valorDeclarado;
    }

    public void RegistrarAvaluo(decimal avaluo, DateOnly fecha, decimal montoCredito)
    {
        if (avaluo <= 0)
            throw new DomainException("El avalúo debe ser mayor a cero.");
        if (montoCredito <= 0)
            throw new DomainException("El monto del crédito debe ser mayor a cero.");

        Avaluo = avaluo;
        FechaAvaluo = fecha;
        CoberturaPorcentaje = Math.Round(avaluo / montoCredito * 100m, 2, MidpointRounding.AwayFromZero);
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Descripcion;
        yield return ValorDeclarado;
        yield return Avaluo;
        yield return FechaAvaluo;
        yield return CoberturaPorcentaje;
    }
}
