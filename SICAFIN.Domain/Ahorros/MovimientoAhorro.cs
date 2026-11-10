namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Renglón del libro de la cuenta. Se asienta una vez y no cambia: el saldo
/// corriente y la parte de sobregiro se calculan al registrarlo, no después. El dinero en efectivo deja rastro en el
/// turno (<see cref="TurnoId"/>) y la operación que lo originó se une por <see cref="OperacionId"/>.
/// </summary>
public sealed class MovimientoAhorro
{
    public Guid Id { get; private init; }
    public TipoMovimientoAhorro Tipo { get; private init; }
    public decimal Monto { get; private init; }

    /// <summary>Instante en que se registró (UTC). Es auditoría: el orden del libro lo da el registro, no este reloj.</summary>
    public DateTime Fecha { get; private init; }

    /// <summary>Día operativo al que se imputa el movimiento.</summary>
    public DateOnly FechaValor { get; private init; }

    /// <summary>Saldo de la cuenta justo después de este movimiento (saldo corriente).</summary>
    public decimal SaldoPosterior { get; private init; }

    /// <summary>
    /// Parte del importe que es sobregiro: la que deja la cuenta debajo de cero al débito, o la que repaga un sobregiro
    /// previo al abono. Siempre positiva; el sentido lo da <see cref="Tipo"/>.
    /// </summary>
    public decimal MontoSobregiro { get; private init; }

    /// <summary>
    /// Une este movimiento con su operación (asientos y movimiento de caja). Nulo solo en los renglones anteriores al
    /// libro, que se registraron antes de tener operación.
    /// </summary>
    public Guid? OperacionId { get; private init; }

    /// <summary>
    /// Movimiento que este renglón deshace. Solo lo llevan los reversos; el movimiento original no cambia: que esté
    /// reversado se sabe porque existe un renglón que lo referencia.
    /// </summary>
    public Guid? ReversaMovimientoId { get; private init; }

    public string UsuarioId { get; private init; } = null!;
    public Guid? TurnoId { get; private init; }
    public Guid? MedioPagoId { get; private init; }
    public string? Referencia { get; private init; }
    public string? Banco { get; private init; }
    public string? Descripcion { get; private init; }

    private MovimientoAhorro() { }

    internal MovimientoAhorro(
        TipoMovimientoAhorro tipo,
        decimal monto,
        DateOnly fechaValor,
        decimal saldoPosterior,
        decimal montoSobregiro,
        string usuarioId,
        Guid operacionId,
        Guid? turnoId,
        Guid? medioPagoId,
        string? descripcion,
        string? referencia,
        string? banco,
        Guid? reversaMovimientoId = null)
    {
        Id = Guid.CreateVersion7();
        Tipo = tipo;
        Monto = monto;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor;
        SaldoPosterior = saldoPosterior;
        MontoSobregiro = montoSobregiro;
        OperacionId = operacionId;
        ReversaMovimientoId = reversaMovimientoId;
        UsuarioId = usuarioId;
        TurnoId = turnoId == Guid.Empty ? null : turnoId;
        MedioPagoId = medioPagoId == Guid.Empty ? null : medioPagoId;
        Descripcion = Limpiar(descripcion);
        Referencia = Limpiar(referencia);
        Banco = Limpiar(banco);
    }

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
