namespace SICAFIN.Domain.Ahorros;

/// <summary>
/// Parte del saldo de una cuenta que queda reservada y no se puede retirar mientras la retención esté vigente. No mueve
/// dinero ni asienta: solo baja lo disponible. Con <see cref="Gravamen"/> el monto puede superar lo disponible (hasta el
/// límite de gravamen que la cuenta pactó), por ejemplo para respaldar un crédito. No confundir con la retención de
/// impuesto sobre el interés (<see cref="TipoMovimientoAhorro.Retencion"/>).
/// </summary>
public sealed class RetencionDeFondos
{
    public Guid Id { get; private init; }

    public decimal Monto { get; private init; }

    /// <summary>Por qué se retienen los fondos (obligatorio).</summary>
    public string Motivo { get; private init; } = null!;

    /// <summary>Verdadero si se retuvo como gravamen: no se limita a lo disponible sino al límite de gravamen.</summary>
    public bool Gravamen { get; private init; }

    /// <summary>Día operativo en que se retuvo.</summary>
    public DateOnly Fecha { get; private init; }

    public string UsuarioId { get; private init; } = null!;

    /// <summary>Día en que se liberó; nulo mientras está vigente.</summary>
    public DateOnly? FechaLiberacion { get; private set; }

    public string? LiberadaPor { get; private set; }

    public bool EstaVigente => FechaLiberacion is null;

    private RetencionDeFondos() { }

    internal RetencionDeFondos(decimal monto, string motivo, bool gravamen, DateOnly fecha, string usuarioId)
    {
        Id = Guid.CreateVersion7();
        Monto = monto;
        Motivo = motivo;
        Gravamen = gravamen;
        Fecha = fecha;
        UsuarioId = usuarioId;
    }

    internal void Liberar(DateOnly fecha, string usuarioId)
    {
        FechaLiberacion = fecha;
        LiberadaPor = usuarioId;
    }
}
