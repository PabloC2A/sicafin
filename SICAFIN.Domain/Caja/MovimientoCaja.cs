using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Caja;

/// <summary>
/// Renglón de la cinta del turno.
/// Monto siempre positivo salvo Ajuste (firmado). Inmutable.
/// </summary>
public sealed class MovimientoCaja : ValueObject
{
    public TipoMovimientoCaja Tipo { get; private init; }
    public decimal Monto { get; private init; }
    public DateTime Fecha { get; private init; }
    /// <summary>Día operativo al que se imputa (por defecto, el de sistema).</summary>
    public DateOnly FechaValor { get; private init; }
    public string? Descripcion { get; private init; }
    public string UsuarioId { get; private init; } = null!;

    /// <summary>
    /// Operación que originó el movimiento (la misma que une el movimiento de la cuenta y sus asientos). Permite
    /// encontrar, y reversar, el efectivo de una operación. Nulo en los renglones anteriores o sin operación.
    /// </summary>
    public Guid? OperacionId { get; private init; }

    private MovimientoCaja() { }

    public MovimientoCaja(
        TipoMovimientoCaja tipo,
        decimal monto,
        string usuarioId,
        string? descripcion = null,
        DateOnly? fechaValor = null,
        Guid? operacionId = null)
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
        FechaValor = fechaValor ?? DateOnly.FromDateTime(DateTime.Now);
        UsuarioId = usuarioId.Trim();
        Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        OperacionId = operacionId == Guid.Empty ? null : operacionId;
    }

    /// <summary>Efecto sobre el saldo: entradas y apertura suman, salidas restan.</summary>
    public decimal Efecto => Tipo == TipoMovimientoCaja.Salida ? -Monto : Monto;

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Monto;
        yield return Fecha;
        yield return FechaValor;
        yield return Descripcion;
        yield return UsuarioId;
        yield return OperacionId;
    }
}
