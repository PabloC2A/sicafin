using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Aportes;

/// <summary>
/// Renglón de compras/devoluciones de certificados (equiv. share transactions).
/// </summary>
public sealed class MovimientoAporte : ValueObject
{
    public TipoMovimientoAporte Tipo { get; init; }
    public int Certificados { get; init; }
    public decimal ValorNominal { get; init; }
    public decimal Total => Certificados * ValorNominal;
    public DateTime Fecha { get; init; }
    /// <summary>Día operativo al que se imputa (por defecto, el de sistema).</summary>
    public DateOnly FechaValor { get; init; }
    public string UsuarioId { get; init; } = null!;
    public Guid? TurnoId { get; init; }
    public Guid? MedioPagoId { get; init; }
    public string? Referencia { get; init; }
    public string? Banco { get; init; }

    private MovimientoAporte() { }

    public MovimientoAporte(
        TipoMovimientoAporte tipo,
        int certificados,
        decimal valorNominal,
        string usuarioId,
        Guid? turnoId = null,
        Guid? medioPagoId = null,
        string? referencia = null,
        string? banco = null,
        DateOnly? fechaValor = null)
    {
        if (certificados <= 0)
            throw new DomainException("Los certificados deben ser mayores a cero.");
        if (valorNominal <= 0)
            throw new DomainException("El valor nominal debe ser mayor a cero.");
        if (Math.Round(valorNominal, 2) != valorNominal)
            throw new DomainException("El valor nominal admite máximo 2 decimales (USD).");
        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El usuario es obligatorio.");

        Tipo = tipo;
        Certificados = certificados;
        ValorNominal = valorNominal;
        Fecha = DateTime.UtcNow;
        FechaValor = fechaValor ?? DateOnly.FromDateTime(Fecha);
        UsuarioId = usuarioId.Trim();
        TurnoId = turnoId == Guid.Empty ? null : turnoId;
        MedioPagoId = medioPagoId == Guid.Empty ? null : medioPagoId;
        Referencia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        Banco = string.IsNullOrWhiteSpace(banco) ? null : banco.Trim();
    }

    protected override IEnumerable<object?> ObtenerPropiedades()
    {
        yield return Tipo;
        yield return Certificados;
        yield return ValorNominal;
        yield return Fecha;
        yield return UsuarioId;
        yield return TurnoId;
        yield return MedioPagoId;
        yield return Referencia;
        yield return Banco;
    }
}
