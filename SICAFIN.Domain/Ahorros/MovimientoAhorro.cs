using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Renglón de la libreta (equiv. m_savings_account_transaction).
/// Inmutable; el dinero en efectivo deja rastro en el turno (TurnoId).
/// </summary>
public sealed class MovimientoAhorro : ValueObject
{
    public TipoMovimientoAhorro Tipo { get; private init; }
    public decimal Monto { get; private init; }
    public DateTime Fecha { get; private init; }
    /// <summary>Día operativo al que se imputa (por defecto, el de sistema).</summary>
    public DateOnly FechaValor { get; private init; }
    public string UsuarioId { get; private init; } = null!;
    public Guid? TurnoId { get; private init; }
    public Guid? MedioPagoId { get; private init; }
    public string? Referencia { get; private init; }
    public string? Banco { get; private init; }
    public string? Descripcion { get; private init; }

    private MovimientoAhorro() { }

    public MovimientoAhorro(
        TipoMovimientoAhorro tipo,
        decimal monto,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? descripcion = null,
        string? referencia = null,
        string? banco = null,
        DateOnly? fechaValor = null)
    {
        if (monto <= 0)
            throw new DomainException("El monto debe ser mayor a cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        Tipo = tipo;
        Monto = monto;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor ?? DateOnly.FromDateTime(DateTime.Now);
        UsuarioId = usuarioId.Trim();
        TurnoId = turnoId == Guid.Empty ? null : turnoId;
        MedioPagoId = medioPagoId == Guid.Empty ? null : medioPagoId;
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        Banco = string.IsNullOrWhiteSpace(banco) ? null : banco.Trim();
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Monto;
        yield return Fecha;
        yield return FechaValor;
        yield return UsuarioId;
        yield return TurnoId;
        yield return MedioPagoId;
        yield return Descripcion;
        yield return Referencia;
        yield return Banco;
    }
}
