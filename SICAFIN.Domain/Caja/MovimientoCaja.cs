using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja;

/// <summary>
/// Renglón de la cinta del turno (equiv. m_cashier_transactions).
/// Monto siempre positivo salvo Ajuste (firmado). Inmutable.
/// </summary>
public sealed class MovimientoCaja : ValueObject
{
    public TipoMovimientoCaja Tipo { get; init; }
    public decimal Monto { get; init; }
    public DateTime Fecha { get; init; }
    /// <summary>Día operativo al que se imputa (por defecto, el de sistema).</summary>
    public DateOnly FechaValor { get; init; }
    public string? Descripcion { get; init; }
    public string UsuarioId { get; init; } = null!;

    private MovimientoCaja() { }

    public MovimientoCaja(
        TipoMovimientoCaja tipo,
        decimal monto,
        string usuarioId,
        string? descripcion = null,
        DateOnly? fechaValor = null)
    {
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");
        if (tipo != TipoMovimientoCaja.Ajuste && monto <= 0)
            throw new DomainException("El monto debe ser mayor a cero.");
        if (tipo == TipoMovimientoCaja.Ajuste && monto == 0)
            throw new DomainException("El ajuste no puede ser cero.");
        if (Math.Round(monto, 2) != monto)
            throw new DomainException("El monto admite máximo 2 decimales (USD).");
        if (tipo == TipoMovimientoCaja.Ajuste && string.IsNullOrWhiteSpace(descripcion))
            throw new DomainException("El ajuste exige descripción.");

        Tipo = tipo;
        Monto = monto;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor ?? DateOnly.FromDateTime(Fecha);
        UsuarioId = usuarioId.Trim();
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
    }

    /// <summary>Efecto sobre el saldo: entradas y apertura suman, salidas restan.</summary>
    public decimal Efecto => Tipo == TipoMovimientoCaja.Salida ? -Monto : Monto;

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Monto;
        yield return Fecha;
        yield return Descripcion;
        yield return UsuarioId;
    }
}
