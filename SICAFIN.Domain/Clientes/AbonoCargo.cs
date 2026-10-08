using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Comprobante del abono (equiv. m_client_transaction + rastro de
/// m_client_charge_paid_by para un solo cargo). Inmutable: cuánto, cómo
/// (medio de pago), por qué ventanilla (turno, si fue efectivo) y quién.
/// </summary>
public sealed class AbonoCargo : ValueObject
{
    public TipoAbonoCargo Tipo { get; private init; }
    public decimal Monto { get; private init; }
    public DateTime Fecha { get; private init; }
    /// <summary>Día operativo al que se imputa (por defecto, el de sistema).</summary>
    public DateOnly FechaValor { get; private init; }
    public Guid MedioPagoId { get; private init; }
    public Guid? TurnoId { get; private init; }
    public string UsuarioId { get; private init; } = null!;
    public string? Motivo { get; private init; }
    public string? Referencia { get; private init; }
    public string? Banco { get; private init; }

    private AbonoCargo() { }

    public AbonoCargo(
        TipoAbonoCargo tipo,
        decimal monto,
        Guid medioPagoId,
        string usuarioId,
        Guid? turnoId = null,
        string? motivo = null,
        string? referencia = null,
        string? banco = null,
        DateOnly? fechaValor = null)
    {
        if (monto <= 0)
            throw new DomainException("El abono debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El abono admite máximo 2 decimales (USD).");
        if (medioPagoId == Guid.Empty)
            throw new DomainException("El medio de pago es obligatorio.");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (tipo == TipoAbonoCargo.Exoneracion && string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("La exoneración exige motivo.");

        Tipo = tipo;
        Monto = monto;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor ?? DateOnly.FromDateTime(DateTime.Now);
        MedioPagoId = medioPagoId;
        TurnoId = turnoId == Guid.Empty ? null : turnoId;
        UsuarioId = usuarioId.Trim();
        Motivo = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        Banco = string.IsNullOrWhiteSpace(banco) ? null : banco.Trim();
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Monto;
        yield return Fecha;
        yield return FechaValor;
        yield return MedioPagoId;
        yield return TurnoId;
        yield return UsuarioId;
        yield return Motivo;
        yield return Referencia;
        yield return Banco;
    }
}
