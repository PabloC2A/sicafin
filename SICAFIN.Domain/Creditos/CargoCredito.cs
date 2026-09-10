using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Pliego de cargos del crédito (equiv. LoanCharge + LoanInstallmentCharge de
/// Fineract, simplificado): apertura, desgravamen, mora por cuota y gasto de
/// cobranza. Vive pegado al crédito (y opcionalmente a una cuota) para no
/// contaminar capital/interés; se cobra con asiento separado.
/// </summary>
public sealed class CargoCredito : ValueObject
{
    public Guid CargoId { get; init; }
    public string Nombre { get; init; } = null!;
    public TipoCargoCredito Tipo { get; init; }
    public MomentoCargoCredito Momento { get; init; }
    public decimal Monto { get; init; }
    public decimal MontoPagado { get; private set; }
    public int? CuotaNumero { get; init; }
    public EstadoCargoCredito Estado { get; private set; } = EstadoCargoCredito.Pendiente;

    public CargoCredito(
        Guid cargoId,
        string nombre,
        TipoCargoCredito tipo,
        MomentoCargoCredito momento,
        decimal monto,
        int? cuotaNumero = null)
    {
        if (cargoId == Guid.Empty)
            throw new DomainException("El cargo del catálogo es obligatorio.");
        if (string.IsNullOrWhiteSpace(nombre))
            throw new DomainException("El nombre del cargo es obligatorio.");
        if (monto <= 0)
            throw new DomainException("El cargo debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El cargo admite máximo 2 decimales (USD).");
        if (momento == MomentoCargoCredito.Cuota && (!cuotaNumero.HasValue || cuotaNumero.Value <= 0))
            throw new DomainException("El cargo por cuota exige número de cuota.");

        CargoId = cargoId;
        Nombre = nombre.Trim();
        Tipo = tipo;
        Momento = momento;
        Monto = monto;
        CuotaNumero = cuotaNumero;
    }

    public decimal Saldo => Monto - MontoPagado;

    public void AplicarAbono(decimal monto)
    {
        if (Estado != EstadoCargoCredito.Pendiente)
            throw new DomainException("Solo se abona a cargos pendientes.");
        if (monto <= 0)
            throw new DomainException("El abono debe ser mayor a cero.");
        if (monto > Saldo)
            throw new DomainException("El abono excede el saldo del cargo.");

        MontoPagado += monto;
        if (Saldo == 0)
            Estado = EstadoCargoCredito.Pagado;
    }

    public void RevertirAbono(decimal monto)
    {
        if (monto > MontoPagado)
            throw new DomainException("La reversión excede lo abonado al cargo.");

        MontoPagado -= monto;
        if (Estado == EstadoCargoCredito.Pagado && Saldo > 0)
            Estado = EstadoCargoCredito.Pendiente;
    }

    public void Exonerar()
    {
        if (Estado != EstadoCargoCredito.Pendiente)
            throw new DomainException("Solo se exoneran cargos pendientes.");

        Estado = EstadoCargoCredito.Exonerado;
    }

    public void Anular()
    {
        if (Estado != EstadoCargoCredito.Pendiente)
            throw new DomainException("Solo se anulan cargos pendientes.");

        Estado = EstadoCargoCredito.Anulado;
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return CargoId;
        yield return Nombre;
        yield return Tipo;
        yield return Momento;
        yield return Monto;
        yield return MontoPagado;
        yield return CuotaNumero;
        yield return Estado;
    }
}
