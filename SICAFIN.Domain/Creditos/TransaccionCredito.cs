using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Creditos;

/// <summary>
/// Renglón del estado de cuenta (equiv. m_loan_transaction): cada
/// desembolso y cada pago de cuota, con su medio, turno y referencia.
/// Inmutable.
/// </summary>
public sealed class TransaccionCredito : ValueObject
{
    /// <summary>Orden de registro dentro del crédito; no depende del GUID ni de la fecha valor.</summary>
    public int Secuencia { get; private set; }
    internal void EstablecerSecuencia(int secuencia)
    {
        if (Secuencia != 0 || secuencia <= 0)
            throw new DomainException("La secuencia del movimiento debe asignarse una sola vez.");
        Secuencia = secuencia;
    }

    /// <summary>En caso de reversión, apunta a la secuencia del movimiento original que neutraliza.</summary>
    public int? SecuenciaReversada { get; private set; }
    internal void EstablecerReversoDe(int secuencia)
    {
        if (SecuenciaReversada.HasValue || secuencia <= 0)
            throw new DomainException("La secuencia revertida debe asignarse una sola vez.");
        SecuenciaReversada = secuencia;
    }

    public TipoTransaccionCredito Tipo { get; private init; }
    public decimal Monto { get; private init; }
    public DateOnly Fecha { get; private init; }
    public string UsuarioId { get; private init; } = null!;
    public Guid? TurnoId { get; private init; }
    public Guid? MedioPagoId { get; private init; }
    public string? Referencia { get; private init; }
    public string? Banco { get; private init; }

    /// <summary>
    /// Desglose del pago (equiv. m_loan_transaction_repayment_schedule_mapping
    /// a grano de transacción): cuánto fue a capital, interés, mora y cargos.
    /// En Desembolso van en cero. Solo se fija por verbo validado.
    /// </summary>
    public decimal ACapital { get; private set; }
    public decimal AInteres { get; private set; }
    public decimal AMora { get; private set; }
    public decimal ACargo { get; private set; }

    public TransaccionCredito(
        TipoTransaccionCredito tipo,
        decimal monto,
        DateOnly fecha,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? referencia = null,
        string? banco = null)
    {
        if (monto <= 0)
            throw new DomainException("El monto debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        Tipo = tipo;
        Monto = monto;
        Fecha = fecha;
        UsuarioId = usuarioId.Trim();
        TurnoId = turnoId == Guid.Empty ? null : turnoId;
        MedioPagoId = medioPagoId == Guid.Empty ? null : medioPagoId;
        Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        Banco = string.IsNullOrWhiteSpace(banco) ? null : banco.Trim();
    }

    /// <summary>Fija el desglose validado: partes no negativas con 2 decimales
    /// cuya suma no excede el monto (el remanente es sobrepago a favor).</summary>
    internal void DefinirDesglose(decimal aCapital, decimal aInteres, decimal aMora, decimal aCargo)
    {
        if (aCapital < 0 || aInteres < 0 || aMora < 0 || aCargo < 0)
            throw new DomainException("El desglose no admite valores negativos.");
        if (Math.Round(aCapital, 2) != aCapital || Math.Round(aInteres, 2) != aInteres
            || Math.Round(aMora, 2) != aMora || Math.Round(aCargo, 2) != aCargo)
            throw new DomainException("El desglose admite máximo 2 decimales (USD).");
        if (aCapital + aInteres + aMora + aCargo > Monto)
            throw new DomainException("El desglose excede el monto de la transacción.");

        ACapital = aCapital;
        AInteres = aInteres;
        AMora = aMora;
        ACargo = aCargo;
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Secuencia;
        yield return SecuenciaReversada;
        yield return Tipo;
        yield return Monto;
        yield return Fecha;
        yield return UsuarioId;
        yield return TurnoId;
        yield return MedioPagoId;
        yield return Referencia;
        yield return Banco;
        yield return ACapital;
        yield return AInteres;
        yield return AMora;
        yield return ACargo;
    }
}
